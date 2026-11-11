using System.ComponentModel.DataAnnotations;

namespace LG_Vagas.Models.Portal;

// Conteúdo privado no banco configurado, sem caminho ou arquivo servido por wwwroot.
public sealed class CurriculoProfissional
{
    [Key] public string UsuarioId { get; set; } = "";
    public byte[] Conteudo { get; set; } = [];
    public DateTime AtualizadoEmUtc { get; set; } = DateTime.UtcNow;
}

public sealed record PortfolioViewModel(string Nome, PerfilProfissional Perfil);
