using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

[AllowAnonymous]
[Route("novo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalPreviewController : Controller
{
    [HttpGet("portal")]
    public IActionResult Resumo() => Pagina("resumo", "Painel de oportunidades", "portal/resumo", "Index");

    [HttpGet("vagas/{id:guid}")]
    public IActionResult Vaga(Guid id) => Pagina("vaga", "Detalhes da vaga", $"vagas/{id}", "Vaga", id);

    [HttpGet("servicos")]
    public IActionResult Servicos(string? busca, string? categoria) =>
        Pagina("servicos", "Serviços profissionais", "servicos", "Servicos", valores: new { busca, categoria });

    [HttpGet("servicos/{id:guid}")]
    public IActionResult Servico(Guid id) => Pagina("servico", "Detalhes do serviço", $"servicos/{id}", "Servico", id);

    [HttpGet("portfolio/{id:guid}")]
    public IActionResult Portfolio(Guid id) => Pagina("portfolio", "Portfólio profissional", $"portfolio/{id}", "Portfolio", id);

    private ViewResult Pagina(string tela, string titulo, string api, string legado, Guid? id = null, object? valores = null) =>
        View("Pagina", new PortalPreview(tela, titulo, Url.Content("~/api/v1/" + api),
            Url.Action(legado, "Portal", valores ?? new { id })!));
}

public sealed record PortalPreview(string Tela, string Titulo, string Api, string Legado);
