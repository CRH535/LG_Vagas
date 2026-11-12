using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Controllers;

[Authorize(Roles="Administrador")]
[Route("Admin")]
public sealed partial class AdminController(PortalDbContext db, LG_Vagas.Services.SupabaseAccounts users,
    LG_Vagas.Services.AccountLifecycleClient lifecycle) : Controller
{
    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        var pedidos=await db.Permissoes.AsNoTracking().OrderBy(x=>x.Status == "Pendente" ? 0 : 1)
            .ThenByDescending(x=>x.CriadaEmUtc).Take(150).ToListAsync();
        var contas = await users.FindByIdsAsync(pedidos.Select(x => x.UsuarioId));
        var nomes = new Dictionary<string,string>();
        foreach (var id in pedidos.Select(x=>x.UsuarioId).Distinct())
        {
            contas.TryGetValue(id, out var user);
            nomes[id]=user is null ? "Conta indisponível" : user.NomeCompleto;
        }
        return View(new AdminDashboardViewModel {
            Solicitacoes=pedidos, Nomes=nomes,
            Usuarios=await db.Perfis.CountAsync(),
            Vagas=await db.Vagas.CountAsync(x=>x.Status == "published"),
            Servicos=await db.Servicos.CountAsync(x=>x.Status == "published")
        });
    }

    [HttpPost("Avaliar/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Avaliar(Guid id, string decisao, string? observacao)
    {
        if (decisao is not ("Aprovada" or "Recusada")) return BadRequest();
        if ((observacao?.Length ?? 0) > 500) return BadRequest("Observação excede 500 caracteres.");
        var pedido = await db.Permissoes.FirstOrDefaultAsync(x=>x.Id==id);
        if (pedido is null) return NotFound();
        // Evita usar um pedido de tipo inesperado para liberar outros recursos.
        if (pedido.Tipo is not ("Vaga" or "Servico")) return BadRequest();
        pedido.Status=decisao;
        pedido.Observacao=observacao?.Trim();
        pedido.AvaliadaEmUtc=DateTime.UtcNow;
        pedido.AvaliadorId=users.GetUserId(User);
        await db.SaveChangesAsync();
        TempData["Sucesso"]=$"Solicitação {decisao.ToLowerInvariant()} e registrada no banco.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Moderacao")]
    public async Task<IActionResult> Moderacao()
    {
        ViewBag.Vagas = await db.Vagas.AsNoTracking().OrderByDescending(x=>x.Id).Take(100).ToListAsync();
        ViewBag.Servicos = await db.Servicos.AsNoTracking().OrderByDescending(x=>x.Id).Take(100).ToListAsync();
        ViewBag.VagasExemplo = new List<Vaga>();
        ViewBag.ServicosExemplo = new List<Servico>();
        return View();
    }

    [HttpPost("ModeracaoVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModeracaoVaga(Guid id)
    {
        var vaga=await db.Vagas.FindAsync(id);
        if (vaga is null) return NotFound();
        if (vaga.Status is "closed" or "cancelled") return Conflict("Esta vaga foi encerrada definitivamente.");
        vaga.Ativa=!vaga.Ativa;
        vaga.BloqueadaPelaModeracao=!vaga.Ativa;
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Estado da vaga registrado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ModeracaoServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModeracaoServico(Guid id)
    {
        var servico=await db.Servicos.FindAsync(id);
        if (servico is null) return NotFound();
        if (servico.Status == "closed") return Conflict("Este serviço foi encerrado definitivamente.");
        servico.Ativo=!servico.Ativo;
        servico.BloqueadoPelaModeracao=!servico.Ativo;
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Estado do serviço registrado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirExemplos")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirExemplos()
    {
        var (vagasExcluidas, servicosExcluidos) = await PortalDeletionService.ExcluirExemplosAsync(db);
        TempData["Sucesso"] = $"Exemplos excluídos definitivamente: {vagasExcluidas} vaga(s) e {servicosExcluidos} serviço(s). Anúncios reais foram preservados.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirVaga(Guid id)
    {
        if (!await PortalDeletionService.ExcluirVagaAsync(db, id)) return NotFound();
        TempData["Sucesso"] = "Vaga retirada de circulação. O histórico foi preservado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirServico(Guid id)
    {
        if (!await PortalDeletionService.ExcluirServicoAsync(db, id)) return NotFound();
        TempData["Sucesso"] = "Serviço retirado de circulação. O histórico foi preservado.";
        return RedirectToAction(nameof(Moderacao));
    }

}
