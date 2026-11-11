using LG_Vagas.Models;
using Microsoft.AspNetCore.Identity;

namespace LG_Vagas.Data;

public static class AdminBootstrap
{
    // Administrador de desenvolvimento, nunca provisionado em produção.

    public static readonly string LocalEmail =
    Environment.GetEnvironmentVariable("LGVAGAS_LOCAL_ADMIN_EMAIL") ?? "";

    public static readonly string LocalPassword =
    Environment.GetEnvironmentVariable("LGVAGAS_LOCAL_ADMIN_PASSWORD") ?? "";


    public static async Task ExecuteAsync(IServiceProvider services, IConfiguration config, bool isDevelopment)
    {
        var email = config["AdminBootstrap:Email"]?.Trim();
        var password = config["AdminBootstrap:Password"];
        var local = false;
        if (isDevelopment && config.GetValue<bool>("AdminBootstrap:EnableLocalAdmin") &&
            string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            email = LocalEmail;
            password = LocalPassword;
            local = true;
        }
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password)) return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Configure AdminBootstrap:Email e AdminBootstrap:Password juntos.");
        if (!isDevelopment && string.Equals(email, LocalEmail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("O administrador de desenvolvimento não pode ser utilizado em produção.");

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        const string role = "Administrador";
        if (!await roles.RoleExistsAsync(role))
        {
            var result = await roles.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded) throw new InvalidOperationException("Não foi possível criar o papel Administrador.");
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email, Email = email, NomeCompleto = local ? "Administrador local" : "Administrador LG Vagas",
                EmailConfirmed = true
            };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException("Não foi possível criar o administrador inicial. Verifique e-mail e senha.");
            var assign = await users.AddToRoleAsync(user, role);
            if (!assign.Succeeded)
                throw new InvalidOperationException("Não foi possível atribuir a função de Administrador.");
            return;
        }
        // Conta existente só é aceita se já era administradora.
        // Não promover um usuário existente mesmo se coincidir com o e-mail configurado.
        if (!await users.IsInRoleAsync(user, role))
            throw new InvalidOperationException("O e-mail do administrador inicial já pertence a uma conta comum.");
    }
}
