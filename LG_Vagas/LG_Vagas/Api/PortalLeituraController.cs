using LG_Vagas.Aplicacao;
using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Api;

[ApiController]
[AllowAnonymous]
[Route("api/v1")]
[UsaTransacaoPortal]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalLeituraController(ConsultaPortal consulta, SupabaseAccounts accounts, AreaPessoal area) : ControllerBase
{
    [HttpGet("portal/resumo")]
    public async Task<ResumoPortalResposta> Resumo(CancellationToken ct)
    {
        var resumo = await consulta.ResumoAsync(User, ct);
        return new(resumo.Nome, User.Identity?.IsAuthenticated == true, resumo.TotalVagas, resumo.TotalServicos,
            resumo.MinhasCandidaturas, resumo.Vagas.Select(VagaResumo.De).ToArray(),
            resumo.Servicos.Select(ServicoResumo.De).ToArray(), resumo.TotalProfissionais, resumo.Profissionais);
    }

    [HttpGet("vagas/{id:guid}")]
    public async Task<ActionResult<DetalheVagaResposta>> Vaga(Guid id, CancellationToken ct)
    {
        var usuarioId = accounts.GetUserId(User);
        var detalhe = await consulta.VagaAsync(id, usuarioId, ct);
        if (detalhe is null) return NotFound();
        var vaga = detalhe.Vaga;
        return new DetalheVagaResposta(VagaResumo.De(vaga), vaga.Descricao, vaga.Requisitos, vaga.Ativa,
            User.Identity?.IsAuthenticated == true, vaga.AutorId == usuarioId, detalhe.JaCandidatou, detalhe.Salva);
    }

    [HttpGet("servicos")]
    public async Task<ServicosResposta> Servicos(string? busca, string? categoria, CancellationToken ct)
    {
        var itens = await consulta.ListarServicosAsync(busca, categoria, ct);
        return new(itens.Select(ServicoResumo.De).ToArray());
    }

    [HttpGet("servicos/{id:guid}")]
    public async Task<ActionResult<DetalheServicoResposta>> Servico(Guid id, CancellationToken ct)
    {
        var servico = await consulta.ServicoAsync(id, ct);
        if (servico is null) return NotFound();
        return new DetalheServicoResposta(ServicoResumo.De(servico), servico.Descricao, servico.Ativo,
            User.Identity?.IsAuthenticated == true, servico.AutorId == accounts.GetUserId(User));
    }

    [HttpGet("portfolio/{id}")]
    public async Task<ActionResult<PortfolioResposta>> Portfolio(string id, CancellationToken ct)
    {
        var usuarioId = accounts.GetUserId(User);
        var perfil = await consulta.PortfolioAsync(id, usuarioId, ct);
        if (perfil is null) return NotFound();
        return new PortfolioResposta(perfil.NomeCompleto, perfil.TituloProfissional, perfil.Area, perfil.Cidade,
            perfil.Apresentacao, perfil.Publico, perfil.UsuarioId == usuarioId,
            LinksProfissionais.LinkedInValido(perfil.LinkedInUrl) ? perfil.LinkedInUrl : null,
            LinksProfissionais.HttpsValido(perfil.SiteProfissional) ? perfil.SiteProfissional : null,
            perfil.Experiencias, perfil.Formacao, perfil.Competencias, perfil.Certificacoes, perfil.Projetos);
    }

    [HttpGet("portfolio/{id:guid}/fotos/{tipo}")]
    public async Task<IActionResult> FotoPortfolio(Guid id, string tipo, CancellationToken ct)
    {
        if (tipo is not ("capa" or "sobre")) return NotFound();
        var perfil = await consulta.PortfolioAsync(id.ToString(), accounts.GetUserId(User), ct);
        if (perfil is null) return NotFound();
        var foto = await area.FotoAsync(id.ToString(), tipo, ct);
        if (foto is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(foto.Conteudo, foto.ContentType);
    }
}

public sealed record ResumoPortalResposta(string Nome, bool Autenticado, int TotalVagas, int TotalServicos,
    int MinhasCandidaturas, IReadOnlyList<VagaResumo> Vagas, IReadOnlyList<ServicoResumo> Servicos,
    int TotalProfissionais, IReadOnlyList<ProfissionalDestaque> Profissionais);
public sealed record DetalheVagaResposta(VagaResumo Vaga, string Descricao, string? Requisitos, bool Ativa,
    bool Autenticado, bool Titular, bool JaCandidatou, bool Salva);
public sealed record ServicosResposta(IReadOnlyList<ServicoResumo> Itens);
public sealed record ServicoResumo(Guid Id, string Titulo, string Categoria, string? Cidade, string? PrecoIndicativo,
    string Profissional, bool Demonstracao)
{
    public string Descricao { get; init; } = "";
    internal static ServicoResumo De(Servico item) => new(item.Id, item.Titulo, item.Categoria, item.Cidade,
        item.PrecoIndicativo, item.Profissional, item.Demonstracao) { Descricao = item.Descricao };
}
public sealed record DetalheServicoResposta(ServicoResumo Servico, string Descricao, bool Ativo, bool Autenticado, bool Titular);
public sealed record PortfolioResposta(string Nome, string? TituloProfissional, string? Area, string? Cidade,
    string? Apresentacao, bool Publico, bool Titular, string? LinkedInUrl, string? SiteProfissional,
    string? Experiencias, string? Formacao, string? Competencias, string? Certificacoes, string? Projetos);
