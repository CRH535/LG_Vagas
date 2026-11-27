using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Controllers;

public sealed partial class PortalController
{
    [Authorize]
    [HttpGet("SolicitarPermissao"), HttpGet("/novo/gestao/SolicitarPermissao", Order = 1)]
    public async Task<IActionResult> SolicitarPermissao([FromServices] GestaoPortal gestao, string tipo = "Vaga")
    {
        if (tipo is not ("Vaga" or "Servico")) return BadRequest();
        var model = new SolicitarPermissaoForm { Tipo = tipo };
        if (PreviaGestao) return GestaoPorApi("permissao", "me/permissoes" + QueryString.Create("tipo", tipo), model);
        ViewBag.Tipo = tipo;
        ViewBag.Pedido = await gestao.PermissaoAsync(tipo);
        return View(model);
    }

    [Authorize]
    [HttpPost("SolicitarPermissao")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SolicitarPermissao(SolicitarPermissaoForm model, [FromServices] GestaoPortal gestao)
    {
        if (model.Tipo is not ("Vaga" or "Servico")) ModelState.AddModelError(nameof(model.Tipo), "Tipo inválido.");
        if (!ModelState.IsValid)
        {
            ViewBag.Tipo = model.Tipo;
            ViewBag.Pedido = await gestao.PermissaoAsync(model.Tipo);
            return View(model);
        }
        if (await gestao.SolicitarPermissaoAsync(model) is null) TempData["Info"] = "Sua solicitação já está registrada.";
        else TempData["Sucesso"] = "Pedido enviado à administração. Você poderá publicar após a aprovação.";
        return RedirectToAction(nameof(SolicitarPermissao), new { tipo = model.Tipo });
    }

    [Authorize]
    [HttpGet("EditarVaga/{id:guid}"), HttpGet("/novo/gestao/EditarVaga/{id:guid}", Order = 1)]
    public async Task<IActionResult> EditarVaga(Guid id, [FromServices] GestaoPortal gestao)
    {
        ViewBag.Id = id;
        return PreviaGestao ? GestaoPorApi("edicao", $"vagas/{id}/edicao", new PublicarVagaForm()) :
            View(await gestao.EdicaoVagaAsync(id));
    }

    [Authorize]
    [HttpPost("EditarVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarVaga(Guid id, PublicarVagaForm model, [FromServices] GestaoPortal gestao)
    {
        ValidarVaga(model, "Modalidade inválida.", "Contrato inválido.");
        if (!ModelState.IsValid)
        {
            await gestao.EdicaoVagaAsync(id);
            ViewBag.Id = id;
            return View(model);
        }
        await gestao.EditarVagaAsync(id, model);
        TempData["Sucesso"] = "Vaga atualizada no banco.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpPost("AlterarVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AlterarVaga(Guid id, [FromServices] GestaoPortal gestao)
    {
        TempData["Sucesso"] = await gestao.DefinirStatusVagaAsync(id, null)
            ? "Vaga reativada." : "Vaga pausada; os dados de candidatura foram preservados.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpGet("GerenciarVaga/{id:guid}"), HttpGet("/novo/gestao/GerenciarVaga/{id:guid}", Order = 1)]
    public async Task<IActionResult> GerenciarVaga(Guid id, [FromServices] GestaoPortal gestao) =>
        PreviaGestao ? GestaoPorApi("gerenciar", $"vagas/{id}/candidaturas",
            new GerenciarVagaViewModel { Vaga = new Vaga { Id = id } }) : View(await gestao.GerenciarVagaAsync(id));

    [Authorize]
    [HttpGet("CurriculoCandidatura/{id:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CurriculoCandidatura(Guid id, [FromServices] GestaoPortal gestao)
    {
        var bytes = await gestao.CurriculoCandidaturaAsync(id);
        if (bytes is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(bytes, "application/pdf", "curriculo-candidatura.pdf");
    }

    [Authorize]
    [HttpPost("StatusCandidatura/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StatusCandidatura(Guid id, string status, [FromServices] GestaoPortal gestao)
    {
        var vagaId = await gestao.AtualizarCandidaturaAsync(id, status);
        TempData["Sucesso"] = "Status salvo e disponível para o candidato.";
        return RedirectToAction(nameof(GerenciarVaga), new { id = vagaId });
    }

    [Authorize]
    [HttpPost("CancelarCandidatura/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelarCandidatura(Guid id, [FromServices] GestaoPortal gestao)
    {
        await gestao.CancelarCandidaturaAsync(id);
        TempData["Sucesso"] = "Candidatura cancelada. O registro permanece no seu histórico.";
        return RedirectToAction(nameof(Candidaturas));
    }

    [Authorize]
    [HttpGet("EditarServico/{id:guid}"), HttpGet("/novo/gestao/EditarServico/{id:guid}", Order = 1)]
    public async Task<IActionResult> EditarServico(Guid id, [FromServices] GestaoPortal gestao)
    {
        ViewBag.Id = id;
        return PreviaGestao ? GestaoPorApi("edicao", $"servicos/{id}/edicao", new PublicarServicoForm()) :
            View(await gestao.EdicaoServicoAsync(id));
    }

    [Authorize]
    [HttpPost("EditarServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarServico(Guid id, PublicarServicoForm model, [FromServices] GestaoPortal gestao)
    {
        if (!ModelState.IsValid)
        {
            await gestao.EdicaoServicoAsync(id);
            ViewBag.Id = id;
            return View(model);
        }
        await gestao.EditarServicoAsync(id, model);
        TempData["Sucesso"] = "Serviço atualizado.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpPost("AlterarServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AlterarServico(Guid id, [FromServices] GestaoPortal gestao)
    {
        TempData["Sucesso"] = await gestao.DefinirStatusServicoAsync(id, null)
            ? "Serviço reativado." : "Serviço pausado, mantendo solicitações existentes.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpGet("SolicitarServico/{id:guid}"), HttpGet("/novo/gestao/SolicitarServico/{id:guid}", Order = 1)]
    public async Task<IActionResult> SolicitarServico(Guid id, [FromServices] GestaoPortal gestao)
    {
        if (PreviaGestao)
        {
            ViewBag.Servico = new Servico { Id = id };
            return GestaoPorApi("solicitar", $"servicos/{id}/formulario-solicitacao", new SolicitarServicoForm());
        }
        try { ViewBag.Servico = await gestao.ServicoParaSolicitacaoAsync(id); }
        catch (FalhaPortal ex) when (ex.Status == 400) { return RedirectToAction(nameof(Servico), new { id }); }
        return View(new SolicitarServicoForm());
    }

    [Authorize]
    [HttpPost("SolicitarServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SolicitarServico(Guid id, SolicitarServicoForm model, [FromServices] GestaoPortal gestao)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Servico = await gestao.ServicoParaSolicitacaoAsync(id);
            return View(model);
        }
        try { await gestao.SolicitarServicoAsync(id, model); }
        catch (FalhaPortal ex) when (ex.Status == 409)
        {
            TempData["Info"] = ex.Message;
            return RedirectToAction(nameof(MinhasSolicitacoes));
        }
        catch (DbUpdateException)
        {
            logger.LogError("Falha ao registrar solicitação para o serviço {ServicoId}.", id);
            TempData["Erro"] = "Não foi possível registrar sua solicitação. Tente novamente.";
            return RedirectToAction(nameof(SolicitarServico), new { id });
        }
        TempData["Sucesso"] = "Solicitação enviada ao prestador pelo portal.";
        return RedirectToAction(nameof(MinhasSolicitacoes));
    }

    [Authorize]
    [HttpGet("MinhasSolicitacoes"), HttpGet("/novo/gestao/MinhasSolicitacoes", Order = 1)]
    public async Task<IActionResult> MinhasSolicitacoes([FromServices] GestaoPortal gestao) =>
        PreviaGestao ? GestaoPorApi("solicitacoes", "me/solicitacoes", new MinhasSolicitacoesViewModel()) :
            View(await gestao.SolicitacoesAsync());

    [Authorize]
    [HttpPost("StatusServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StatusServico(Guid id, string status, [FromServices] GestaoPortal gestao)
    {
        await gestao.AtualizarSolicitacaoAsync(id, status);
        TempData["Sucesso"] = "Solicitação atualizada.";
        return RedirectToAction(nameof(MinhasSolicitacoes));
    }

    [Authorize]
    [HttpPost("ExcluirVaga/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirVaga(Guid id, [FromServices] GestaoPortal gestao)
    {
        await gestao.RetirarVagaAsync(id);
        TempData["Sucesso"] = "Vaga retirada de circulação. O histórico de candidaturas foi preservado.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpPost("ExcluirServico/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirServico(Guid id, [FromServices] GestaoPortal gestao)
    {
        await gestao.RetirarServicoAsync(id);
        TempData["Sucesso"] = "Serviço retirado de circulação. O histórico foi preservado.";
        return RedirectToAction(nameof(MeusAnuncios));
    }
}
