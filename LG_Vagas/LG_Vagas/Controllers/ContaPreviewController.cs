using LG_Vagas.Models;
using LG_Vagas.Models.Account;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

[Route("novo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ContaPreviewController : Controller
{
    [AllowAnonymous, HttpGet("entrar")]
    public IActionResult Login(string? returnUrl) => User.Identity?.IsAuthenticated == true
        ? Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Conta))
        : Pagina("login", "Account", "Login", new LoginViewModel { ReturnUrl = returnUrl }, new { returnUrl });

    [AllowAnonymous, HttpGet("cadastro")]
    public IActionResult Cadastro() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction(nameof(Conta))
        : Pagina("cadastro", "Account", "Register", new RegisterViewModel());

    [AllowAnonymous, HttpGet("admin/acesso")]
    public IActionResult AdminAcesso() => User.IsInRole("Administrador")
        ? LocalRedirect(Url.Content("~/novo/admin"))
        : Pagina("admin", "AdminAcesso", "Index", new AdminAcessoViewModel(), arquivo: "Admin/Acesso");

    [HttpGet("conta")]
    public IActionResult Conta() => Protegida("conta", "Account", "MinhaConta", new ApplicationUser());

    [HttpGet("conta/senha")]
    public IActionResult Senha() => Protegida("senha", "Account", "TrocarSenha", new TrocarSenhaForm());

    [HttpGet("perfil")]
    public IActionResult Perfil() => Protegida("perfil", "Portal", "Perfil", new EditarPerfilForm());

    [HttpGet("favoritos")]
    public IActionResult Favoritos() => Protegida("favoritos", "Portal", "Salvas", new List<Vaga>());

    private IActionResult Protegida(string tela, string controller, string action, object model) =>
        User.Identity?.IsAuthenticated == true
            ? Pagina(tela, controller, action, model)
            : RedirectToAction(nameof(Login), new { returnUrl = Request.PathBase + Request.Path + Request.QueryString });

    private ViewResult Pagina(string tela, string controller, string action, object model, object? valores = null,
        string? arquivo = null)
    {
        ViewData["PreviaConta"] = tela;
        ViewData["PreviaLegado"] = Url.Action(action, controller, valores);
        return View($"~/Views/{arquivo ?? controller + "/" + action}.cshtml", model);
    }
}
