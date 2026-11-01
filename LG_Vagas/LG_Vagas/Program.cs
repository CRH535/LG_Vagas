using LG_Vagas.Data;
using Microsoft.AspNetCore.Authentication;
using LG_Vagas.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Serviços MVC já existentes: mantidos.
builder.Services.AddControllersWithViews();

// Adição isolada: banco local apenas para a autenticação da versão inicial.
// O arquivo de dados fica fora de wwwroot e não é versionado no GitHub.
var dataDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDirectory);
var authDatabasePath = Path.Combine(dataDirectory, "lgvagas-auth.db");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite($"Data Source={authDatabasePath}"));

// Banco independente para vagas/serviços: nenhuma tabela do Identity é alterada.
// Exemplos são inseridos uma única vez na criação de um novo banco local.
// Em reinicializações, a exclusão feita pelo administrador é preservada.
var portalDatabasePath = Path.Combine(dataDirectory, "lgvagas-portal.db");
var novoBancoPortal = !File.Exists(portalDatabasePath);
builder.Services.AddDbContext<PortalDbContext>(options =>
    options.UseSqlite($"Data Source={portalDatabasePath}"));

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
        if (context.Request.Path.StartsWithSegments("/Admin") &&
            !context.Request.Path.StartsWithSegments("/Admin/Acesso"))
            context.Response.Redirect("/Admin/Acesso");
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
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

// Inicialização compatível com o banco local V2. Para produção use migrações, backups e storage persistente.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.EnsureCreatedAsync();

    var portalDb = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
    await PortalSchemaUpgrade.ApplyAsync(portalDb);
    if (app.Environment.IsDevelopment() && novoBancoPortal)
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

app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
