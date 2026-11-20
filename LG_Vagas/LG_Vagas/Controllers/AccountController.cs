using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Account;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Controllers;
public sealed class AccountController(ContaSessao sessao, SupabaseAccounts accounts) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true ? RedirectToAction(nameof(MinhaConta)) : View(new RegisterViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!ContaSessao.SenhaValida(model.Senha))
        { ModelState.AddModelError(nameof(model.Senha), ContaSessao.MensagemSenha); return View(model); }
        try
        {
            if (await sessao.CadastrarAsync(HttpContext, model, Url.Action(nameof(Login), "Account", null, Request.Scheme)!))
                return RedirectToAction(nameof(MinhaConta));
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
            await sessao.EntrarAsync(HttpContext, model);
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
        await sessao.SairAsync(HttpContext);
        return RedirectToAction("Index", "Home");
    }

    [Authorize, HttpGet]
    public IActionResult TrocarSenha() => View(new TrocarSenhaForm());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TrocarSenha(TrocarSenhaForm model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!ContaSessao.SenhaValida(model.NovaSenha))
        { ModelState.AddModelError(nameof(model.NovaSenha), ContaSessao.MensagemSenha); return View(model); }
        try
        {
            await sessao.TrocarSenhaAsync(HttpContext, model);
            TempData["Sucesso"] = "Sua senha foi alterada.";
            return RedirectToAction(nameof(MinhaConta));
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        { ModelState.AddModelError(string.Empty, "Não foi possível trocar a senha. Confira a senha atual e a política da nova senha."); return View(model); }
    }
}
