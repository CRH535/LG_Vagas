using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace LG_Vagas.Controllers;

[ApiController]
[Authorize(Roles = "Administrador")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IntegracoesController(SupabaseHealthService supabase, PostgresHealthService postgres) : ControllerBase
{
    [HttpGet("api/supabase/status")]
    public Task<IActionResult> Supabase(CancellationToken cancellationToken) =>
        DiagnosticarAsync(supabase.CheckAsync, cancellationToken);

    [HttpGet("api/database/status")]
    public Task<IActionResult> Database(CancellationToken cancellationToken) =>
        DiagnosticarAsync(postgres.CheckAsync, cancellationToken);

    private async Task<IActionResult> DiagnosticarAsync(
        Func<CancellationToken, Task<IntegracaoStatus>> check, CancellationToken cancellationToken)
    {
        try
        {
            var result = await check(cancellationToken);
            return StatusCode(result.Conectado ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable, result);
        }
        catch (Exception ex) when (ex is HttpRequestException or NpgsqlException or TimeoutException or ArgumentException or InvalidOperationException ||
            ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // Não retornar nem registrar a exceção: pode conter URL/conexão/credenciais.
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new IntegracaoStatus(false, "Diagnóstico indisponível. Verifique configuração, rede e tempo limite."));
        }
    }
}
