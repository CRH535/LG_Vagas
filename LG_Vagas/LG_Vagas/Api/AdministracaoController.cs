using System.ComponentModel.DataAnnotations;
using LG_Vagas.Aplicacao;
using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Api;

[ApiController, Authorize(Roles = "Administrador"), AutoValidateAntiforgeryToken]
[Route("api/v1/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdministracaoController(Administracao administracao) : ControllerBase
{
    [HttpGet("resumo"), UsaTransacaoPortal]
    public async Task<IActionResult> Resumo()
    {
        var resumo = await administracao.ResumoAsync();
        return Ok(new
        {
            resumo.Usuarios, resumo.Vagas, resumo.Servicos,
            solicitacoes = resumo.Solicitacoes.Select(item => new
            {
                item.Id, item.Tipo, item.Status, item.Justificativa, item.Observacao, item.CriadaEmUtc, item.AvaliadaEmUtc,
                nome = resumo.Nomes.GetValueOrDefault(item.UsuarioId, "Conta indisponível")
            })
        });
    }

    [HttpPatch("permissoes/{id:guid}"), UsaTransacaoPortal]
    public async Task<IActionResult> Avaliar(Guid id, DecisaoPublicacao dados)
    {
        await administracao.AvaliarAsync(id, dados.Decisao, dados.Observacao);
        return NoContent();
    }

    [HttpGet("moderacao"), UsaTransacaoPortal]
    public async Task<IActionResult> Moderacao()
    {
        var (vagas, servicos) = await administracao.ModeracaoAsync();
        return Ok(new
        {
            vagas = vagas.Select(item => new
            {
                vaga = VagaResumo.De(item), item.Status, item.BloqueadaPelaModeracao,
                estado = PortalStatus.VagaTela(item.Status), podeAlterar = item.Status is not ("closed" or "cancelled")
            }),
            servicos = servicos.Select(item => new
            {
                servico = ServicoResumo.De(item), item.Status, item.BloqueadoPelaModeracao,
                estado = PortalStatus.AnuncioTela(item.Status), podeAlterar = item.Status != "closed"
            })
        });
    }

    [HttpPatch("vagas/{id:guid}"), UsaTransacaoPortal]
    public async Task<IActionResult> ModerarVaga(Guid id, StatusPortal dados)
    {
        await administracao.ModerarVagaAsync(id, EstadoDeModeracao(dados.Status));
        return NoContent();
    }

    [HttpPatch("servicos/{id:guid}"), UsaTransacaoPortal]
    public async Task<IActionResult> ModerarServico(Guid id, StatusPortal dados)
    {
        await administracao.ModerarServicoAsync(id, EstadoDeModeracao(dados.Status));
        return NoContent();
    }

    [HttpDelete("vagas/{id:guid}"), UsaTransacaoPortal]
    public async Task<IActionResult> RetirarVaga(Guid id)
    {
        await administracao.RetirarVagaAsync(id);
        return NoContent();
    }

    [HttpDelete("servicos/{id:guid}"), UsaTransacaoPortal]
    public async Task<IActionResult> RetirarServico(Guid id)
    {
        await administracao.RetirarServicoAsync(id);
        return NoContent();
    }

    [HttpDelete("exemplos"), UsaTransacaoPortal]
    public async Task<IActionResult> ExcluirExemplos()
    {
        var (vagas, servicos) = await administracao.ExcluirExemplosAsync();
        return Ok(new { vagas, servicos });
    }

    [HttpGet("usuarios"), UsaTransacaoPortal]
    public Task<AdminUsuariosViewModel> Usuarios(string? busca, int pagina = 1) =>
        administracao.UsuariosAsync(busca, pagina);

    [HttpPatch("usuarios/{id:guid}/estado"), UsaTransacaoPortal]
    public async Task<IActionResult> AlterarEstado(Guid id, EstadoContaAdmin dados)
    {
        await administracao.AlterarEstadoAsync(id, dados.Ativa!.Value, dados.Confirmacao);
        return NoContent();
    }

    [HttpPost("usuarios/{id:guid}/exclusao")]
    public async Task<IActionResult> ExcluirConta(Guid id, ConfirmacaoExclusao dados)
    {
        var resultado = await administracao.ExcluirPermanentementeAsync(id, dados.Confirmacao);
        return resultado.Deleted ? Ok(new { deleted = true }) :
            Problem(Administracao.MensagemExclusao(resultado.Code), statusCode: resultado.Status);
    }

    private static bool EstadoDeModeracao(string status) => status switch
    {
        "published" => true, "paused" => false, _ => throw new FalhaPortal(400, "Use published ou paused.")
    };
}

public sealed record DecisaoPublicacao([Required] string Decisao, [StringLength(500)] string? Observacao);
public sealed record EstadoContaAdmin([Required] bool? Ativa, string? Confirmacao);
public sealed record ConfirmacaoExclusao(string? Confirmacao);
