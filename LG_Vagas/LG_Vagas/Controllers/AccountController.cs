using LG_Vagas.Models.Account;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;
public sealed class AccountController(SupabaseAuth auth, SupabaseAccounts accounts) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true ? RedirectToAction(nameof(MinhaConta)) : View(new RegisterViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!SenhaValida(model.Senha))
        { ModelState.AddModelError(nameof(model.Senha), "Use 12 caracteres ou mais, com maiúscula, minúscula e número."); return View(model); }
        try
        {
            var session = await auth.RegisterAsync(model.Email.Trim(), model.Senha, model.NomeCompleto.Trim(),
                Url.Action(nameof(Login), "Account", null, Request.Scheme)!, HttpContext.RequestAborted);
            if (!string.IsNullOrEmpty(session.AccessToken))
            { await auth.SignInAsync(HttpContext, session, false); return RedirectToAction(nameof(MinhaConta)); }
            TempData["Info"] = "Confira seu e-mail para confirmar o cadastro. Depois, entre com seu e-mail e senha.";
            return RedirectToAction(nameof(Login));
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        { Response.StatusCode = ex.FormStatusCode; ModelState.AddModelError(string.Empty, ex.UserMessage); return View(model); }
        catch (SupabaseProfileException ex)
        { Response.StatusCode = ex.StatusCode; ModelState.AddModelError(string.Empty, ex.UserMessage); return View(model); }
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null) => User.Identity?.IsAuthenticated == true
        ? RedirectToAction(nameof(MinhaConta)) : View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var session = await auth.LoginAsync(model.Email.Trim(), model.Senha, HttpContext.RequestAborted);
            await auth.SignInAsync(HttpContext, session, model.LembrarMe);
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)) return LocalRedirect(model.ReturnUrl);
            return RedirectToAction(nameof(MinhaConta));
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        { Response.StatusCode = ex.FormStatusCode; ModelState.AddModelError(string.Empty, ex.UserMessage); return View(model); }
        catch (SupabaseProfileException ex)
        { Response.StatusCode = ex.StatusCode; ModelState.AddModelError(string.Empty, ex.UserMessage); return View(model); }
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> MinhaConta() => View(await accounts.GetUserAsync(User));

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var access = HttpContext.Items["SupabaseAccessToken"] as string;
        try { if (access is not null) await auth.LogoutAsync(access, HttpContext.RequestAborted); }
        finally { await HttpContext.SignOutAsync(); }
        return RedirectToAction("Index", "Home");
    }

    [Authorize, HttpGet]
    public IActionResult TrocarSenha() => View(new TrocarSenhaForm());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TrocarSenha(TrocarSenhaForm model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!SenhaValida(model.NovaSenha))
        { ModelState.AddModelError(nameof(model.NovaSenha), "Use 12 caracteres ou mais, com maiúscula, minúscula e número."); return View(model); }
        try
        {
            var session = await auth.LoginAsync(User.Identity!.Name!, model.SenhaAtual, HttpContext.RequestAborted);
            await auth.ChangePasswordAsync(session.AccessToken!, model.SenhaAtual, model.NovaSenha, HttpContext.RequestAborted);
            await auth.SignInAsync(HttpContext, session, false);
            TempData["Sucesso"] = "Sua senha foi alterada.";
            return RedirectToAction(nameof(MinhaConta));
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        { ModelState.AddModelError(string.Empty, "Não foi possível trocar a senha. Confira a senha atual e a política da nova senha."); return View(model); }
    }
    private static bool SenhaValida(string value) => value.Length >= 12 && value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit);
}
