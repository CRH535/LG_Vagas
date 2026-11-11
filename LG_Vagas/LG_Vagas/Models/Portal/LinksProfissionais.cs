using System.ComponentModel.DataAnnotations;

namespace LG_Vagas.Models.Portal;

public static class LinksProfissionais
{
    public static bool HttpsValido(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host) &&
        string.IsNullOrEmpty(uri.UserInfo) && uri.IsDefaultPort && !uri.IsLoopback;

    public static bool LinkedInValido(string? value)
    {
        if (!HttpsValido(value)) return false;
        var uri = new Uri(value!);
        return (uri.Host.Equals("linkedin.com", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.Equals("www.linkedin.com", StringComparison.OrdinalIgnoreCase)) &&
            uri.AbsolutePath.StartsWith("/in/", StringComparison.OrdinalIgnoreCase) &&
            uri.AbsolutePath.Length > 4 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
    }
}

public sealed class LinkProfissionalAttribute(bool linkedIn = false) : ValidationAttribute
{
    public override bool IsValid(object? value) => value is null ||
        value is string text && (string.IsNullOrWhiteSpace(text) ||
            (linkedIn ? LinksProfissionais.LinkedInValido(text.Trim()) : LinksProfissionais.HttpsValido(text.Trim())));

    public override string FormatErrorMessage(string name) => linkedIn
        ? "Informe um perfil como https://www.linkedin.com/in/seu-perfil, sem parâmetros."
        : $"{name} deve ser um endereço HTTPS válido, sem credenciais.";
}
