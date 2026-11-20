using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LG_Vagas.Controllers;

[Authorize(Roles = "Administrador")]
[Route("Admin")]
public sealed partial class AdminController(Administracao administracao) : Controller
{
    private bool PreviaAdmin => ViewData["PreviaAdmin"] is true;

    private ViewResult AdminPorApi(string tela, string rota, object? model = null)
    {
        ViewData["PreviaTela"] = tela;
        ViewData["PreviaApi"] = rota;
        return View(model);
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (Request.Path.StartsWithSegments("/novo/admin", out var rota))
        {
            ViewData["PreviaAdmin"] = true;
            ViewData["PreviaLegado"] = Url.Content("~/Admin" + rota) + Request.QueryString;
            Response.Headers.CacheControl = "no-store";
        }
        base.OnActionExecuting(context);
    }

    [HttpGet(""), HttpGet("Index"), HttpGet("/novo/admin", Order = 1)]
    public async Task<IActionResult> Index() => PreviaAdmin
        ? AdminPorApi("resumo", "admin/resumo", new AdminDashboardViewModel())
        : View(await administracao.ResumoAsync());

    [HttpPost("Avaliar/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Avaliar(Guid id, string decisao, string? observacao)
    {
        await administracao.AvaliarAsync(id, decisao, observacao);
        TempData["Sucesso"] = $"Solicitação {decisao.ToLowerInvariant()} e registrada no banco.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Moderacao"), HttpGet("/novo/admin/Moderacao", Order = 1)]
    public async Task<IActionResult> Moderacao()
    {
        var (vagas, servicos) = PreviaAdmin ? (new List<Vaga>(), new List<Servico>()) : await administracao.ModeracaoAsync();
        ViewBag.Vagas = vagas;
        ViewBag.Servicos = servicos;
        ViewBag.VagasExemplo = new List<Vaga>();
        ViewBag.ServicosExemplo = new List<Servico>();
        return PreviaAdmin ? AdminPorApi("moderacao", "admin/moderacao") : View();
    }

    [HttpPost("ModeracaoVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModeracaoVaga(Guid id)
    {
        await administracao.ModerarVagaAsync(id, null);
        TempData["Sucesso"] = "Estado da vaga registrado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ModeracaoServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModeracaoServico(Guid id)
    {
        await administracao.ModerarServicoAsync(id, null);
        TempData["Sucesso"] = "Estado do serviço registrado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirExemplos")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirExemplos()
    {
        var (vagas, servicos) = await administracao.ExcluirExemplosAsync();
        TempData["Sucesso"] = $"Exemplos excluídos definitivamente: {vagas} vaga(s) e {servicos} serviço(s). Anúncios reais foram preservados.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirVaga(Guid id)
    {
        await administracao.RetirarVagaAsync(id);
        TempData["Sucesso"] = "Vaga retirada de circulação. O histórico foi preservado.";
        return RedirectToAction(nameof(Moderacao));
    }

    [HttpPost("ExcluirServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirServico(Guid id)
    {
        await administracao.RetirarServicoAsync(id);
        TempData["Sucesso"] = "Serviço retirado de circulação. O histórico foi preservado.";
        return RedirectToAction(nameof(Moderacao));
    }
}
