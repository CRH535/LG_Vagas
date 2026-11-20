using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

public sealed partial class AdminController
{
    [HttpGet("Usuarios"), HttpGet("/novo/admin/Usuarios", Order = 1)]
    public async Task<IActionResult> Usuarios(string? busca, int pagina = 1) =>
        PreviaAdmin ? AdminPorApi("usuarios", "admin/usuarios" + Request.QueryString, new AdminUsuariosViewModel()) :
            View(await administracao.UsuariosAsync(busca, pagina));

    [HttpPost("DesativarUsuario/{id:guid}")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> DesativarUsuario(Guid id, string? confirmacao) => AlterarEstado(id, false, confirmacao);

    [HttpPost("ReativarUsuario/{id:guid}")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ReativarUsuario(Guid id, string? confirmacao) => AlterarEstado(id, true, confirmacao);

    private async Task<IActionResult> AlterarEstado(Guid id, bool reativar, string? confirmacao)
    {
        await administracao.AlterarEstadoAsync(id, reativar, confirmacao);
        TempData["Sucesso"] = reativar
            ? "Conta reativada. Dados e permissões preservados; anúncios retirados de circulação continuam assim."
            : "Conta desativada e anúncios retirados de circulação. Os dados e permissões foram preservados.";
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpPost("ExcluirPermanentemente/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirPermanentemente(Guid id, string? confirmacao)
    {
        var resultado = await administracao.ExcluirPermanentementeAsync(id, confirmacao);
        if (!resultado.Deleted) return StatusCode(resultado.Status, Administracao.MensagemExclusao(resultado.Code));
        TempData["Sucesso"] = "Conta e dados associados excluídos permanentemente.";
        if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase))
            return Json(new { deleted = true });
        return RedirectToAction(nameof(Usuarios));
    }
}
