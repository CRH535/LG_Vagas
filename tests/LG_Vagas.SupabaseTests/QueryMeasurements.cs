using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

public sealed class QueryMeasurements : DbCommandInterceptor
{
    private readonly ConcurrentQueue<string> commands = new();
    public void Reset() => commands.Clear();
    public int Count => commands.Count;
    public string[] Commands => commands.ToArray();
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        commands.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }

    public static async Task SeedAsync(string connectionString, Guid admin, Guid adminSession, Guid job)
    {
        if (new NpgsqlConnectionStringBuilder(connectionString).Host is not ("127.0.0.1" or "localhost"))
            throw new InvalidOperationException("Measurement fixtures require loopback PostgreSQL.");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        async Task Execute(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            await command.ExecuteNonQueryAsync();
        }
        async Task As(Guid id, Guid session) => await Execute("select set_config('request.jwt.claims','" + JsonSerializer.Serialize(new { sub = id, session_id = session, role = "authenticated" }) + "',true)");
        await As(admin, adminSession);
        var service = Guid.NewGuid();
        await Execute($"insert into public.services(id,provider_id,title,category,description,billing_type,status) values('{service}','{admin}','Measurement fixture','TI','Local fixture for measuring queries','orcamento','published')");
        for (var i = 0; i < 20; i++)
        {
            var id = Guid.NewGuid(); var session = Guid.NewGuid();
            await Execute($"insert into auth.users(id,email,raw_user_meta_data) values('{id}','{id}@example.invalid','{{\"full_name\":\"zz-measure-{i}\"}}'); insert into auth.sessions(id,user_id) values('{session}','{id}')");
            await As(id, session);
            await Execute($"insert into public.access_requests(user_id,permission,justification) values('{id}','publicar_vaga','Local measurement fixture'); insert into public.applications(job_id,candidate_id) values('{job}','{id}'); insert into public.service_requests(service_id,client_id,provider_id,need_description) values('{service}','{id}','{admin}','Local measurement fixture')");
        }
        await transaction.CommitAsync();
    }
}
