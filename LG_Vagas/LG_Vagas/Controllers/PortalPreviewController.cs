using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

[AllowAnonymous]
[Route("novo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalPreviewController : Controller
{
    [HttpGet("portal")]
    public IActionResult Resumo() => View("Painel");

    [HttpGet("vagas/{id:guid}")]
    public IActionResult Vaga(Guid id) => Pagina("vaga", "Detalhes da vaga", $"vagas/{id}");

    [HttpGet("servicos")]
    public IActionResult Servicos() =>
        Pagina("servicos", "Serviços profissionais", "servicos");

    [HttpGet("servicos/{id:guid}")]
    public IActionResult Servico(Guid id) => Pagina("servico", "Detalhes do serviço", $"servicos/{id}");

    [HttpGet("portfolio/{id:guid}")]
    public IActionResult Portfolio(Guid id) => Pagina("portfolio", "Portfólio profissional", $"portfolio/{id}");

    private ViewResult Pagina(string tela, string titulo, string api) =>
        View("Pagina", new PortalPreview(tela, titulo, Url.Content("~/api/v1/" + api)));
}

public sealed record PortalPreview(string Tela, string Titulo, string Api);
