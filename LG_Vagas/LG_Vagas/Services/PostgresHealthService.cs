using Npgsql;

namespace LG_Vagas.Services;

public sealed class PostgresHealthService(IConfiguration configuration)
{
    public async Task<IntegracaoStatus> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue<bool>("Integracoes:PostgresHabilitado"))
            return new(false, "Diagnóstico PostgreSQL desabilitado.");
        var raw = configuration.GetConnectionString("SupabasePostgres");
        if (string.IsNullOrWhiteSpace(raw)) return new(false, "Configure a conexão PostgreSQL externamente.");
        var settings = new NpgsqlConnectionStringBuilder(raw)
        {
            SslMode = SslMode.VerifyFull,
            Timeout = 5,
            CommandTimeout = 5,
            IncludeErrorDetail = false
        };
        await using var connection = new NpgsqlConnection(settings.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        // Mesmo objetivo da branch de origem, sem consultar/expor banco ou usuário.
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        var conectado = Equals(await command.ExecuteScalarAsync(cancellationToken), 1);
        return new(conectado, conectado ? "PostgreSQL respondeu ao diagnóstico." : "PostgreSQL não confirmou o diagnóstico.");
    }
}
