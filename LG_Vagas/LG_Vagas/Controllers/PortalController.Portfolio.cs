using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

public sealed partial class PortalController
{
    [HttpGet("Portfolio/{id}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Portfolio(string id, [FromServices] ConsultaPortal consulta)
    {
        var perfil = await consulta.PortfolioAsync(id, CurrentUserId, HttpContext.RequestAborted);
        if (perfil is null) return NotFound();
        return View(new PortfolioViewModel(perfil.NomeCompleto, perfil));
    }

    [Authorize]
    [HttpPost("Curriculo")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(CurriculoValidator.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = CurriculoValidator.MaxBytes + 65536)]
    public async Task<IActionResult> EnviarCurriculo(IFormFile? arquivo, [FromServices] AreaPessoal area, CancellationToken cancellationToken)
    {
        try { await area.SalvarCurriculoAsync(CurrentUserId!, arquivo, cancellationToken); }
        catch (InvalidDataException ex)
        {
            TempData["Erro"] = ex.Message;
            return RedirectToAction(nameof(Perfil));
        }
        TempData["Sucesso"] = "Currículo salvo. Somente você pode baixá-lo; ele não é enviado nas candidaturas.";
        return RedirectToAction(nameof(Perfil));
    }

    [Authorize]
    [HttpGet("Curriculo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> BaixarCurriculo([FromServices] AreaPessoal area)
    {
        var bytes = await area.CurriculoAsync(CurrentUserId!, HttpContext.RequestAborted);
        if (bytes is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(bytes, "application/pdf", "curriculo.pdf");
    }
}
