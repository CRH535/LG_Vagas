using LG_Vagas.Models.Account;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authentication;

namespace LG_Vagas.Aplicacao;

public sealed class ContaSessao(SupabaseAuth auth)
{
    public const string MensagemSenha = "Use 12 caracteres ou mais, com maiúscula, minúscula e número.";

    public static bool SenhaValida(string valor) =>
        valor.Length >= 12 && valor.Any(char.IsUpper) && valor.Any(char.IsLower) && valor.Any(char.IsDigit);

    public async Task<bool> CadastrarAsync(HttpContext context, RegisterViewModel dados, string retorno)
    {
        var sessao = await auth.RegisterAsync(dados.Email.Trim(), dados.Senha, dados.NomeCompleto.Trim(),
            retorno, context.RequestAborted);
        if (string.IsNullOrEmpty(sessao.AccessToken)) return false;
        await auth.SignInAsync(context, sessao, false);
        return true;
    }

    public async Task EntrarAsync(HttpContext context, LoginViewModel dados)
    {
        var sessao = await auth.LoginAsync(dados.Email.Trim(), dados.Senha, context.RequestAborted);
        await auth.SignInAsync(context, sessao, dados.LembrarMe);
    }

    public async Task<bool> EntrarComoAdministradorAsync(HttpContext context, AdminAcessoViewModel dados)
    {
        var sessao = await auth.LoginAsync(dados.Email.Trim(), dados.Senha, context.RequestAborted);
        return await auth.SignInAdministratorAsync(context, sessao);
    }

    public async Task SairAsync(HttpContext context)
    {
        var access = context.Items["SupabaseAccessToken"] as string;
        try { if (access is not null) await auth.LogoutAsync(access, context.RequestAborted); }
        finally { await context.SignOutAsync(); }
    }

    public async Task TrocarSenhaAsync(HttpContext context, TrocarSenhaForm dados)
    {
        var ct = context.RequestAborted;
        var sessao = await auth.LoginAsync(context.User.Identity!.Name!, dados.SenhaAtual, ct);
        await auth.ChangePasswordAsync(sessao.AccessToken!, dados.SenhaAtual, dados.NovaSenha, ct);
        await auth.SignInAsync(context, sessao, false);
    }
}
