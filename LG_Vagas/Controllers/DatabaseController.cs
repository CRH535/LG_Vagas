using LG_Vagas.Services;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace LG_Vagas.Controllers;

[ApiController]
[Route("api/database")]
public sealed class DatabaseController(
    PostgresHealthService healthService) : ControllerBase
{
    [HttpGet("status")]
    public async Task<IActionResult> Status(
        CancellationToken cancellationToken)
    {
        try
        {
            var resultado = await healthService.CheckAsync(cancellationToken);

            return Ok(new
            {
                conectado = resultado.Conectado,
                banco = resultado.Banco,
                usuario = resultado.Usuario,
                mensagem = "LG_Vagas conectado diretamente ao PostgreSQL do Supabase."
            });
        }
        catch (NpgsqlException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                conectado = false,
                mensagem = "Falha na conexão PostgreSQL. Confira a senha e o endereço no User Secrets."
            });
        }
        catch (TimeoutException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                conectado = false,
                mensagem = "A conexão PostgreSQL excedeu o tempo limite."
            });
        }
    }
}
