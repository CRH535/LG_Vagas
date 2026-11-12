using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LG_Vagas.Services;

public sealed record AccountDeletionResult(bool Deleted, int Status, string Code);

public sealed class AccountLifecycleClient(HttpClient client)
{
    public async Task<AccountDeletionResult> DeleteAsync(Guid id, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "functions/v1/delete-account")
        { Content = JsonContent.Create(new { target = id, confirmation = "EXCLUIR" }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await client.SendAsync(request, ct);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (response.IsSuccessStatusCode && body.TryGetProperty("deleted", out var deleted) && deleted.ValueKind == JsonValueKind.True)
                return new(true, 200, "complete");
            var code = body.TryGetProperty("code", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "operation_failed";
            return new(false, (int)response.StatusCode >= 400 ? (int)response.StatusCode : 503, code);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is TaskCanceledException && !ct.IsCancellationRequested)
        { return new(false, 503, "operation_failed"); }
    }
}
