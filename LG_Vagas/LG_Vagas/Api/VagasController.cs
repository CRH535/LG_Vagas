using LG_Vagas.Aplicacao;
using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Api;

[ApiController]
[Route("api/v1/vagas")]
[UsaTransacaoPortal]
public sealed class VagasController(ConsultaVagas consulta) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<VagasResposta>> Listar(string? busca, string? modalidade, CancellationToken cancellationToken)
    {
        var vagas = await consulta.ListarAsync(busca, modalidade, cancellationToken);
        return new VagasResposta(vagas.Select(VagaResumo.De).ToArray());
    }
}

public sealed record VagasResposta(IReadOnlyList<VagaResumo> Itens);

public sealed record VagaResumo(Guid Id, string Titulo, string Empresa, string? Cidade,
    string Modalidade, string TipoContrato, string? FaixaSalarial, bool Demonstracao)
{
    internal static VagaResumo De(Vaga vaga) => new(vaga.Id, vaga.Titulo, vaga.Empresa, vaga.Cidade,
        vaga.Modalidade, vaga.TipoContrato, vaga.FaixaSalarial, vaga.Demonstracao);
}
