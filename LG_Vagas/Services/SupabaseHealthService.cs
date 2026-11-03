namespace LG_Vagas.Services;

public sealed class SupabaseHealthService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration)
{
    public async Task<SupabaseHealthResult> CheckAsync(
        CancellationToken cancellationToken = default)
    {
        var supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException(
                "A configuração Supabase:Url não foi encontrada.");

        var publishableKey = configuration["Supabase:PublishableKey"]
            ?? throw new InvalidOperationException(
                "A configuração Supabase:PublishableKey não foi encontrada.");

        using var client = httpClientFactory.CreateClient();
        client.BaseAddress = new Uri($"{supabaseUrl.TrimEnd('/')}/");

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "auth/v1/settings");
        request.Headers.Add("apikey", publishableKey);

        using var response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        return new SupabaseHealthResult(
            response.IsSuccessStatusCode,
            (int)response.StatusCode);
    }
}

public sealed record SupabaseHealthResult(
    bool Conectado,
    int StatusHttp);
