using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace LG_Vagas.Services;

public sealed record SupabaseSession(
    [property: JsonPropertyName("access_token")] string? AccessToken,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);

public sealed class SupabaseAuthException(HttpStatusCode status, string? code = null) : Exception("Falha na autenticação do Supabase.")
{
    public HttpStatusCode Status { get; } = status;
    public string? Code { get; } = code;
    public int FormStatusCode => Status == HttpStatusCode.TooManyRequests ? 429 : 200;
    public string UserMessage => Code switch
    {
        "invalid_credentials" => "E-mail ou senha incorretos.",
        "email_not_confirmed" => "Confirme seu e-mail antes de entrar.",
        "over_email_send_rate_limit" => "O limite de envio de e-mails foi atingido. Aguarde antes de tentar novamente.",
        _ when Status == HttpStatusCode.TooManyRequests => "Muitas tentativas. Aguarde antes de tentar novamente.",
        _ => "Não foi possível concluir a autenticação. Tente novamente."
    };
}

public enum SupabaseProfileFailure { Missing, Inaccessible, Inactive }

public sealed class SupabaseProfileException(SupabaseProfileFailure failure, Exception? innerException = null)
    : Exception("Falha ao carregar o perfil autenticado.", innerException)
{
    public SupabaseProfileFailure Failure { get; } = failure;
    public int StatusCode => Failure == SupabaseProfileFailure.Inactive ? 403 : 503;
    public string UserMessage => Failure == SupabaseProfileFailure.Inactive
        ? "Sua conta está indisponível. Entre em contato com a administração."
        : "Suas credenciais foram validadas, mas não foi possível carregar seu perfil. Tente novamente ou contate a administração.";
}

// Only the publishable key is used. Tokens remain in the encrypted HttpOnly cookie.
public sealed class SupabaseAuth(HttpClient client)
{
    public async Task<SupabaseSession> RegisterAsync(string email, string password, string name, string redirect, CancellationToken ct)
        => await SendAsync<SupabaseSession>(HttpMethod.Post, "auth/v1/signup?redirect_to=" + Uri.EscapeDataString(redirect),
            new { email, password, data = new { full_name = name } }, null, ct);

    public Task<SupabaseSession> LoginAsync(string email, string password, CancellationToken ct)
        => SendAsync<SupabaseSession>(HttpMethod.Post, "auth/v1/token?grant_type=password", new { email, password }, null, ct);

    public Task<SupabaseSession> RefreshAsync(string refreshToken, CancellationToken ct)
        => SendAsync<SupabaseSession>(HttpMethod.Post, "auth/v1/token?grant_type=refresh_token", new { refresh_token = refreshToken }, null, ct);

    public async Task<JsonElement> UserAsync(string accessToken, CancellationToken ct)
        => await SendAsync<JsonElement>(HttpMethod.Get, "auth/v1/user", null, accessToken, ct);

    public async Task<JsonElement?> ProfileAsync(string id, string accessToken, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var uid)) return null;
        var rows = await SendAsync<JsonElement[]>(HttpMethod.Get,
            $"rest/v1/profiles?id=eq.{uid}&select=id,full_name,role,account_status", null, accessToken, ct);
        return rows.FirstOrDefault() is { ValueKind: JsonValueKind.Object } profile ? profile : null;
    }

    public async Task LogoutAsync(string accessToken, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, "auth/v1/logout?scope=local", null, accessToken);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode && response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
            throw new SupabaseAuthException(response.StatusCode);
    }

    public async Task ChangePasswordAsync(string token, string currentPassword, string password, CancellationToken ct)
        => _ = await SendAsync<JsonElement>(HttpMethod.Put, "auth/v1/user", new { password, current_password = currentPassword }, token, ct);

    public async Task SignInAsync(HttpContext context, SupabaseSession session, bool persistent)
        => await CreateCookieAsync(context, session, await AuthenticatedPrincipalAsync(session, context.RequestAborted), persistent);

    public async Task<bool> SignInAdministratorAsync(HttpContext context, SupabaseSession session)
    {
        var principal = await AuthenticatedPrincipalAsync(session, context.RequestAborted);
        if (!principal.IsInRole("Administrador"))
        {
            await LogoutAsync(session.AccessToken!, context.RequestAborted);
            return false;
        }
        await CreateCookieAsync(context, session, principal, false);
        return true;
    }

    private async Task<ClaimsPrincipal> AuthenticatedPrincipalAsync(SupabaseSession session, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(session.AccessToken) || string.IsNullOrWhiteSpace(session.RefreshToken))
            throw new SupabaseAuthException(HttpStatusCode.Unauthorized);
        var user = await UserAsync(session.AccessToken, ct);
        return await PrincipalAsync(user, session.AccessToken, ct);
    }

    private static async Task CreateCookieAsync(HttpContext context, SupabaseSession session, ClaimsPrincipal principal, bool persistent)
    {
        var properties = new AuthenticationProperties { IsPersistent = persistent, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) };
        StoreTokens(properties, session);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, properties);
    }

    public async Task<ClaimsPrincipal> PrincipalAsync(JsonElement user, string token, CancellationToken ct)
    {
        var id = user.GetProperty("id").GetString()!;
        JsonElement? profile;
        try { profile = await ProfileAsync(id, token, ct); }
        catch (Exception ex) when (ex is SupabaseAuthException or HttpRequestException or JsonException ||
            ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SupabaseProfileException(SupabaseProfileFailure.Inaccessible, ex);
        }
        if (profile is null) throw new SupabaseProfileException(SupabaseProfileFailure.Missing);
        if (!profile.Value.TryGetProperty("id", out var profileId) || profileId.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(profileId.GetString(), out var uid) || !Guid.TryParse(id, out var authenticatedId) || uid != authenticatedId ||
            !profile.Value.TryGetProperty("role", out var role) || role.ValueKind != JsonValueKind.String ||
            !profile.Value.TryGetProperty("full_name", out var name) || name.ValueKind != JsonValueKind.String ||
            !profile.Value.TryGetProperty("account_status", out var state) || state.ValueKind != JsonValueKind.String)
            throw new SupabaseProfileException(SupabaseProfileFailure.Inaccessible);
        if (state.GetString() != "active") throw new SupabaseProfileException(SupabaseProfileFailure.Inactive);
        var claims = new List<Claim> {
            new(ClaimTypes.NameIdentifier, id),
            new(ClaimTypes.Name, user.GetProperty("email").GetString() ?? ""),
            new("full_name", name.GetString() ?? "")
        };
        // Authorization comes from the protected database column, never user_metadata.
        if (role.GetString() == "administrador") claims.Add(new(ClaimTypes.Role, "Administrador"));
        return new(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    internal static void StoreTokens(AuthenticationProperties properties, SupabaseSession session)
        => properties.StoreTokens([
            new() { Name = "access_token", Value = session.AccessToken! },
            new() { Name = "refresh_token", Value = session.RefreshToken! },
            new() { Name = "expires_at", Value = DateTimeOffset.UtcNow.AddSeconds(session.ExpiresIn).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture) }
        ]);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, string? token, CancellationToken ct)
    {
        using var request = Request(method, path, body, token);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            string? code = null;
            try
            {
                var error = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                if (error.TryGetProperty("error_code", out var value) && value.ValueKind == JsonValueKind.String)
                    code = value.GetString();
            }
            catch (JsonException) { /* HTTP status remains available when an upstream error is not JSON. */ }
            throw new SupabaseAuthException(response.StatusCode, code);
        }
        return await response.Content.ReadFromJsonAsync<T>(ct) ?? throw new SupabaseAuthException(HttpStatusCode.BadGateway);
    }

    private static HttpRequestMessage Request(HttpMethod method, string path, object? body, string? token)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}

public sealed class SupabaseCookieEvents(SupabaseAuth auth, ILogger<SupabaseCookieEvents> logger) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        try
        {
            var access = context.Properties.GetTokenValue("access_token");
            var refresh = context.Properties.GetTokenValue("refresh_token");
            if (access is null || refresh is null) { context.RejectPrincipal(); return; }
            if (!long.TryParse(context.Properties.GetTokenValue("expires_at"), out var expires) ||
                DateTimeOffset.FromUnixTimeSeconds(expires) <= DateTimeOffset.UtcNow.AddMinutes(1))
            {
                var session = await auth.RefreshAsync(refresh, context.HttpContext.RequestAborted);
                SupabaseAuth.StoreTokens(context.Properties, session);
                access = session.AccessToken!;
                context.ShouldRenew = true;
            }
            var user = await auth.UserAsync(access, context.HttpContext.RequestAborted);
            var principal = await auth.PrincipalAsync(user, access, context.HttpContext.RequestAborted);
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) != context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
                return;
            }
            context.ReplacePrincipal(principal);
            context.HttpContext.Items["SupabaseAccessToken"] = access;
        }
        catch (SupabaseProfileException ex) when (ex.Failure == SupabaseProfileFailure.Inactive)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
        catch (SupabaseProfileException ex)
        {
            if (context.ShouldRenew && context.Principal is not null)
                await context.HttpContext.SignInAsync(context.Scheme.Name, context.Principal, context.Properties);
            logger.LogWarning("Falha de perfil {Failure}; sessão preservada. TraceId {TraceId}.", ex.Failure, context.HttpContext.TraceIdentifier);
            throw;
        }
        catch (SupabaseAuthException ex) when (ex.Status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or SupabaseAuthException)
        {
            logger.LogWarning("Supabase Auth indisponível ao validar sessão ({ErrorType}).", ex.GetType().Name);
            throw new SupabaseUnavailableException();
        }
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        var request = context.Request;
        if (request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 401;
        else if (request.Path.StartsWithSegments("/novo/admin"))
            context.Response.Redirect(request.PathBase + "/novo/admin/acesso");
        else if (request.Path.StartsWithSegments("/novo/gestao"))
            context.Response.Redirect(request.PathBase + "/novo/entrar" +
                QueryString.Create("returnUrl", request.PathBase + request.Path + request.QueryString));
        else context.Response.Redirect(request.Path.StartsWithSegments("/Admin") ? request.PathBase + "/Admin/Acesso" : context.RedirectUri);
        return Task.CompletedTask;
    }
    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    { context.Response.StatusCode = 403; return Task.CompletedTask; }
}

public sealed class SupabaseUnavailableException : Exception;
