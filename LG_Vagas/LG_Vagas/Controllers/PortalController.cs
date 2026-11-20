using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Controllers;

// Tudo neste módulo é adicionado sem alterar AccountController ou HomeController.
[Route("Portal")]
public sealed partial class PortalController : Controller
{
    private readonly LG_Vagas.Services.SupabaseAccounts users;
    private readonly ILogger<PortalController> logger;

    public PortalController(LG_Vagas.Services.SupabaseAccounts users, ILogger<PortalController> logger)
    {
        this.users = users;
        this.logger = logger;
    }

    private string? CurrentUserId => users.GetUserId(User);
    private bool PreviaGestao => ViewData["PreviaGestao"] is true;

    private ViewResult GestaoPorApi(string tela, string rota, object model)
    {
        ViewData["PreviaTela"] = tela;
        ViewData["PreviaApi"] = rota;
        return View(model);
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (Request.Path.StartsWithSegments("/novo/gestao", out var rota))
        {
            ViewData["PreviaGestao"] = true;
            ViewData["PreviaLegado"] = Url.Content("~/Portal" + rota) + Request.QueryString;
            Response.Headers.CacheControl = "no-store";
        }
        base.OnActionExecuting(context);
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index([FromServices] ConsultaPortal consulta) =>
        View(await consulta.ResumoAsync(User, HttpContext.RequestAborted));

    [HttpGet("Vagas")]
    public async Task<IActionResult> Vagas(string? busca, string? modalidade, [FromServices] ConsultaVagas consulta)
    {
        var vagas = await consulta.ListarAsync(busca, modalidade, HttpContext.RequestAborted);
        return View(new VagasViewModel { Itens = vagas, Busca = busca, Modalidade = modalidade });
    }

    [HttpGet("/novo/vagas")]
    [AllowAnonymous]
    public IActionResult VagasPreview() => View();

    [HttpGet("Vaga/{id:guid}")]
    public async Task<IActionResult> Vaga(Guid id, [FromServices] ConsultaPortal consulta)
    {
        var detalhe = await consulta.VagaAsync(id, CurrentUserId, HttpContext.RequestAborted);
        if (detalhe is null) return NotFound();
        ViewBag.UsuarioId = CurrentUserId;
        ViewBag.JaCandidatou = detalhe.JaCandidatou;
        ViewBag.Salva = detalhe.Salva;
        return View(detalhe.Vaga);
    }

    [HttpGet("Servicos")]
    public async Task<IActionResult> Servicos(string? busca, string? categoria, [FromServices] ConsultaPortal consulta)
    {
        var servicos = await consulta.ListarServicosAsync(busca, categoria, HttpContext.RequestAborted);
        return View(new ServicosViewModel { Itens = servicos, Busca = busca, Categoria = categoria });
    }

    [HttpGet("Servico/{id:guid}")]
    public async Task<IActionResult> Servico(Guid id, [FromServices] ConsultaPortal consulta)
    {
        var servico = await consulta.ServicoAsync(id, HttpContext.RequestAborted);
        return servico is null ? NotFound() : View(servico);
    }

    [Authorize]
    [HttpGet("Perfil")]
    public async Task<IActionResult> Perfil([FromServices] AreaPessoal area)
    {
        var me = await users.GetUserAsync(User);
        if (me is null) return Challenge();
        var perfil = await area.PerfilAsync(me, HttpContext.RequestAborted);
        return MostrarPerfil(perfil, perfil.Perfil);
    }

    [Authorize]
    [HttpPost("Perfil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Perfil(EditarPerfilForm model, [FromServices] AreaPessoal area)
    {
        var me = await users.GetUserAsync(User);
        if (me is null) return Challenge();
        if (!ModelState.IsValid)
            return MostrarPerfil(await area.PerfilAsync(me, HttpContext.RequestAborted), model);

        await area.SalvarPerfilAsync(me, model, HttpContext.RequestAborted);
        TempData["Sucesso"] = "Seu perfil foi atualizado.";
        return RedirectToAction(nameof(Perfil));
    }

    private ViewResult MostrarPerfil(PerfilPessoal perfil, EditarPerfilForm model)
    {
        ViewBag.Nome = perfil.Nome;
        ViewBag.Email = perfil.Email;
        ViewBag.UsuarioId = perfil.UsuarioId;
        ViewBag.TemCurriculo = perfil.TemCurriculo;
        ViewBag.TemPerfil = perfil.TemPerfil;
        return View(nameof(Perfil), model);
    }

    [Authorize]
    [HttpGet("Candidaturas"), HttpGet("/novo/gestao/Candidaturas", Order = 1)]
    public async Task<IActionResult> Candidaturas([FromServices] GestaoPortal gestao) =>
        PreviaGestao ? GestaoPorApi("candidaturas", "me/candidaturas", new List<Candidatura>()) :
            View(await gestao.CandidaturasAsync());

    [Authorize]
    [HttpGet("Candidatar/{id:guid}"), HttpGet("/novo/gestao/Candidatar/{id:guid}", Order = 1)]
    public async Task<IActionResult> Candidatar(Guid id, [FromServices] GestaoPortal gestao)
    {
        if (PreviaGestao) return GestaoPorApi("candidatar", $"vagas/{id}/formulario-candidatura", new Vaga { Id = id });
        try { return View(await gestao.VagaParaCandidaturaAsync(id)); }
        catch (FalhaPortal ex) when (ex.Status is 400 or 409) { return RedirectToAction(nameof(Vaga), new { id }); }
    }

    [Authorize]
    [HttpPost("Candidatar/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Candidatar(Guid id, [FromForm] string? mensagem, [FromServices] GestaoPortal gestao)
    {
        try { await gestao.CandidatarAsync(id, mensagem); }
        catch (FalhaPortal ex) when (ex.Status == 409)
        {
            TempData["Info"] = ex.Message;
            return RedirectToAction(nameof(Vaga), new { id });
        }
        catch (FalhaPortal ex) when (ex.Status == 400 && mensagem?.Length > 1000)
        {
            TempData["Erro"] = ex.Message;
            return RedirectToAction(nameof(Candidatar), new { id });
        }
        catch (DbUpdateException)
        {
            logger.LogError("Falha ao registrar candidatura para a vaga {VagaId}.", id);
            TempData["Erro"] = "Não foi possível registrar sua candidatura. Tente novamente.";
            return RedirectToAction(nameof(Candidatar), new { id });
        }
        TempData["Sucesso"] = "Candidatura registrada com sucesso.";
        return RedirectToAction(nameof(Candidaturas));
    }

    [Authorize]
    [HttpPost("Salvar/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Salvar(Guid id, [FromServices] AreaPessoal area)
    {
        var salvo = await area.DefinirFavoritoAsync(CurrentUserId!, id, null, HttpContext.RequestAborted);
        if (salvo is null) return NotFound();
        if (salvo.Value) TempData["Sucesso"] = "Vaga salva.";
        else TempData["Info"] = "Vaga removida dos salvos.";
        return RedirectToAction(nameof(Vaga), new { id });
    }

    [Authorize]
    [HttpGet("Salvas")]
    public async Task<IActionResult> Salvas([FromServices] AreaPessoal area) =>
        View(await area.FavoritosAsync(CurrentUserId!, HttpContext.RequestAborted));

    [Authorize]
    [HttpGet("PublicarVaga"), HttpGet("/novo/gestao/PublicarVaga", Order = 1)]
    public async Task<IActionResult> PublicarVaga([FromServices] GestaoPortal gestao)
    {
        if (PreviaGestao) return GestaoPorApi("publicacao", "me/permissoes?tipo=Vaga", new PublicarVagaForm());
        if (!await gestao.PodePublicarAsync("Vaga")) return RedirecionarPermissao("Vaga");
        return View(new PublicarVagaForm());
    }

    [Authorize]
    [HttpPost("PublicarVaga")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublicarVaga(PublicarVagaForm model, [FromServices] GestaoPortal gestao)
    {
        ValidarVaga(model, "Escolha uma modalidade válida.", "Escolha um tipo de contrato válido.");
        if (!ModelState.IsValid) return await gestao.PodePublicarAsync("Vaga") ? View(model) : Forbid();
        var id = await gestao.PublicarVagaAsync(model);
        TempData["Sucesso"] = "Vaga publicada com sucesso.";
        return RedirectToAction(nameof(Vaga), new { id });
    }

    [Authorize]
    [HttpGet("PublicarServico"), HttpGet("/novo/gestao/PublicarServico", Order = 1)]
    public async Task<IActionResult> PublicarServico([FromServices] GestaoPortal gestao)
    {
        if (PreviaGestao) return GestaoPorApi("publicacao", "me/permissoes?tipo=Servico", new PublicarServicoForm());
        if (!await gestao.PodePublicarAsync("Servico")) return RedirecionarPermissao("Servico");
        return View(new PublicarServicoForm());
    }

    [Authorize]
    [HttpPost("PublicarServico")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublicarServico(PublicarServicoForm model, [FromServices] GestaoPortal gestao)
    {
        if (!ModelState.IsValid) return await gestao.PodePublicarAsync("Servico") ? View(model) : Forbid();
        var id = await gestao.PublicarServicoAsync(model);
        TempData["Sucesso"] = "Serviço publicado com sucesso.";
        return RedirectToAction(nameof(Servico), new { id });
    }

    [Authorize]
    [HttpGet("MeusAnuncios"), HttpGet("/novo/gestao/MeusAnuncios", Order = 1)]
    public async Task<IActionResult> MeusAnuncios([FromServices] GestaoPortal gestao) =>
        PreviaGestao ? GestaoPorApi("anuncios", "me/anuncios", new MeusAnunciosViewModel()) :
            View(await gestao.MeusAnunciosAsync());

    private IActionResult RedirecionarPermissao(string tipo) => RedirectToAction(nameof(SolicitarPermissao), new { tipo });

    private void ValidarVaga(PublicarVagaForm model, string erroModalidade, string erroContrato)
    {
        if (!JobOptions.Modalidades.Contains(model.Modalidade)) ModelState.AddModelError(nameof(model.Modalidade), erroModalidade);
        if (!JobOptions.Contratos.Contains(model.TipoContrato)) ModelState.AddModelError(nameof(model.TipoContrato), erroContrato);
    }
}
