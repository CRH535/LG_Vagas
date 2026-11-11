using LG_Vagas.Data;
using LG_Vagas.Models;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Controllers;

[Authorize(Roles="Administrador")]
[Route("Admin")]
public sealed class AdminController(PortalDbContext db, UserManager<ApplicationUser> users, ILogger<AdminController> logger) : Controller
{
    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        var pedidos=await db.Permissoes.AsNoTracking().OrderBy(x=>x.Status == "Pendente" ? 0 : 1)
            .ThenByDescending(x=>x.CriadaEmUtc).Take(150).ToListAsync();
        var nomes = new Dictionary<string,string>();
        foreach (var id in pedidos.Select(x=>x.UsuarioId).Distinct())
        {
            var user=await users.FindByIdAsync(id);
            nomes[id]=user is null ? "Conta indisponível" : $"{user.NomeCompleto} ({user.Email})";
        }
        return View(new AdminDashboardViewModel {
            Solicitacoes=pedidos, Nomes=nomes,
            Usuarios=users.Users.Count(),
            Vagas=await db.Vagas.CountAsync(x=>x.Ativa),
            Servicos=await db.Servicos.CountAsync(x=>x.Ativo)
        });
    }

    [HttpPost("Avaliar/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Avaliar(int id, string decisao, string? observacao)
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
        ViewBag.Vagas = await db.Vagas.AsNoTracking().Where(x=>!x.Demonstracao).OrderByDescending(x=>x.Id).Take(100).ToListAsync();
        ViewBag.Servicos = await db.Servicos.AsNoTracking().Where(x=>!x.Demonstracao).OrderByDescending(x=>x.Id).Take(100).ToListAsync();
        ViewBag.VagasExemplo = await db.Vagas.AsNoTracking().Where(x=>x.Demonstracao).OrderBy(x=>x.Id).ToListAsync();
        ViewBag.ServicosExemplo = await db.Servicos.AsNoTracking().Where(x=>x.Demonstracao).OrderBy(x=>x.Id).ToListAsync();
        return View();
    }

    [HttpPost("ModeracaoVaga/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModeracaoVaga(int id)
    {
        var vaga=await db.Vagas.FindAsync(id);
        if (vaga is null) return NotFound();
        vaga.Ativa=!vaga.Ativa;
        vaga.BloqueadaPelaModeracao=!vaga.Ativa;
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Estado da vaga registrado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ModeracaoServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModeracaoServico(int id)
    {
        var servico=await db.Servicos.FindAsync(id);
        if (servico is null) return NotFound();
        servico.Ativo=!servico.Ativo;
        servico.BloqueadoPelaModeracao=!servico.Ativo;
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Estado do serviço registrado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpGet("Usuarios")]
    public async Task<IActionResult> Usuarios(string? busca, int pagina = 1)
    {
        pagina = Math.Clamp(pagina, 1, 10000);
        busca = busca?.Trim();
        if (busca?.Length > 100) busca = busca[..100];
        var query = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
            query = query.Where(x => x.Email!.Contains(busca) || x.NomeCompleto.Contains(busca));
        const int porPagina = 20;
        var total = await query.CountAsync();
        // Evita saltos absurdos, mas preserva a página solicitada.
        var maxPagina = Math.Max(1, (int)Math.Ceiling(total / (double)porPagina));
        pagina = Math.Min(pagina, maxPagina);
        var lista = await query.OrderBy(x => x.Email).Skip((pagina - 1) * porPagina).Take(porPagina).ToListAsync();
        var linhas = new List<AdminUsuarioViewModel>();
        foreach (var usuario in lista)
        {
            linhas.Add(new AdminUsuarioViewModel
            {
                Id = usuario.Id,
                Nome = usuario.NomeCompleto,
                Email = usuario.Email ?? "",
                Administrador = await users.IsInRoleAsync(usuario, "Administrador")
            });
        }
        return View(new AdminUsuariosViewModel
        {
            Itens = linhas, Busca = busca, Pagina = pagina, TotalPaginas = maxPagina, Total = total,
            UsuarioAtualId = users.GetUserId(User)
        });
    }

    [HttpPost("ExcluirUsuario/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirUsuario(string id, string? confirmacao)
    {
        if (string.IsNullOrWhiteSpace(id)) return BadRequest();
        if (!string.Equals(confirmacao?.Trim(), "EXCLUIR", StringComparison.Ordinal))
        {
            TempData["Erro"] = "Digite EXCLUIR para confirmar a operação.";
            return RedirectToAction(nameof(Usuarios));
        }
        if (id == users.GetUserId(User)) return BadRequest("Não é possível excluir sua própria conta administrativa.");
        var usuario = await users.FindByIdAsync(id);
        if (usuario is null) return NotFound();
        if (await users.IsInRoleAsync(usuario, "Administrador"))
            return BadRequest("Uma conta administrativa não pode ser excluída por esta tela.");

        // Banco do Identity separado do banco do portal: limpezas não são atômicas
        // entre os dois arquivos; em caso de erro o sistema registra o problema.
        var result = await users.DeleteAsync(usuario);
        if (!result.Succeeded)
        {
            TempData["Erro"] = "Não foi possível excluir a conta.";
            return RedirectToAction(nameof(Usuarios));
        }
        try
        {
            await PortalDeletionService.ExcluirDadosUsuarioAsync(db, id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao limpar registros da conta excluída {UsuarioId}", id);
            TempData["Erro"] = "A conta foi excluída, mas a limpeza dos registros relacionados falhou. Verifique os logs e o banco de dados.";
            return RedirectToAction(nameof(Usuarios));
        }
        TempData["Sucesso"] = "Conta e registros associados excluídos.";
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpPost("ExcluirExemplos")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirExemplos()
    {
        var (vagasExcluidas, servicosExcluidos) = await PortalDeletionService.ExcluirExemplosAsync(db);
        TempData["Sucesso"] = $"Exemplos excluídos definitivamente: {vagasExcluidas} vaga(s) e {servicosExcluidos} serviço(s). Anúncios reais foram preservados.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirVaga/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirVaga(int id)
    {
        if (!await PortalDeletionService.ExcluirVagaAsync(db, id)) return NotFound();
        TempData["Sucesso"] = "Vaga excluída definitivamente pela administração.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirServico(int id)
    {
        if (!await PortalDeletionService.ExcluirServicoAsync(db, id)) return NotFound();
        TempData["Sucesso"] = "Serviço excluído definitivamente pela administração.";
        return RedirectToAction(nameof(Moderacao));
    }

}
