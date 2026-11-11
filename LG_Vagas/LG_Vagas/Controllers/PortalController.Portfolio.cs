using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Controllers;

public sealed partial class PortalController
{
    [HttpGet("Portfolio/{id}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Portfolio(string id)
    {
        var perfil = await db.Perfis.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == id);
        // Não revelar existência de perfis privados. O titular pode pré-visualizar.
        if (perfil is null || (!perfil.Publico && CurrentUserId != id)) return NotFound();
        var usuario = await users.FindByIdAsync(id);
        if (usuario is null) return NotFound();
        return View(new PortfolioViewModel(usuario.NomeCompleto, perfil));
    }

    [Authorize]
    [HttpPost("Curriculo")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(CurriculoValidator.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = CurriculoValidator.MaxBytes + 65536)]
    public async Task<IActionResult> EnviarCurriculo(IFormFile? arquivo, CancellationToken cancellationToken)
    {
        byte[] bytes;
        try { bytes = await CurriculoValidator.LerPdfAsync(arquivo, cancellationToken); }
        catch (InvalidDataException ex)
        {
            TempData["Erro"] = ex.Message;
            return RedirectToAction(nameof(Perfil));
        }
        var uid = CurrentUserId!;
        var curriculo = await db.Curriculos.FindAsync([uid], cancellationToken);
        if (curriculo is null)
        {
            curriculo = new CurriculoProfissional { UsuarioId = uid };
            db.Curriculos.Add(curriculo);
        }
        curriculo.Conteudo = bytes;
        curriculo.AtualizadoEmUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Sucesso"] = "Currículo salvo. Somente você pode baixá-lo; ele não é enviado nas candidaturas.";
        return RedirectToAction(nameof(Perfil));
    }

    [Authorize]
    [HttpGet("Curriculo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> BaixarCurriculo()
    {
        // Nunca recebe ID de terceiro nem utiliza nome/caminho fornecido no upload.
        var curriculo = await db.Curriculos.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == CurrentUserId);
        if (curriculo is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(curriculo.Conteudo, "application/pdf", "curriculo.pdf");
    }
}
