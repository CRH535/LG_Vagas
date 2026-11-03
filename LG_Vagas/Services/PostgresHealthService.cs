using Npgsql;

namespace LG_Vagas.Services;

public sealed class PostgresHealthService(
    NpgsqlDataSource dataSource)
{
    public async Task<PostgresHealthResult> CheckAsync(
        CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            "select current_database(), current_user;");

        await using var reader = await command.ExecuteReaderAsync(
            cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return new PostgresHealthResult(false, null, null);
        }

        return new PostgresHealthResult(
            true,
            reader.GetString(0),
            reader.GetString(1));
    }
}

public sealed record PostgresHealthResult(
    bool Conectado,
    string? Banco,
    string? Usuario);
