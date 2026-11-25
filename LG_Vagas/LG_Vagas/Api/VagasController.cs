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
    public async Task<ActionResult<CatalogoVagasResposta>> Listar([FromQuery] VagaFiltros filtros, CancellationToken cancellationToken)
    {
        var catalogo = await consulta.ListarAsync(filtros, cancellationToken);
        return new CatalogoVagasResposta(catalogo.Itens.Select(VagaResumo.De).ToArray(), catalogo.Areas, JobOptions.Contratos.Concat(catalogo.Contratos).Distinct().ToArray(), catalogo.Experiencias);
    }
}

public sealed record VagasResposta(IReadOnlyList<VagaResumo> Itens);
public sealed record CatalogoVagasResposta(IReadOnlyList<VagaResumo> Itens, IReadOnlyList<string> Areas, IReadOnlyList<string> Contratos, IReadOnlyList<string> Experiencias);

public sealed record VagaResumo(Guid Id, string Titulo, string Empresa, string? Cidade,
    string Modalidade, string TipoContrato, string? FaixaSalarial, bool Demonstracao, DateTime CriadaEmUtc)
{
    internal static VagaResumo De(Vaga vaga) => new(vaga.Id, vaga.Titulo, vaga.Empresa, vaga.Cidade,
        vaga.Modalidade, vaga.TipoContrato, vaga.FaixaSalarial, vaga.Demonstracao, vaga.CriadaEmUtc);
}
