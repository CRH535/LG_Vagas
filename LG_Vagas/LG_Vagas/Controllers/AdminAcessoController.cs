using LG_Vagas.Models.Account;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LG_Vagas.Controllers;
[AllowAnonymous, Route("Admin/Acesso")]
public sealed class AdminAcessoController(SupabaseAuth auth) : Controller
{
    private const string ViewPath = "~/Views/Admin/Acesso.cshtml";
    [HttpGet]
    public IActionResult Index() => User.IsInRole("Administrador") ? RedirectToAction("Index", "Admin") : View(ViewPath, new AdminAcessoViewModel());
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(AdminAcessoViewModel form)
    {
        if (!ModelState.IsValid) return View(ViewPath, form);
        try
        {
            var session = await auth.LoginAsync(form.Email.Trim(), form.Senha, HttpContext.RequestAborted);
            if (await auth.SignInAdministratorAsync(HttpContext, session)) return RedirectToAction("Index", "Admin");
        }
        catch (SupabaseProfileException ex)
        {
            Response.StatusCode = ex.StatusCode;
            ModelState.AddModelError(string.Empty, ex.UserMessage);
            form.Senha = "";
            return View(ViewPath, form);
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        {
            Response.StatusCode = ex.FormStatusCode;
            ModelState.AddModelError(string.Empty, ex.UserMessage);
            form.Senha = "";
            return View(ViewPath, form);
        }
        ModelState.AddModelError(string.Empty, "Não foi possível entrar. Confira suas credenciais ou tente novamente mais tarde.");
        form.Senha = "";
        return View(ViewPath, form);
    }
}
