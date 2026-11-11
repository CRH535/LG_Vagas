using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LG_Vagas.Controllers;

public sealed partial class PortalController
{
    private async Task<bool> PodePublicarAsync(string tipo)
    {
        if (User.IsInRole("Administrador")) return true;
        var uid = CurrentUserId;
        return uid is not null && await db.Permissoes.AnyAsync(x => x.UsuarioId == uid && x.Tipo == tipo && x.Status == "Aprovada");
    }

    [Authorize]
    [HttpGet("SolicitarPermissao")]
    public async Task<IActionResult> SolicitarPermissao(string tipo = "Vaga")
    {
        if (tipo is not ("Vaga" or "Servico")) return BadRequest();
        ViewBag.Tipo = tipo;
        ViewBag.Pedido = await db.Permissoes.AsNoTracking().FirstOrDefaultAsync(x=>x.UsuarioId==CurrentUserId && x.Tipo==tipo);
        return View(new SolicitarPermissaoForm { Tipo = tipo });
    }

    [Authorize]
    [HttpPost("SolicitarPermissao")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SolicitarPermissao(SolicitarPermissaoForm model)
    {
        if (model.Tipo is not ("Vaga" or "Servico")) ModelState.AddModelError(nameof(model.Tipo), "Tipo inválido.");
        if (!ModelState.IsValid)
        {
            ViewBag.Tipo = model.Tipo;
            ViewBag.Pedido = await db.Permissoes.AsNoTracking().FirstOrDefaultAsync(x=>x.UsuarioId==CurrentUserId && x.Tipo==model.Tipo);
            return View(model);
        }
        var uid = CurrentUserId!;
        var pedido = await db.Permissoes.FirstOrDefaultAsync(x=>x.UsuarioId==uid && x.Tipo==model.Tipo);
        if (pedido is not null && (pedido.Status is "Pendente" or "Aprovada"))
        {
            TempData["Info"] = "Sua solicitação já está registrada.";
            return RedirectToAction(nameof(SolicitarPermissao),new { tipo=model.Tipo });
        }
        if (pedido is null)
        {
            pedido = new PermissaoPublicacao { UsuarioId=uid, Tipo=model.Tipo };
            db.Permissoes.Add(pedido);
        }
        pedido.Justificativa = Clean(model.Justificativa);
        pedido.Status = "Pendente";
        pedido.CriadaEmUtc = DateTime.UtcNow;
        pedido.AvaliadaEmUtc = null;
        pedido.AvaliadorId = null;
        pedido.Observacao = null;
        await db.SaveChangesAsync();
        TempData["Sucesso"] = "Pedido enviado à administração. Você poderá publicar após a aprovação.";
        return RedirectToAction(nameof(SolicitarPermissao),new { tipo=model.Tipo });
    }

    [Authorize]
    [HttpGet("EditarVaga/{id:int}")]
    public async Task<IActionResult> EditarVaga(int id)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (vaga is null) return NotFound();
        if (vaga.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        ViewBag.Id = vaga.Id;
        return View(new PublicarVagaForm { Titulo=vaga.Titulo, Empresa=vaga.Empresa, Cidade=vaga.Cidade, Modalidade=vaga.Modalidade,
            TipoContrato=vaga.TipoContrato, FaixaSalarial=vaga.FaixaSalarial, Descricao=vaga.Descricao, Requisitos=vaga.Requisitos });
    }

    [Authorize]
    [HttpPost("EditarVaga/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarVaga(int id, PublicarVagaForm model)
    {
        var vaga = await db.Vagas.FirstOrDefaultAsync(x=>x.Id==id);
        if (vaga is null) return NotFound();
        if (vaga.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        if (!new[]{"Presencial","Híbrido","Remoto"}.Contains(model.Modalidade)) ModelState.AddModelError(nameof(model.Modalidade),"Modalidade inválida.");
        if (!new[]{"CLT","PJ","Estágio","Temporário","Outro"}.Contains(model.TipoContrato)) ModelState.AddModelError(nameof(model.TipoContrato),"Contrato inválido.");
        if (!ModelState.IsValid) { ViewBag.Id=id; return View(model); }
        vaga.Titulo=Clean(model.Titulo); vaga.Empresa=Clean(model.Empresa); vaga.Cidade=Clean(model.Cidade);
        vaga.Modalidade=model.Modalidade; vaga.TipoContrato=model.TipoContrato; vaga.FaixaSalarial=Clean(model.FaixaSalarial);
        vaga.Descricao=Clean(model.Descricao); vaga.Requisitos=Clean(model.Requisitos);
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Vaga atualizada no banco.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpPost("AlterarVaga/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AlterarVaga(int id)
    {
        var vaga=await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (vaga is null) return NotFound();
        if (vaga.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        var query = db.Vagas.Where(x => x.Id == id && x.Ativa == vaga.Ativa);
        if (!User.IsInRole("Administrador"))
            query = query.Where(x => !x.BloqueadaPelaModeracao && (x.Ativa ||
                db.Permissoes.Any(p => p.UsuarioId == CurrentUserId && p.Tipo == "Vaga" && p.Status == "Aprovada")));
        // A condição de moderação/permissão faz parte do UPDATE, inclusive sob concorrência.
        if (await query.ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Ativa, !vaga.Ativa)
            .SetProperty(x => x.BloqueadaPelaModeracao, false)) == 0) return Forbid();
        vaga.Ativa=!vaga.Ativa;
        TempData["Sucesso"]=vaga.Ativa ? "Vaga reaberta." : "Vaga encerrada; os dados de candidatura foram preservados.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpGet("GerenciarVaga/{id:int}")]
    public async Task<IActionResult> GerenciarVaga(int id)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (vaga is null) return NotFound();
        if (vaga.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        var candidaturas=await db.Candidaturas.AsNoTracking().Where(x=>x.VagaId==id).OrderByDescending(x=>x.CriadaEmUtc).ToListAsync();
        var nomes = new Dictionary<string,string>();
        foreach (var userId in candidaturas.Select(x=>x.CandidatoId).Distinct())
        {
            var user = await users.FindByIdAsync(userId);
            nomes[userId] = user is null ? "Conta indisponível" : $"{user.NomeCompleto} · {user.Email}";
        }
        return View(new GerenciarVagaViewModel { Vaga=vaga, Candidaturas=candidaturas, Candidatos=nomes });
    }

    [Authorize]
    [HttpPost("StatusCandidatura/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StatusCandidatura(int id, string status)
    {
        if (status is not ("Recebida" or "Em análise" or "Aprovada" or "Recusada")) return BadRequest();
        var candidatura = await db.Candidaturas.Include(x=>x.Vaga).FirstOrDefaultAsync(x=>x.Id==id);
        if (candidatura is null) return NotFound();
        if (candidatura.Vaga.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        candidatura.Status=status;
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Status salvo e disponível para o candidato.";
        return RedirectToAction(nameof(GerenciarVaga),new { id=candidatura.VagaId });
    }

    [Authorize]
    [HttpGet("EditarServico/{id:int}")]
    public async Task<IActionResult> EditarServico(int id)
    {
        var servico=await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (servico is null) return NotFound();
        if (servico.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        ViewBag.Id=servico.Id;
        return View(new PublicarServicoForm { Titulo=servico.Titulo, Categoria=servico.Categoria,
            Cidade=servico.Cidade, Descricao=servico.Descricao, PrecoIndicativo=servico.PrecoIndicativo });
    }

    [Authorize]
    [HttpPost("EditarServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditarServico(int id, PublicarServicoForm model)
    {
        var servico=await db.Servicos.FirstOrDefaultAsync(x=>x.Id==id);
        if (servico is null) return NotFound();
        if (servico.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        if (!ModelState.IsValid) { ViewBag.Id=id; return View(model); }
        servico.Titulo=Clean(model.Titulo); servico.Categoria=Clean(model.Categoria);
        servico.Cidade=Clean(model.Cidade); servico.Descricao=Clean(model.Descricao);
        servico.PrecoIndicativo=Clean(model.PrecoIndicativo);
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Serviço atualizado.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpPost("AlterarServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AlterarServico(int id)
    {
        var servico=await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (servico is null) return NotFound();
        if (servico.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        var query = db.Servicos.Where(x => x.Id == id && x.Ativo == servico.Ativo);
        if (!User.IsInRole("Administrador"))
            query = query.Where(x => !x.BloqueadoPelaModeracao && (x.Ativo ||
                db.Permissoes.Any(p => p.UsuarioId == CurrentUserId && p.Tipo == "Servico" && p.Status == "Aprovada")));
        if (await query.ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Ativo, !servico.Ativo)
            .SetProperty(x => x.BloqueadoPelaModeracao, false)) == 0) return Forbid();
        servico.Ativo=!servico.Ativo;
        TempData["Sucesso"]=servico.Ativo ? "Serviço reativado." : "Serviço pausado, mantendo solicitações existentes.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpGet("SolicitarServico/{id:int}")]
    public async Task<IActionResult> SolicitarServico(int id)
    {
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (servico is null) return NotFound();
        if (!servico.Ativo || servico.Demonstracao || servico.AutorId==CurrentUserId) return RedirectToAction(nameof(Servico), new { id });
        ViewBag.Servico=servico;
        return View(new SolicitarServicoForm());
    }

    [Authorize]
    [HttpPost("SolicitarServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SolicitarServico(int id, SolicitarServicoForm model)
    {
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if (servico is null) return NotFound();
        if (!servico.Ativo || servico.Demonstracao || servico.AutorId==CurrentUserId) return BadRequest("Serviço indisponível.");
        if (!ModelState.IsValid) { ViewBag.Servico=servico; return View(model); }
        if (await db.SolicitacoesServicos.AnyAsync(x=>x.ServicoId==id && x.SolicitanteId==CurrentUserId))
        {
            TempData["Info"]="Você já solicitou este serviço.";
            return RedirectToAction(nameof(MinhasSolicitacoes));
        }
        db.SolicitacoesServicos.Add(new SolicitacaoServico { ServicoId=id, SolicitanteId=CurrentUserId!, Mensagem=Clean(model.Mensagem) });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when ((ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }))
        {
            TempData["Info"]="Solicitação já registrada.";
            return RedirectToAction(nameof(MinhasSolicitacoes));
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Falha ao registrar solicitação para o serviço {ServicoId}", id);
            TempData["Erro"]="Não foi possível registrar sua solicitação. Tente novamente.";
            return RedirectToAction(nameof(SolicitarServico),new { id });
        }
        TempData["Sucesso"]="Solicitação enviada ao prestador pelo portal.";
        return RedirectToAction(nameof(MinhasSolicitacoes));
    }

    [Authorize]
    [HttpGet("MinhasSolicitacoes")]
    public async Task<IActionResult> MinhasSolicitacoes()
    {
        var uid=CurrentUserId!;
        var enviadas=await db.SolicitacoesServicos.AsNoTracking().Include(x=>x.Servico).Where(x=>x.SolicitanteId==uid).OrderByDescending(x=>x.Id).ToListAsync();
        var recebidas=await db.SolicitacoesServicos.AsNoTracking().Include(x=>x.Servico).Where(x=>x.Servico.AutorId==uid).OrderByDescending(x=>x.Id).ToListAsync();
        var clientes=new Dictionary<string,string>();
        foreach(var id in recebidas.Select(x=>x.SolicitanteId).Distinct())
        {
            var user=await users.FindByIdAsync(id);
            clientes[id]=user is null ? "Conta indisponível" : $"{user.NomeCompleto} · {user.Email}";
        }
        return View(new MinhasSolicitacoesViewModel { Enviadas=enviadas, Recebidas=recebidas, Clientes=clientes });
    }

    [Authorize]
    [HttpPost("StatusServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StatusServico(int id, string status)
    {
        if (status is not ("Recebida" or "Em atendimento" or "Concluída" or "Recusada")) return BadRequest();
        var pedido=await db.SolicitacoesServicos.Include(x=>x.Servico).FirstOrDefaultAsync(x=>x.Id==id);
        if (pedido is null) return NotFound();
        if (pedido.Servico.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        pedido.Status=status;
        await db.SaveChangesAsync();
        TempData["Sucesso"]="Solicitação atualizada.";
        return RedirectToAction(nameof(MinhasSolicitacoes));
    }
}

// Exclusão definitiva só pelo autor ou administrador, sempre via POST com antifalsificação.
public sealed partial class PortalController
{
    [Authorize]
    [HttpPost("ExcluirVaga/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirVaga(int id)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (vaga is null) return NotFound();
        if (vaga.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        await LG_Vagas.Data.PortalDeletionService.ExcluirVagaAsync(db, id);
        TempData["Sucesso"] = "Vaga e candidaturas relacionadas excluídas definitivamente.";
        return RedirectToAction(nameof(MeusAnuncios));
    }

    [Authorize]
    [HttpPost("ExcluirServico/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExcluirServico(int id)
    {
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (servico is null) return NotFound();
        if (servico.AutorId != CurrentUserId && !User.IsInRole("Administrador")) return Forbid();
        await LG_Vagas.Data.PortalDeletionService.ExcluirServicoAsync(db, id);
        TempData["Sucesso"] = "Serviço e solicitações relacionadas excluídos definitivamente.";
        return RedirectToAction(nameof(MeusAnuncios));
    }
}
