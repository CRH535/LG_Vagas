using LG_Vagas.Services;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

[ApiController]
[Route("api/supabase")]
public sealed class SupabaseController(
    SupabaseHealthService healthService) : ControllerBase
{
    [HttpGet("status")]
    public async Task<IActionResult> Status(
        CancellationToken cancellationToken)
    {
        try
        {
            var resultado = await healthService.CheckAsync(cancellationToken);

            if (!resultado.Conectado)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    conectado = false,
                    statusHttp = resultado.StatusHttp,
                    mensagem = "O Supabase respondeu, mas recusou a conexão."
                });
            }

            return Ok(new
            {
                conectado = true,
                statusHttp = resultado.StatusHttp,
                projeto = "xvkowermbihkqslcgwzo",
                mensagem = "LG_Vagas conectado ao Supabase."
            });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                conectado = false,
                mensagem = "Não foi possível alcançar o Supabase."
            });
        }
    }
}
