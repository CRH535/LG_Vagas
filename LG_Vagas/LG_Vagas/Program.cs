using LG_Vagas.Data;
using Npgsql;
using Microsoft.AspNetCore.Authentication;
using LG_Vagas.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

var builder = WebApplication.CreateBuilder(args);

// Serviços MVC já existentes: mantidos.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<LG_Vagas.Services.SupabaseHealthService>();
builder.Services.AddScoped<LG_Vagas.Services.PostgresHealthService>();
builder.Services.AddHttpClient("SupabaseHealth", client => client.Timeout = TimeSpan.FromSeconds(5))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

// Supabase PostgreSQL é o banco principal e único do sistema.
// Configure ConnectionStrings__SupabasePostgres no ambiente (nunca grave a senha no Git).
var supabaseConnection = builder.Configuration.GetConnectionString("SupabasePostgres");
if (string.IsNullOrWhiteSpace(supabaseConnection))
    throw new InvalidOperationException("Falta configurar ConnectionStrings:SupabasePostgres com a connection string PostgreSQL do Supabase.");

var postgresBuilder = new NpgsqlConnectionStringBuilder(supabaseConnection)
{
    SslMode = SslMode.Require,
    Timeout = 15,
    CommandTimeout = 30,
    IncludeErrorDetail = false,
    SearchPath = "lgvagas"
};
var finalConnectionString = postgresBuilder.ConnectionString;
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(finalConnectionString, npgsql => npgsql.EnableRetryOnFailure(3)));
builder.Services.AddDbContext<PortalDbContext>(options =>
    options.UseNpgsql(finalConnectionString, npgsql => npgsql.EnableRetryOnFailure(3)));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Revoga prontamente o cookie de contas apagadas ou com credenciais alteradas.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.Zero);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "LGVagas.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // HTTPS obrigatório em produção; SameAsRequest mantém os testes HTTP locais funcionais.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        if (context.Request.Path.StartsWithSegments("/Admin") &&
            !context.Request.Path.StartsWithSegments("/Admin/Acesso"))
            context.Response.Redirect("/Admin/Acesso");
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        if (context.Request.Path.StartsWithSegments("/Admin"))
            context.Response.Redirect("/Admin/Acesso");
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

var app = builder.Build();

// Cria o schema completo na primeira execução. Os dois contextos compartilham
// exatamente o mesmo modelo e conexão; por isso não tentamos criar um segundo schema parcial.
using (var scope = app.Services.CreateScope())
{
    // O schema próprio evita colisão com os schemas internos auth/storage do Supabase.
    // Criamos o schema antes do EnsureCreated para que o EF trabalhe somente nele.
    var schemaConnectionString = new NpgsqlConnectionStringBuilder(finalConnectionString) { SearchPath = "public" }.ConnectionString;
    await using (var schemaConnection = new NpgsqlConnection(schemaConnectionString))
    {
        await schemaConnection.OpenAsync();
        await using var schemaCommand = new NpgsqlCommand("CREATE SCHEMA IF NOT EXISTS lgvagas", schemaConnection);
        await schemaCommand.ExecuteNonQueryAsync();
    }

    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    // Supabase já contém tabelas internas em outros schemas (auth, storage, public).
    // EnsureCreatedAsync verifica tabelas no banco inteiro e pode pular a criação.
    // Por isso verificamos SOMENTE nosso schema e criamos o modelo nele.
    bool hasAnyApplicationTable;
    bool hasIdentityTable;
    await using (var checkConnection = new NpgsqlConnection(finalConnectionString))
    {
        await checkConnection.OpenAsync();
        await using var checkCommand = new NpgsqlCommand("""
            SELECT COUNT(*)::integer,
                   COUNT(*) FILTER (WHERE table_name = 'AspNetUsers')::integer
            FROM information_schema.tables
            WHERE table_schema = 'lgvagas' AND table_type = 'BASE TABLE'
            """, checkConnection);
        await using var reader = await checkCommand.ExecuteReaderAsync();
        await reader.ReadAsync();
        hasAnyApplicationTable = reader.GetInt32(0) > 0;
        hasIdentityTable = reader.GetInt32(1) > 0;
    }

    if (!hasAnyApplicationTable)
    {
        var creator = db.GetService<IRelationalDatabaseCreator>();
        await creator.CreateTablesAsync();
    }
    else if (!hasIdentityTable)
    {
        throw new InvalidOperationException(
            "O schema lgvagas contém tabelas parciais, mas falta AspNetUsers. " +
            "Faça backup e corrija as tabelas parciais antes de tentar inicializar.");
    }


    var portalDb = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
    if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("PortalDemo:SeedEnabled"))
        await PortalDemoSeed.SeedAsync(portalDb);
    await AdminBootstrap.ExecuteAsync(scope.ServiceProvider, app.Configuration, app.Environment.IsDevelopment());
}

// Pipeline original preservado com acréscimo obrigatório de autenticação.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
// Disponibiliza arquivos de wwwroot, incluindo imagens.
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
// Nunca aceita sessões da conta local de demonstração fora de Desenvolvimento,
// mesmo se um banco de testes tiver sido copiado indevidamente para o servidor.
if (!app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        if (string.Equals(context.User.Identity?.Name, AdminBootstrap.LocalEmail, StringComparison.OrdinalIgnoreCase))
        {
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Conta local de desenvolvimento indisponível em produção.");
            return;
        }
        await next();
    });
}
app.UseAuthorization();

app.MapControllers();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Ponto de entrada para testes HTTP com host e banco isolados.
public partial class Program { }
