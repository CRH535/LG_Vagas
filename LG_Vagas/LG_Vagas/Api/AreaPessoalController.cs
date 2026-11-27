using LG_Vagas.Aplicacao;
using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Api;

[ApiController, Authorize, AutoValidateAntiforgeryToken, UsaTransacaoPortal]
[Route("api/v1/me")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AreaPessoalController(AreaPessoal area, SupabaseAccounts contas) : ControllerBase
{
    private string UsuarioId => contas.GetUserId(User)!;

    [HttpGet("perfil")]
    public async Task<ActionResult<PerfilPessoal>> Perfil(CancellationToken ct) =>
        await area.PerfilAsync((await contas.GetUserAsync(User))!, ct);

    [HttpPut("perfil")]
    public async Task<ActionResult<PerfilPessoal>> SalvarPerfil(EditarPerfilForm dados, CancellationToken ct)
    {
        var conta = (await contas.GetUserAsync(User))!;
        await area.SalvarPerfilAsync(conta, dados, ct);
        return await area.PerfilAsync(conta, ct);
    }

    [HttpPut("curriculo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(CurriculoValidator.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = CurriculoValidator.MaxBytes + 65536)]
    public async Task<IActionResult> SalvarCurriculo(IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo?.Length > CurriculoValidator.MaxBytes)
            return Problem("O PDF excede o limite de 2 MiB.", statusCode: 413);
        try { await area.SalvarCurriculoAsync(UsuarioId, arquivo, ct); }
        catch (InvalidDataException ex) { return Problem(ex.Message, statusCode: 400); }
        return NoContent();
    }

    [HttpGet("curriculo")]
    public async Task<IActionResult> Curriculo(CancellationToken ct)
    {
        var bytes = await area.CurriculoAsync(UsuarioId, ct);
        if (bytes is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(bytes, "application/pdf", "curriculo.pdf");
    }

    [HttpGet("fotos/{tipo}")]
    public async Task<IActionResult> Foto(string tipo, CancellationToken ct)
    {
        if (!FotoProfissionalValidator.TipoValido(tipo)) return NotFound();
        var foto = await area.FotoAsync(UsuarioId, tipo, ct);
        if (foto is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(foto.Conteudo, foto.ContentType);
    }

    [HttpPut("fotos/{tipo}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FotoProfissionalValidator.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = FotoProfissionalValidator.MaxBytes + 65536)]
    public async Task<IActionResult> SalvarFoto(string tipo, IFormFile? arquivo, CancellationToken ct)
    {
        if (!FotoProfissionalValidator.TipoValido(tipo)) return NotFound();
        if (arquivo?.Length > FotoProfissionalValidator.MaxBytes)
            return Problem("A imagem excede o limite de 2 MiB.", statusCode: 413);
        try { await area.SalvarFotoAsync(UsuarioId, tipo, arquivo, ct); }
        catch (InvalidDataException ex) { return Problem(ex.Message, statusCode: 400); }
        return NoContent();
    }

    [HttpDelete("fotos/{tipo}")]
    public async Task<IActionResult> RemoverFoto(string tipo, CancellationToken ct)
    {
        if (!FotoProfissionalValidator.TipoValido(tipo)) return NotFound();
        await area.RemoverFotoAsync(UsuarioId, tipo, ct);
        return NoContent();
    }

    [HttpGet("favoritos")]
    public async Task<VagasResposta> Favoritos(CancellationToken ct) =>
        new((await area.FavoritosAsync(UsuarioId, ct)).Select(VagaResumo.De).ToArray());

    [HttpPut("favoritos/{id:guid}")]
    public async Task<IActionResult> SalvarFavorito(Guid id, CancellationToken ct) =>
        await area.DefinirFavoritoAsync(UsuarioId, id, true, ct) is null ? NotFound() : NoContent();

    [HttpDelete("favoritos/{id:guid}")]
    public async Task<IActionResult> RemoverFavorito(Guid id, CancellationToken ct)
    {
        await area.DefinirFavoritoAsync(UsuarioId, id, false, ct);
        return NoContent();
    }
}
