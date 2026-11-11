namespace LG_Vagas.Services;

// Diagnóstico opcional herdado de teste-upload; não sincroniza dados do portal.
public sealed class SupabaseHealthService(IHttpClientFactory clients, IConfiguration configuration)
{
    public async Task<IntegracaoStatus> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue<bool>("Integracoes:SupabaseHabilitado"))
            return new(false, "Diagnóstico Supabase desabilitado.");
        var url = configuration["Supabase:Url"];
        var key = configuration["Supabase:PublishableKey"];
        if (!Models.Portal.LinksProfissionais.HttpsValido(url) ||
            string.IsNullOrWhiteSpace(key) || !key.StartsWith("sb_publishable_", StringComparison.Ordinal))
            return new(false, "Configure URL HTTPS e chave publicável do Supabase.");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{url!.TrimEnd('/')}/auth/v1/settings");
        request.Headers.Add("apikey", key);
        using var response = await clients.CreateClient("SupabaseHealth").SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        return new(response.IsSuccessStatusCode,
            response.IsSuccessStatusCode ? "Supabase respondeu ao diagnóstico." : "Supabase recusou o diagnóstico.",
            (int)response.StatusCode);
    }
}

public sealed record IntegracaoStatus(bool Conectado, string Mensagem, int? StatusHttp = null);
