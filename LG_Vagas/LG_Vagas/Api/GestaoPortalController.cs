using System.ComponentModel.DataAnnotations;
using LG_Vagas.Aplicacao;
using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Api;

[ApiController, Authorize, AutoValidateAntiforgeryToken, UsaTransacaoPortal]
[Route("api/v1")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class GestaoPortalController(GestaoPortal gestao) : ControllerBase
{
    [HttpGet("me/anuncios")]
    public async Task<IActionResult> Anuncios()
    {
        var anuncios = await gestao.MeusAnunciosAsync();
        var administrador = User.IsInRole("Administrador");
        return Ok(new
        {
            vagas = anuncios.Vagas.Select(item => new
            {
                vaga = VagaResumo.De(item), item.Status, item.BloqueadaPelaModeracao,
                estado = item.BloqueadaPelaModeracao ? "Pausada pela administração" : PortalStatus.VagaTela(item.Status),
                podeAlterar = item.Status is not ("closed" or "cancelled") && (administrador || !item.BloqueadaPelaModeracao)
            }),
            servicos = anuncios.Servicos.Select(item => new
            {
                servico = ServicoResumo.De(item), item.Status, item.BloqueadoPelaModeracao,
                estado = item.BloqueadoPelaModeracao ? "Pausado pela administração" : PortalStatus.AnuncioTela(item.Status),
                podeAlterar = item.Status != "closed" && (administrador || !item.BloqueadoPelaModeracao)
            })
        });
    }

    [HttpGet("me/permissoes")]
    public async Task<IActionResult> Permissao(string tipo = "Vaga")
    {
        if (tipo is not ("Vaga" or "Servico")) return Problem("Tipo inválido.", statusCode: 400);
        var pedido = await gestao.PermissaoAsync(tipo);
        return Ok(new
        {
            tipo, podePublicar = await gestao.PodePublicarAsync(tipo),
            pedido = pedido is null ? null : new { pedido.Id, pedido.Status, pedido.Justificativa, pedido.CriadaEmUtc, pedido.Observacao }
        });
    }

    [HttpPost("me/permissoes")]
    public async Task<IActionResult> SolicitarPermissao(SolicitarPermissaoForm dados)
    {
        var id = await gestao.SolicitarPermissaoAsync(dados);
        if (id is null) return Problem("Sua solicitação já está registrada.", statusCode: 409);
        return Created(Url.Content("~/api/v1/me/permissoes") + QueryString.Create("tipo", dados.Tipo), new { id });
    }

    [HttpPost("vagas")]
    public async Task<IActionResult> PublicarVaga(PublicarVagaForm dados)
    {
        var id = await gestao.PublicarVagaAsync(dados);
        return Created(Url.Content($"~/api/v1/vagas/{id}"), new { id });
    }

    [HttpPost("servicos")]
    public async Task<IActionResult> PublicarServico(PublicarServicoForm dados)
    {
        var id = await gestao.PublicarServicoAsync(dados);
        return Created(Url.Content($"~/api/v1/servicos/{id}"), new { id });
    }

    [HttpGet("vagas/{id:guid}/edicao")]
    public Task<PublicarVagaForm> EdicaoVaga(Guid id) => gestao.EdicaoVagaAsync(id);

    [HttpGet("servicos/{id:guid}/edicao")]
    public Task<PublicarServicoForm> EdicaoServico(Guid id) => gestao.EdicaoServicoAsync(id);

    [HttpPut("vagas/{id:guid}")]
    public async Task<IActionResult> EditarVaga(Guid id, PublicarVagaForm dados)
    {
        await gestao.EditarVagaAsync(id, dados);
        return NoContent();
    }

    [HttpPut("servicos/{id:guid}")]
    public async Task<IActionResult> EditarServico(Guid id, PublicarServicoForm dados)
    {
        await gestao.EditarServicoAsync(id, dados);
        return NoContent();
    }

    [HttpPatch("vagas/{id:guid}/status")]
    public async Task<IActionResult> StatusVaga(Guid id, StatusPortal dados)
    {
        await gestao.DefinirStatusVagaAsync(id, EstadoPublicacao(dados.Status));
        return NoContent();
    }

    [HttpPatch("servicos/{id:guid}/status")]
    public async Task<IActionResult> StatusServico(Guid id, StatusPortal dados)
    {
        await gestao.DefinirStatusServicoAsync(id, EstadoPublicacao(dados.Status));
        return NoContent();
    }

    [HttpDelete("vagas/{id:guid}")]
    public async Task<IActionResult> RetirarVaga(Guid id)
    {
        await gestao.RetirarVagaAsync(id);
        return NoContent();
    }

    [HttpDelete("servicos/{id:guid}")]
    public async Task<IActionResult> RetirarServico(Guid id)
    {
        await gestao.RetirarServicoAsync(id);
        return NoContent();
    }

    [HttpPost("vagas/{id:guid}/candidaturas")]
    [Consumes("application/json")]
    public async Task<IActionResult> Candidatar(Guid id, MensagemCandidatura dados)
    {
        var candidatura = await gestao.CandidatarAsync(id, dados.Mensagem);
        return Created(Url.Content("~/api/v1/me/candidaturas"), new { id = candidatura });
    }

    [HttpPost("vagas/{id:guid}/candidaturas")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LG_Vagas.Services.CurriculoValidator.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = LG_Vagas.Services.CurriculoValidator.MaxBytes + 65536)]
    public async Task<IActionResult> CandidatarComCurriculo(Guid id, [FromForm] string? mensagem, [FromForm] IFormFile? curriculo)
    {
        var candidatura = await gestao.CandidatarAsync(id, mensagem, curriculo);
        return Created(Url.Content("~/api/v1/me/candidaturas"), new { id = candidatura });
    }

    [HttpGet("vagas/{id:guid}/formulario-candidatura")]
    public async Task<IActionResult> FormularioCandidatura(Guid id) =>
        Ok(new { vaga = VagaResumo.De(await gestao.VagaParaCandidaturaAsync(id)), email = User.Identity?.Name });

    [HttpGet("me/candidaturas")]
    public async Task<IActionResult> Candidaturas() => Ok(new
    {
        itens = (await gestao.CandidaturasAsync()).Select(item => new
        {
            item.Id, item.CriadaEmUtc, item.AtualizadaEmUtc, item.Status, item.Mensagem, vaga = VagaResumo.De(item.Vaga),
            apresentacao = CandidaturaApresentacao.De(item.Status),
            podeVerVaga = item.Vaga.ExcluidaEmUtc == null,
            podeCancelar = item.Status != "Cancelada" && PortalStatus.PodeAlterarCandidatura(item.Status, "Cancelada")
        })
    });

    [HttpGet("vagas/{id:guid}/candidaturas")]
    public async Task<IActionResult> GerenciarVaga(Guid id)
    {
        var dados = await gestao.GerenciarVagaAsync(id);
        return Ok(new
        {
            vaga = VagaResumo.De(dados.Vaga),
            itens = dados.Candidaturas.Select(item => new
            {
                item.Id, item.CriadaEmUtc, item.Status, item.Mensagem,
                opcoes = PortalStatus.OpcoesCandidatura(item.Status),
                candidato = dados.Candidatos.GetValueOrDefault(item.CandidatoId, "Conta indisponível"),
                temCurriculo = dados.CandidaturasComCurriculo.Contains(item.Id)
            })
        });
    }

    [HttpGet("candidaturas/{id:guid}/curriculo")]
    public async Task<IActionResult> CurriculoCandidatura(Guid id)
    {
        var bytes = await gestao.CurriculoCandidaturaAsync(id);
        if (bytes is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(bytes, "application/pdf", "curriculo-candidatura.pdf");
    }

    [HttpPatch("candidaturas/{id:guid}/status")]
    public async Task<IActionResult> StatusCandidatura(Guid id, StatusPortal dados)
    {
        await gestao.AtualizarCandidaturaAsync(id, dados.Status);
        return NoContent();
    }

    [HttpPost("candidaturas/{id:guid}/cancelamento")]
    public async Task<IActionResult> CancelarCandidatura(Guid id)
    {
        await gestao.CancelarCandidaturaAsync(id);
        return NoContent();
    }

    [HttpPost("servicos/{id:guid}/solicitacoes")]
    public async Task<IActionResult> SolicitarServico(Guid id, SolicitarServicoForm dados)
    {
        var pedido = await gestao.SolicitarServicoAsync(id, dados);
        return Created(Url.Content("~/api/v1/me/solicitacoes"), new { id = pedido });
    }

    [HttpGet("servicos/{id:guid}/formulario-solicitacao")]
    public async Task<ServicoResumo> FormularioSolicitacao(Guid id) =>
        ServicoResumo.De(await gestao.ServicoParaSolicitacaoAsync(id));

    [HttpGet("me/solicitacoes")]
    public async Task<IActionResult> Solicitacoes()
    {
        var dados = await gestao.SolicitacoesAsync();
        return Ok(new
        {
            enviadas = dados.Enviadas.Select(item => Pedido(item, null, [])),
            recebidas = dados.Recebidas.Select(item => Pedido(item,
                dados.Clientes.GetValueOrDefault(item.SolicitanteId, "Cliente indisponível"),
                PortalStatus.OpcoesSolicitacao(item.Status)))
        });
    }

    [HttpPatch("solicitacoes/{id:guid}/status")]
    public async Task<IActionResult> StatusSolicitacao(Guid id, StatusPortal dados)
    {
        await gestao.AtualizarSolicitacaoAsync(id, dados.Status);
        return NoContent();
    }

    private static object Pedido(SolicitacaoServico item, string? cliente, IEnumerable<string> opcoes) =>
        new { item.Id, item.Status, item.CriadaEmUtc, item.Mensagem, servico = ServicoResumo.De(item.Servico), cliente, opcoes };

    private static bool EstadoPublicacao(string status) => status switch
    {
        "published" => true, "paused" => false, _ => throw new FalhaPortal(400, "Use published ou paused.")
    };
}

public sealed record StatusPortal([Required] string Status);
public sealed record MensagemCandidatura([StringLength(1000)] string? Mensagem);
