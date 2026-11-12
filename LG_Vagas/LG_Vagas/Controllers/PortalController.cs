using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LG_Vagas.Controllers;

// Tudo neste módulo é adicionado sem alterar AccountController ou HomeController.
[Route("Portal")]
public sealed partial class PortalController : Controller
{
    private readonly PortalDbContext db;
    private readonly LG_Vagas.Services.SupabaseAccounts users;
    private readonly ILogger<PortalController> logger;

    public PortalController(PortalDbContext db, LG_Vagas.Services.SupabaseAccounts users, ILogger<PortalController> logger)
    {
        this.db = db;
        this.users = users;
        this.logger = logger;
    }

    private string? CurrentUserId => users.GetUserId(User);
    private static string Clean(string? value) => (value ?? "").Trim();
    private bool PodeGerenciarAnuncio(string autorId) => autorId == CurrentUserId || User.IsInRole("Administrador");

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        var current = User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null;
        var model = new PortalHomeViewModel
        {
            Nome = current?.NomeCompleto ?? "Visitante",
            Vagas = await db.Vagas.AsNoTracking().Where(x => x.Status == "published").OrderByDescending(x => x.CriadaEmUtc).Take(4).ToListAsync(),
            Servicos = await db.Servicos.AsNoTracking().Where(x => x.Status == "published").OrderByDescending(x => x.CriadoEmUtc).Take(3).ToListAsync(),
            TotalVagas = await db.Vagas.CountAsync(x => x.Status == "published"),
            TotalServicos = await db.Servicos.CountAsync(x => x.Status == "published"),
            MinhasCandidaturas = current is null ? 0 : await db.Candidaturas.CountAsync(x => x.CandidatoId == current.Id)
        };
        return View(model);
    }

    [HttpGet("Vagas")]
    public async Task<IActionResult> Vagas(string? busca, string? modalidade)
    {
        var query = db.Vagas.AsNoTracking().Where(x => x.Status == "published").AsQueryable();
        if (!string.IsNullOrWhiteSpace(busca)) { var b = Clean(busca); query = query.Where(x => x.Titulo.Contains(b) || x.Empresa.Contains(b) || x.Descricao.Contains(b)); }
        if (!string.IsNullOrWhiteSpace(modalidade)) { var m = Clean(modalidade); query = query.Where(x => x.Modalidade == m); }
        return View(new VagasViewModel { Itens = await query.OrderByDescending(x => x.CriadaEmUtc).Take(100).ToListAsync(), Busca = busca, Modalidade = modalidade });
    }

    [HttpGet("Vaga/{id:guid}")]
    public async Task<IActionResult> Vaga(Guid id)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (vaga is null) return NotFound();
        ViewBag.UsuarioId = CurrentUserId;
        ViewBag.JaCandidatou = CurrentUserId is string uid && await db.Candidaturas.AnyAsync(x => x.CandidatoId == uid && x.VagaId == id);
        ViewBag.Salva = CurrentUserId is string sid && await db.VagasSalvas.AnyAsync(x => x.UsuarioId == sid && x.VagaId == id);
        return View(vaga);
    }

    [HttpGet("Servicos")]
    public async Task<IActionResult> Servicos(string? busca, string? categoria)
    {
        var query = db.Servicos.AsNoTracking().Where(x => x.Status == "published").AsQueryable();
        if (!string.IsNullOrWhiteSpace(busca)) { var b = Clean(busca); query = query.Where(x => x.Titulo.Contains(b) || x.Descricao.Contains(b) || (x.Cidade != null && x.Cidade.Contains(b))); }
        if (!string.IsNullOrWhiteSpace(categoria)) { var c = Clean(categoria); query = query.Where(x => x.Categoria == c); }
        return View(new ServicosViewModel { Itens = await query.OrderByDescending(x => x.CriadoEmUtc).Take(100).ToListAsync(), Busca = busca, Categoria = categoria });
    }

    [HttpGet("Servico/{id:guid}")]
    public async Task<IActionResult> Servico(Guid id)
    {
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return servico is null ? NotFound() : View(servico);
    }

    [Authorize]
    [HttpGet("Perfil")]
    public async Task<IActionResult> Perfil()
    {
        var me = await users.GetUserAsync(User);
        if (me is null) return Challenge();
        var perfil = await db.Perfis.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == me.Id);
        ViewBag.Nome = me.NomeCompleto;
        ViewBag.Email = me.Email;
        ViewBag.TemCurriculo = await db.Curriculos.AnyAsync(x => x.UsuarioId == me.Id);
        ViewBag.UsuarioId = me.Id;
        ViewBag.TemPerfil = perfil is not null;
        return View(new EditarPerfilForm
        {
            Area = perfil?.Area,
            Cidade = perfil?.Cidade,
            Apresentacao = perfil?.Apresentacao,
            TituloProfissional = perfil?.TituloProfissional,
            LinkedInUrl = perfil?.LinkedInUrl,
            Experiencias = perfil?.Experiencias,
            Formacao = perfil?.Formacao,
            Competencias = perfil?.Competencias,
            Certificacoes = perfil?.Certificacoes,
            Projetos = perfil?.Projetos,
            SiteProfissional = perfil?.SiteProfissional,
            Publico = perfil?.Publico ?? false
        });
    }

    [Authorize]
    [HttpPost("Perfil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Perfil(EditarPerfilForm model)
    {
        if (!ModelState.IsValid)
        {
            var me = await users.GetUserAsync(User); ViewBag.Nome = me?.NomeCompleto; ViewBag.Email = me?.Email;
            ViewBag.UsuarioId = CurrentUserId;
            ViewBag.TemCurriculo = await db.Curriculos.AnyAsync(x => x.UsuarioId == CurrentUserId);
            ViewBag.TemPerfil = await db.Perfis.AnyAsync(x => x.UsuarioId == CurrentUserId);
            return View(model);
        }
        var uid = CurrentUserId!;
        var perfil = await db.Perfis.FirstOrDefaultAsync(x => x.UsuarioId == uid);
        if (perfil is null) { perfil = new PerfilProfissional { UsuarioId = uid, NomeCompleto = (await users.GetUserAsync(User))!.NomeCompleto }; db.Perfis.Add(perfil); }
        perfil.Area = Clean(model.Area); perfil.Cidade = Clean(model.Cidade); perfil.Apresentacao = Clean(model.Apresentacao);
        perfil.TituloProfissional = Clean(model.TituloProfissional); perfil.LinkedInUrl = Clean(model.LinkedInUrl);
        perfil.Experiencias = Clean(model.Experiencias); perfil.Formacao = Clean(model.Formacao);
        perfil.Certificacoes = Clean(model.Certificacoes); perfil.Competencias = Clean(model.Competencias); perfil.Projetos = Clean(model.Projetos);
        perfil.SiteProfissional = Clean(model.SiteProfissional); perfil.Publico = model.Publico;
        perfil.AtualizadoEmUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["Sucesso"] = "Seu perfil foi atualizado.";
        return RedirectToAction(nameof(Perfil));
    }

    [Authorize]
    [HttpGet("Candidaturas")]
    public async Task<IActionResult> Candidaturas()
    {
        var uid = CurrentUserId!;
        var itens = await db.Candidaturas.IgnoreQueryFilters().AsNoTracking().Include(x => x.Vaga).Where(x => x.CandidatoId == uid).OrderByDescending(x => x.CriadaEmUtc).ToListAsync();
        return View(itens);
    }

    [Authorize]
    [HttpGet("Candidatar/{id:guid}")]
    public async Task<IActionResult> Candidatar(Guid id)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (vaga is null) return NotFound();
        if (vaga.Demonstracao || !vaga.Ativa || vaga.AutorId == CurrentUserId) return RedirectToAction(nameof(Vaga), new { id });
        if (await db.Candidaturas.AnyAsync(x => x.VagaId == id && x.CandidatoId == CurrentUserId))
            return RedirectToAction(nameof(Vaga), new { id });
        return View(vaga);
    }

    [Authorize]
    [HttpPost("Candidatar/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Candidatar(Guid id, [FromForm] string? mensagem)
    {
        var vaga = await db.Vagas.FindAsync(id);
        if (vaga is null) return NotFound();
        if (vaga.Demonstracao || !vaga.Ativa || vaga.AutorId == CurrentUserId) return BadRequest("Esta vaga não aceita candidaturas.");
        var uid = CurrentUserId!;
        if (await db.Candidaturas.AnyAsync(x => x.CandidatoId == uid && x.VagaId == id))
        {
            TempData["Info"] = "Você já se candidatou a esta vaga.";
            return RedirectToAction(nameof(Vaga), new { id });
        }
        if ((mensagem?.Length ?? 0) > 1000)
        {
            TempData["Erro"] = "A mensagem deve ter no máximo 1000 caracteres.";
            return RedirectToAction(nameof(Candidatar), new { id });
        }
        // Não registra currículo/arquivos sem infraestrutura de armazenamento e privacidade.
        db.Candidaturas.Add(new Candidatura { VagaId = id, CandidatoId = uid, Mensagem = Clean(mensagem) });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when ((ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }))
        {
            TempData["Info"] = "A candidatura já foi registrada.";
            return RedirectToAction(nameof(Vaga), new { id });
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Falha ao registrar candidatura para a vaga {VagaId}", id);
            TempData["Erro"] = "Não foi possível registrar sua candidatura. Tente novamente.";
            return RedirectToAction(nameof(Candidatar), new { id });
        }
        TempData["Sucesso"] = "Candidatura registrada com sucesso.";
        return RedirectToAction(nameof(Candidaturas));
    }

    [Authorize]
    [HttpPost("Salvar/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Salvar(Guid id)
    {
        if (!await db.Vagas.AnyAsync(x => x.Id == id)) return NotFound();
        var uid = CurrentUserId!;
        var salvo = await db.VagasSalvas.FirstOrDefaultAsync(x => x.UsuarioId == uid && x.VagaId == id);
        if (salvo is null) { db.VagasSalvas.Add(new VagaSalva { UsuarioId = uid, VagaId = id }); TempData["Sucesso"] = "Vaga salva."; }
        else { db.VagasSalvas.Remove(salvo); TempData["Info"] = "Vaga removida dos salvos."; }
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Vaga), new { id });
    }

    [Authorize]
    [HttpGet("Salvas")]
    public async Task<IActionResult> Salvas()
    {
        var uid = CurrentUserId!;
        var lista = await db.VagasSalvas.AsNoTracking().Include(x => x.Vaga).Where(x => x.UsuarioId == uid).OrderByDescending(x => x.CriadaEmUtc).Select(x => x.Vaga).ToListAsync();
        return View(lista);
    }

    [Authorize]
    [HttpGet("PublicarVaga")]
    public async Task<IActionResult> PublicarVaga()
    {
        if (!await PodePublicarAsync("Vaga")) return RedirectToAction(nameof(SolicitarPermissao), new { tipo = "Vaga" });
        return View(new PublicarVagaForm());
    }

    [Authorize]
    [HttpPost("PublicarVaga")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublicarVaga(PublicarVagaForm model)
    {
        if (!await PodePublicarAsync("Vaga")) return Forbid();
        if (!JobOptions.Modalidades.Contains(model.Modalidade)) ModelState.AddModelError(nameof(model.Modalidade), "Escolha uma modalidade válida.");
        if (!JobOptions.Contratos.Contains(model.TipoContrato)) ModelState.AddModelError(nameof(model.TipoContrato), "Escolha um tipo de contrato válido.");
        if (!ModelState.IsValid) return View(model);
        var vaga = new Vaga { Titulo = Clean(model.Titulo), Empresa = Clean(model.Empresa), Cidade = Clean(model.Cidade), Modalidade = model.Modalidade, TipoContrato = model.TipoContrato, FaixaSalarial = Clean(model.FaixaSalarial), Descricao = Clean(model.Descricao), Requisitos = Clean(model.Requisitos), AutorId = CurrentUserId! };
        var empresa = new Empresa { Nome = vaga.Empresa, NomeFantasia = vaga.Empresa, ProprietarioId = CurrentUserId! };
        db.Empresas.Add(empresa); vaga.EmpresaId = empresa.Id;
        db.Vagas.Add(vaga); await db.SaveChangesAsync();
        TempData["Sucesso"] = "Vaga publicada com sucesso.";
        return RedirectToAction(nameof(Vaga), new { id = vaga.Id });
    }

    [Authorize]
    [HttpGet("PublicarServico")]
    public async Task<IActionResult> PublicarServico()
    {
        if (!await PodePublicarAsync("Servico")) return RedirectToAction(nameof(SolicitarPermissao), new { tipo = "Servico" });
        return View(new PublicarServicoForm());
    }

    [Authorize]
    [HttpPost("PublicarServico")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublicarServico(PublicarServicoForm model)
    {
        if (!await PodePublicarAsync("Servico")) return Forbid();
        if (!ModelState.IsValid) return View(model);
        var me = await users.GetUserAsync(User);
        if (me is null) return Challenge();
        var servico = new Servico { Titulo = Clean(model.Titulo), Categoria = Clean(model.Categoria), Cidade = Clean(model.Cidade), Descricao = Clean(model.Descricao), PrecoIndicativo = Clean(model.PrecoIndicativo), Profissional = me.NomeCompleto, AutorId = me.Id };
        db.Servicos.Add(servico); await db.SaveChangesAsync();
        TempData["Sucesso"] = "Serviço publicado com sucesso.";
        return RedirectToAction(nameof(Servico), new { id = servico.Id });
    }

    [Authorize]
    [HttpGet("MeusAnuncios")]
    public async Task<IActionResult> MeusAnuncios()
    {
        var uid = CurrentUserId!;
        return View(new MeusAnunciosViewModel
        {
            Vagas = await db.Vagas.AsNoTracking().Where(x => x.AutorId == uid).OrderByDescending(x => x.Id).ToListAsync(),
            Servicos = await db.Servicos.AsNoTracking().Where(x => x.AutorId == uid).OrderByDescending(x => x.Id).ToListAsync()
        });
    }
}
