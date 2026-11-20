using LG_Vagas.Configuration;
using LG_Vagas.Data;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddLocalDotEnv(builder.Environment.ContentRootPath);
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<LG_Vagas.Aplicacao.ConsultaVagas>();
builder.Services.AddScoped<LG_Vagas.Aplicacao.ConsultaPortal>();
builder.Services.AddScoped<LG_Vagas.Aplicacao.ContaSessao>();
builder.Services.AddScoped<LG_Vagas.Aplicacao.AreaPessoal>();
builder.Services.AddScoped<LG_Vagas.Aplicacao.GestaoPortal>();
builder.Services.AddScoped<LG_Vagas.Aplicacao.Administracao>();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    if (!builder.Environment.IsDevelopment())
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});
builder.Services.AddHttpContextAccessor();
var url = builder.Configuration["Supabase:Url"];
var key = builder.Configuration["Supabase:PublishableKey"];
if (!Uri.TryCreate(url, UriKind.Absolute, out var supabaseUrl) || supabaseUrl.Scheme != "https" || string.IsNullOrWhiteSpace(key) || !key.StartsWith("sb_publishable_", StringComparison.Ordinal))
    throw new InvalidOperationException("Configure Supabase__Url (HTTPS) e Supabase__PublishableKey no .env.");
var raw = builder.Configuration.GetConnectionString("SupabasePostgres");
if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Configure ConnectionStrings__SupabasePostgres no .env com o login restrito do backend.");
var settings = new NpgsqlConnectionStringBuilder(raw)
{
    SslMode = SslMode.VerifyFull, Timeout = 10, CommandTimeout = 20,
    IncludeErrorDetail = false, SearchPath = "public", MaxPoolSize = 10
};
if (settings.Username is null || settings.Username.Split('.')[0] != "lgvagas_runtime")
    throw new InvalidOperationException("O backend exige o login lgvagas_runtime, sem propriedade de tabelas ou BYPASSRLS.");
builder.Services.AddDbContext<PortalDbContext>(options => options.UseNpgsql(settings.ConnectionString)
    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));
builder.Services.AddHttpClient<SupabaseAuth>(client =>
{
    client.BaseAddress = new Uri(supabaseUrl.AbsoluteUri.TrimEnd('/') + "/");
    client.DefaultRequestHeaders.Add("apikey", key);
    client.Timeout = TimeSpan.FromSeconds(15);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<SupabaseAccounts>();
builder.Services.AddHttpClient<AccountLifecycleClient>(client =>
{
    client.BaseAddress = new Uri(supabaseUrl.AbsoluteUri.TrimEnd('/') + "/");
    client.DefaultRequestHeaders.Add("apikey", key);
    client.Timeout = TimeSpan.FromMinutes(3);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<SupabaseCookieEvents>();
builder.Services.AddScoped<SupabaseHealthService>();
builder.Services.AddScoped<PostgresHealthService>();
builder.Services.AddHttpClient("SupabaseHealth", client => client.Timeout = TimeSpan.FromSeconds(5))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
var keysDirectory = builder.Configuration["Storage:DataDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(keysDirectory);
builder.Services.AddDataProtection().SetApplicationName("LGVagas.Supabase.v1")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(keysDirectory, "keys")));
if (OperatingSystem.IsWindows()) builder.Services.AddDataProtection().ProtectKeysWithDpapi();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "LGVagas.Supabase";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.LoginPath = "/Account/Login";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
    options.EventsType = typeof(SupabaseCookieEvents);
});
builder.Services.AddAuthorization();
var app = builder.Build();
// No DDL, demo seeding or privileged bootstrap on application startup.
if (!app.Environment.IsDevelopment()) { app.UseHsts(); }
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (LG_Vagas.Aplicacao.FalhaPortal ex)
    {
        if (context.Response.HasStarted) throw;
        context.Response.Headers.CacheControl = "no-store";
        if (context.Request.Path.StartsWithSegments("/api/v1"))
            await Results.Problem(detail: ex.Message, statusCode: ex.Status).ExecuteAsync(context);
        else
        {
            context.Response.StatusCode = ex.StatusMvc;
            if (ex.StatusMvc is not (403 or 404)) await context.Response.WriteAsync(ex.Message);
        }
    }
    catch (SupabaseProfileException ex)
    {
        app.Logger.LogWarning("Falha de perfil {Failure}; TraceId {TraceId}.", ex.Failure, context.TraceIdentifier);
        if (context.Response.HasStarted) throw;
        context.Response.StatusCode = ex.StatusCode;
        context.Response.Headers.CacheControl = "no-store";
        if (context.Request.Path.StartsWithSegments("/api/v1"))
            await Results.Problem(detail: ex.UserMessage, statusCode: context.Response.StatusCode).ExecuteAsync(context);
        else
            await context.Response.WriteAsync(ex.UserMessage);
    }
    catch (Exception ex) when (ex is NpgsqlException or DbUpdateException or SupabaseUnavailableException or SupabaseAuthException or HttpRequestException)
    {
        var pg = ex as PostgresException ?? ex.InnerException as PostgresException;
        var code = pg?.SqlState;
        app.Logger.LogError("Operação interrompida ({ErrorType}, SQLSTATE {SqlState}); TraceId {TraceId}.", ex.GetType().Name, code, context.TraceIdentifier);
        if (context.Response.HasStarted) throw;
        context.Response.Clear();
        context.Response.StatusCode = code == "42501" ? 403 : code is "23514" or "23505" ? 409 : 503;
        context.Response.Headers.CacheControl = "no-store";
        var mensagem = "Não foi possível concluir a operação. Seus dados não foram confirmados. Tente novamente. Referência: " + context.TraceIdentifier;
        if (context.Request.Path.StartsWithSegments("/api/v1"))
            await Results.Problem(detail: mensagem, statusCode: context.Response.StatusCode).ExecuteAsync(context);
        else
            await context.Response.WriteAsync(mensagem);
    }
});
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<SupabaseRequestTransaction>();
app.MapControllers();
app.MapStaticAssets();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();
app.Run();
public partial class Program { }
