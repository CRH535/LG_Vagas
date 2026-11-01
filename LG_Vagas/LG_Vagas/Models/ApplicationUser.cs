using Microsoft.AspNetCore.Identity;

namespace LG_Vagas.Models;

// Usuário do Identity.
public sealed class ApplicationUser : IdentityUser
{
    public string NomeCompleto { get; set; } = string.Empty;
}
