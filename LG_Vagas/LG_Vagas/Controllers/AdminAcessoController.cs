using LG_Vagas.Data;
using LG_Vagas.Models;
using LG_Vagas.Models.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace LG_Vagas.Controllers;

// Porta de entrada pública. As ações administrativas permanecem protegidas
// por [Authorize(Roles = "Administrador")] no AdminController.
[AllowAnonymous]
[Route("Admin/Acesso")]
public sealed class AdminAcessoController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    IWebHostEnvironment environment) : Controller
{
    private const string ViewPath = "~/Views/Admin/Acesso.cshtml";

    [HttpGet]
    public IActionResult Index()
    {
        if (User.IsInRole("Administrador"))
            return RedirectToAction("Index", "Admin");
        return View(ViewPath, new AdminAcessoViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(AdminAcessoViewModel form)
    {
        if (!ModelState.IsValid) return View(ViewPath, form);

        var email = form.Email.Trim();
        // Credenciais fixas de teste não podem ser usadas fora do localhost
        // ou quando o aplicativo não estiver no ambiente Development.
        if (string.Equals(email, AdminBootstrap.LocalEmail, StringComparison.OrdinalIgnoreCase))
        {
            var remoteIp = HttpContext.Connection.RemoteIpAddress;
            if (!environment.IsDevelopment() || remoteIp is null || !IPAddress.IsLoopback(remoteIp))
                return CredenciaisInvalidas(form);
        }

        var user = await users.FindByEmailAsync(email);
        // A checagem de papel vem antes do login; nenhuma conta comum pode
        // obter uma sessão administrativa através deste formulário.
        if (user is null || !await users.IsInRoleAsync(user, "Administrador"))
            return CredenciaisInvalidas(form);

        var result = await signInManager.PasswordSignInAsync(
            user, form.Senha, isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
            return CredenciaisInvalidas(form);

        return RedirectToAction("Index", "Admin");
    }

    private IActionResult CredenciaisInvalidas(AdminAcessoViewModel form)
    {
        ModelState.AddModelError(string.Empty,
            "Não foi possível entrar. Confira suas credenciais ou tente novamente mais tarde.");
        form.Senha = string.Empty;
        return View(ViewPath, form);
    }
}
