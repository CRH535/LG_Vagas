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
    public IActionResult Portfolio(string id)
    {
        return Guid.TryParse(id, out var perfilId)
            ? Redirect(Url.Content("~/novo/portfolio/" + perfilId))
            : NotFound();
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

    [Authorize]
    [HttpPost("Fotos/{tipo}")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(FotoProfissionalValidator.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = FotoProfissionalValidator.MaxBytes + 65536)]
    public async Task<IActionResult> EnviarFoto(string tipo, IFormFile? arquivo, [FromServices] AreaPessoal area, CancellationToken ct)
    {
        if (!FotoProfissionalValidator.TipoValido(tipo)) return NotFound();
        try { await area.SalvarFotoAsync(CurrentUserId!, tipo, arquivo, ct); }
        catch (InvalidDataException ex) { TempData["Erro"] = ex.Message; return RedirectToAction(nameof(Perfil)); }
        TempData["Sucesso"] = "Foto atualizada.";
        return RedirectToAction(nameof(Perfil));
    }

    [Authorize]
    [HttpPost("Fotos/{tipo}/remover")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoverFoto(string tipo, [FromServices] AreaPessoal area, CancellationToken ct)
    {
        if (!FotoProfissionalValidator.TipoValido(tipo)) return NotFound();
        await area.RemoverFotoAsync(CurrentUserId!, tipo, ct);
        TempData["Sucesso"] = "Foto removida.";
        return RedirectToAction(nameof(Perfil));
    }
}
