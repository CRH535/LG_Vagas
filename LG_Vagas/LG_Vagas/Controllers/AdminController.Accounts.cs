using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Controllers;

public sealed partial class AdminController
{
    [HttpGet("Usuarios")]
    public async Task<IActionResult> Usuarios(string? busca, int pagina = 1)
    {
        pagina = Math.Clamp(pagina, 1, 10000);
        busca = busca?.Trim();
        if (busca?.Length > 100) busca = busca[..100];
        var query = db.Perfis.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
            query = query.Where(x => x.NomeCompleto.Contains(busca));
        const int porPagina = 20;
        var total = await query.CountAsync();
        // Evita saltos absurdos, mas preserva a página solicitada.
        var maxPagina = Math.Max(1, (int)Math.Ceiling(total / (double)porPagina));
        pagina = Math.Min(pagina, maxPagina);
        var linhas = await query.OrderBy(x => x.NomeCompleto).Skip((pagina - 1) * porPagina).Take(porPagina)
            .Select(usuario => new AdminUsuarioViewModel
            {
                Id = usuario.UsuarioId,
                Nome = usuario.NomeCompleto,
                Email = "E-mail privado",
                Administrador = usuario.Papel == "administrador",
                Ativa = usuario.EstadoConta == "active" && usuario.ExcluidoEmUtc == null
            }).ToListAsync();
        var exclusoesPendentes = await users.PendingDeletionIdsAsync(linhas.Select(usuario => usuario.Id));
        foreach (var usuario in linhas) usuario.ExclusaoPendente = exclusoesPendentes.Contains(usuario.Id);
        return View(new AdminUsuariosViewModel
        {
            Itens = linhas, Busca = busca, Pagina = pagina, TotalPaginas = maxPagina, Total = total,
            UsuarioAtualId = users.GetUserId(User)
        });
    }

    [HttpPost("DesativarUsuario/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DesativarUsuario(Guid id, string? confirmacao)
        => await AlterarEstado(id, false, confirmacao);

    [HttpPost("ReativarUsuario/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReativarUsuario(Guid id, string? confirmacao)
        => await AlterarEstado(id, true, confirmacao);

    private async Task<IActionResult> AlterarEstado(Guid id, bool reativar, string? confirmacao)
    {
        if (confirmacao != (reativar ? "REATIVAR" : "DESATIVAR")) return BadRequest("Confirmação necessária.");
        try
        {
            var changed = await db.Database.SqlQuery<int>($"select public.admin_set_account_state({id},{reativar}) as \"Value\"").SingleAsync();
            if (changed == 0) return NotFound();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "55000")
        { return Conflict("A exclusão permanente já começou. Retome a exclusão; a conta não pode ser reativada."); }
        TempData["Sucesso"] = reativar
            ? "Conta reativada. Dados e permissões preservados; anúncios retirados de circulação continuam assim."
            : "Conta desativada e anúncios retirados de circulação. Os dados e permissões foram preservados.";
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpPost("ExcluirPermanentemente/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirPermanentemente(Guid id, string? confirmacao)
    {
        if (confirmacao != "EXCLUIR") return BadRequest("Digite EXCLUIR para confirmar a exclusão permanente.");
        if (id.ToString() == users.GetUserId(User)) return Forbid();
        var token = HttpContext.Items["SupabaseAccessToken"] as string;
        if (token is null) return Unauthorized();
        // The Edge Function repeats authorization, protects administrators and coordinates retries.
        var result = await lifecycle.DeleteAsync(id, token, HttpContext.RequestAborted);
        if (!result.Deleted)
            return StatusCode(result.Status, result.Code switch
            {
                "third_party_relationships" => "Exclusão bloqueada: há registros compartilhados com terceiros. Resolva esses vínculos antes de excluir.",
                "operation_in_progress" => "Uma exclusão desta conta já está em andamento. Aguarde e atualize a lista.",
                "forbidden" => "Esta conta ou operação está protegida.",
                "not_found" => "Conta não encontrada.",
                _ => "A exclusão não foi confirmada. Se ela já começou, a conta permanece bloqueada; atualize a lista e retome a exclusão."
            });
        TempData["Sucesso"] = "Conta e dados associados excluídos permanentemente.";
        if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase))
            return Json(new { deleted = true });
        return RedirectToAction(nameof(Usuarios));
    }

}
