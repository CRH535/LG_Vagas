using System.Text.Json;
using LG_Vagas.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Npgsql;

public static class SchemaMappingAudit
{
    public static async Task RunAsync()
    {
        var config = new ConfigurationBuilder().AddUserSecrets("LG_Vagas-Unificacao-LinkedIn-Local").Build();
        var connectionString = config.GetConnectionString("SupabasePostgres")!;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        const string sql = """
            select c.relname, a.attname, format_type(a.atttypid,a.atttypmod), not a.attnotnull,
              coalesce(pg_get_expr(d.adbin,d.adrelid),''),
              coalesce((select string_agg(pg_get_constraintdef(k.oid),'; ') from pg_constraint k
                where k.conrelid=c.oid and a.attnum=any(k.conkey)),'')
            from pg_class c join pg_namespace n on n.oid=c.relnamespace
            join pg_attribute a on a.attrelid=c.oid
            left join pg_attrdef d on d.adrelid=c.oid and d.adnum=a.attnum
            where n.nspname='public' and c.relkind='r' and a.attnum>0 and not a.attisdropped
            order by c.relname,a.attnum
            """;
        var columns = new Dictionary<(string, string), Column>();
        await using (var command = new NpgsqlCommand(sql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                columns[(reader.GetString(0), reader.GetString(1))] = new(reader.GetString(2), reader.GetBoolean(3), reader.GetString(4), reader.GetString(5));
        await using var db = new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseNpgsql(connectionString).Options);
        var indexes = new Dictionary<(string, string), (string Columns, string Filter)>();
        await using (var command = new NpgsqlCommand("""
            select c.relname, i.relname,
              (select string_agg(a.attname,',' order by k.ordinality) from unnest(x.indkey) with ordinality k(attnum,ordinality)
               join pg_attribute a on a.attrelid=c.oid and a.attnum=k.attnum), coalesce(pg_get_expr(x.indpred,x.indrelid),'')
            from pg_index x join pg_class c on c.oid=x.indrelid join pg_class i on i.oid=x.indexrelid
            join pg_namespace n on n.oid=c.relnamespace where n.nspname='public' and x.indisunique
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) indexes[(reader.GetString(0), reader.GetString(1))] = (reader.GetString(2), reader.GetString(3));
        var mapping = new List<object>();
        var errors = new List<string>();
        foreach (var entity in db.Model.GetEntityTypes())
        {
            var table = entity.GetTableName()!;
            var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
            foreach (var property in entity.GetProperties())
            {
                var name = property.GetColumnName(store)!;
                if (!columns.TryGetValue((table, name), out var column))
                { errors.Add($"Missing column: {table}.{name}"); continue; }
                var expected = property.GetRelationalTypeMapping().StoreType;
                static string Family(string type) => type.StartsWith("character varying", StringComparison.Ordinal) ? "text" : type;
                if (Family(expected) != Family(column.Type)) errors.Add($"Type: {table}.{name}: EF={expected}; PostgreSQL={column.Type}");
                if (property.IsNullable != column.Nullable) errors.Add($"Nullability: {table}.{name}: EF={property.IsNullable}; PostgreSQL={column.Nullable}");
                mapping.Add(new { table, column = name, postgres_type = column.Type, nullable = column.Nullable,
                    default_value = column.Default, constraints = column.Constraints,
                    usage = entity.ClrType.FullName + "." + property.Name, model_type = expected });
            }
            foreach (var foreignKey in entity.GetForeignKeys())
            {
                var property = foreignKey.Properties.Single();
                var column = columns[(table, property.GetColumnName(store)!)];
                var target = foreignKey.PrincipalEntityType.GetTableName()!;
                if (!column.Constraints.Contains("REFERENCES " + target + "(", StringComparison.Ordinal))
                    errors.Add($"FK target: {table}.{property.Name} -> {target}");
                var cascade = column.Constraints.Contains("ON DELETE CASCADE", StringComparison.Ordinal);
                if (cascade != (foreignKey.DeleteBehavior == DeleteBehavior.Cascade)) errors.Add($"FK deletion behavior: {table}.{property.Name}");
            }
            foreach (var index in entity.GetIndexes().Where(index => index.IsUnique))
            {
                var name = index.GetDatabaseName()!;
                var names = string.Join(',', index.Properties.Select(property => property.GetColumnName(store)));
                if (!indexes.TryGetValue((table, name), out var actual) || actual.Columns != names)
                    errors.Add($"Unique index: {table}.{name} ({names})");
                else if (string.IsNullOrEmpty(index.GetFilter()) != string.IsNullOrEmpty(actual.Filter))
                    errors.Add($"Unique index filter: {table}.{name}");
            }
            var primary = entity.FindPrimaryKey()!;
            var primaryColumns = string.Join(',', primary.Properties.Select(property => property.GetColumnName(store)));
            if (!indexes.TryGetValue((table, table + "_pkey"), out var key) || key.Columns != primaryColumns)
                errors.Add($"Primary key: {table} ({primaryColumns})");
        }
        var output = Path.Combine(Directory.GetCurrentDirectory(), "output", "audit-mapping.json");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { catalog_tables = columns.Keys.Select(key => key.Item1).Distinct().Count(),
            catalog_columns = columns.Count, mapped_columns = mapping.Count, mapping, errors }, new JsonSerializerOptions { WriteIndented = true }));
        foreach (var error in errors) Console.WriteLine(error);
        if (errors.Count > 0) throw new InvalidOperationException($"{errors.Count} schema mapping mismatches; inspect output/audit-mapping.json.");
        Console.WriteLine($"PASS: {mapping.Count} EF columns, nullability, data types and mapped foreign keys match live Supabase catalog ({columns.Count} columns).");
    }
    private sealed record Column(string Type, bool Nullable, string Default, string Constraints);
}
