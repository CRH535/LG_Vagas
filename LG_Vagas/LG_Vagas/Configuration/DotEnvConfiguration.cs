using DotNetEnv;
using Npgsql;

namespace LG_Vagas.Configuration;

public static class DotEnvConfiguration
{
    public static string AddLocalDotEnv(this ConfigurationManager configuration, string contentRoot)
    {
        contentRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot));
        var path = Path.Combine(contentRoot, ".env");
        var repositoryRoot = Path.GetFullPath(Path.Combine(contentRoot, "..", ".."));
        var sourceRoot = Path.Combine(repositoryRoot, "LG_Vagas", "LG_Vagas");
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!File.Exists(path) && contentRoot.Equals(sourceRoot, comparison) && File.Exists(Path.Combine(sourceRoot, "LG_Vagas.csproj")))
            path = Path.Combine(repositoryRoot, ".env");
        if (!File.Exists(path))
            throw new InvalidOperationException("Arquivo .env não encontrado. Copie .env.example para .env e preencha a configuração do Supabase.");

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var pair in Env.NoEnvVars().Load(path))
                values[pair.Key.Replace("__", ":")] = pair.Value;
        }
        catch (Exception)
        {
            // Parser errors can contain the source line, including passwords.
            throw new InvalidOperationException("Não foi possível ler o .env. Confira a sintaxe e as permissões do arquivo.");
        }

        foreach (var key in new[] { "Supabase:Url", "Supabase:PublishableKey", "ConnectionStrings:SupabasePostgres" })
            if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"Preencha {key.Replace(":", "__")} no .env.");

        var directory = Path.GetDirectoryName(path)!;
        try
        {
            var connection = new NpgsqlConnectionStringBuilder(values["ConnectionStrings:SupabasePostgres"]);
            if (!string.IsNullOrWhiteSpace(connection.RootCertificate) && !Path.IsPathRooted(connection.RootCertificate))
                connection.RootCertificate = Path.GetFullPath(connection.RootCertificate, directory);
            values["ConnectionStrings:SupabasePostgres"] = connection.ConnectionString;
        }
        catch (Exception)
        {
            throw new InvalidOperationException("Confira o formato de ConnectionStrings__SupabasePostgres e o caminho do certificado no .env.");
        }

        // Connection credentials come exclusively from the required file.
        configuration.AddInMemoryCollection(values);
        return directory;
    }
}
