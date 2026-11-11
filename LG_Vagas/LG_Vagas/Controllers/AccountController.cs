using LG_Vagas.Models;
using LG_Vagas.Models.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;

// Rotas: GET/POST /Account/Register, /Account/Login e POST /Account/Logout.
// Estas ações são o backend real dos formulários Razor, não simuladores.

public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IWebHostEnvironment environment) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction(nameof(MinhaConta));
        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = new ApplicationUser
        {
            NomeCompleto = model.NomeCompleto.Trim(),
            UserName = model.Email.Trim(),
            Email = model.Email.Trim()
        };

        // O Identity salva a SENHA COMO HASH; nunca armazena texto puro.
        var result = await userManager.CreateAsync(user, model.Senha);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                if (error.Code is "DuplicateEmail" or "DuplicateUserName")
                    ModelState.AddModelError(nameof(model.Email), "Já existe uma conta com este e-mail.");
                else if (error.Code.StartsWith("Password", StringComparison.Ordinal))
                    ModelState.AddModelError(nameof(model.Senha), "Use uma senha com 12 caracteres ou mais, incluindo letra maiúscula, minúscula e número.");
                else
                    ModelState.AddModelError(string.Empty, "Não foi possível criar a conta. Revise seus dados.");
            }
            return View(model);
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction(nameof(MinhaConta));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction(nameof(MinhaConta));
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // A conta de demonstração não pode autenticar fora de Desenvolvimento
        // e só deve ser usada em acesso local ao computador.
        if (string.Equals(model.Email.Trim(), LG_Vagas.Data.AdminBootstrap.LocalEmail, StringComparison.OrdinalIgnoreCase))
        {
            var ip = HttpContext.Connection.RemoteIpAddress;
            if (!environment.IsDevelopment() || ip is null || !System.Net.IPAddress.IsLoopback(ip))
            {
                ModelState.AddModelError(string.Empty, "E-mail ou senha incorretos, ou acesso temporariamente bloqueado.");
                return View(model);
            }
        }
        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null)
        {
            var result = await signInManager.PasswordSignInAsync(
                user, model.Senha, model.LembrarMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                    return LocalRedirect(model.ReturnUrl);

                if (await userManager.IsInRoleAsync(user, "Administrador"))
                    return RedirectToAction("Index", "Admin");

                return RedirectToAction(nameof(MinhaConta));
            }
        }

        // Mensagem genérica: não informa se o e-mail está cadastrado.
        ModelState.AddModelError(string.Empty, "E-mail ou senha incorretos, ou acesso temporariamente bloqueado.");
        return View(model);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> MinhaConta()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Challenge();

        return View(user);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }
    [Authorize]
    [HttpGet]
    public IActionResult TrocarSenha() => View(new TrocarSenhaForm());

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TrocarSenha(TrocarSenhaForm model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await userManager.ChangePasswordAsync(user, model.SenhaAtual, model.NovaSenha);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Não foi possível trocar a senha. Confira a senha atual e os requisitos da nova senha.");
            return View(model);
        }
        await signInManager.RefreshSignInAsync(user);
        TempData["Sucesso"] = "Sua senha foi alterada.";
        return RedirectToAction(nameof(MinhaConta));
    }

}
