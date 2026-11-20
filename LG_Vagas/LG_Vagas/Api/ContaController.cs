using LG_Vagas.Aplicacao;
using LG_Vagas.Models.Account;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LG_Vagas.Api;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/v1/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ContaController(ContaSessao sessao, SupabaseAccounts accounts) : ControllerBase
{
    [AllowAnonymous, HttpGet("csrf")]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery) =>
        Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous, HttpPost("cadastro")]
    public async Task<IActionResult> Cadastrar(RegisterViewModel dados)
    {
        if (!ContaSessao.SenhaValida(dados.Senha)) return Problem(ContaSessao.MensagemSenha, statusCode: 400);
        try
        {
            var retorno = Url.Action("Login", "Account", null, Request.Scheme)!;
            var entrou = await sessao.CadastrarAsync(HttpContext, dados, retorno);
            return StatusCode(entrou ? 201 : 202);
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        {
            return Problem(ex.UserMessage, statusCode: ex.FormStatusCode == 429 ? 429 : 400);
        }
    }

    [AllowAnonymous, HttpPost("sessao")]
    public async Task<IActionResult> Entrar(LoginViewModel dados)
    {
        try
        {
            await sessao.EntrarAsync(HttpContext, dados);
            return Ok(new { destino = Url.IsLocalUrl(dados.ReturnUrl) ? Url.Content(dados.ReturnUrl) : null });
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500) { return ErroLogin(ex); }
    }

    [AllowAnonymous, HttpPost("sessao-admin")]
    public async Task<IActionResult> EntrarComoAdministrador(AdminAcessoViewModel dados)
    {
        try
        {
            return await sessao.EntrarComoAdministradorAsync(HttpContext, dados)
                ? NoContent()
                : Problem("Não foi possível entrar. Confira suas credenciais ou tente novamente mais tarde.", statusCode: 403);
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500) { return ErroLogin(ex); }
    }

    [HttpGet("sessao")]
    public async Task<IActionResult> Atual()
    {
        var conta = await accounts.GetUserAsync(User);
        return conta is null ? Unauthorized() : Ok(new
        {
            nome = conta.NomeCompleto, conta.Email, administrador = User.IsInRole("Administrador")
        });
    }

    [HttpDelete("sessao")]
    public async Task<IActionResult> Sair()
    {
        try { await sessao.SairAsync(HttpContext); }
        catch (Exception ex) when (ex is SupabaseAuthException or HttpRequestException ||
            ex is TaskCanceledException && !HttpContext.RequestAborted.IsCancellationRequested)
        {
            return Problem("Você saiu neste navegador. O serviço de autenticação não confirmou a revogação da sessão.",
                statusCode: 503);
        }
        return NoContent();
    }

    [HttpPut("senha")]
    public async Task<IActionResult> TrocarSenha(TrocarSenhaForm dados)
    {
        if (!ContaSessao.SenhaValida(dados.NovaSenha)) return Problem(ContaSessao.MensagemSenha, statusCode: 400);
        try
        {
            await sessao.TrocarSenhaAsync(HttpContext, dados);
            return NoContent();
        }
        catch (SupabaseAuthException ex) when ((int)ex.Status < 500)
        {
            return Problem("Não foi possível trocar a senha. Confira a senha atual e a política da nova senha.",
                statusCode: ex.FormStatusCode == 429 ? 429 : 400);
        }
    }

    private ObjectResult ErroLogin(SupabaseAuthException ex) => Problem(ex.UserMessage, statusCode: ex.Code switch
    {
        "email_not_confirmed" => 403,
        _ => ex.FormStatusCode == 429 ? 429 : 401
    });
}
