namespace LG_Vagas.Models;

// Application data only; credentials and identity belong to Supabase Auth.
public sealed class ApplicationUser
{
    public string Id { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string NomeCompleto { get; set; } = string.Empty;
}
