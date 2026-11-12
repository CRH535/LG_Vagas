using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class PerfilProfissional
{
    public string NomeCompleto { get; set; } = "";
    public string Papel { get; set; } = "usuario";
    public string EstadoConta { get; set; } = "active";
    public DateTime? ExcluidoEmUtc { get; set; }
    [Required] public string UsuarioId { get; set; } = "";
    [StringLength(90)] public string? Area { get; set; }
    [StringLength(80)] public string? Cidade { get; set; }
    [StringLength(600)] public string? Apresentacao { get; set; }
    [StringLength(200)] public string? TituloProfissional { get; set; }
    [StringLength(300)] public string? LinkedInUrl { get; set; }
    [StringLength(4000)] public string? Experiencias { get; set; }
    [StringLength(3000)] public string? Formacao { get; set; }
    [StringLength(1500)] public string? Competencias { get; set; }
    [StringLength(3000)] public string? Certificacoes { get; set; }
    [StringLength(4000)] public string? Projetos { get; set; }
    [StringLength(500)] public string? SiteProfissional { get; set; }
    public bool Publico { get; set; }
    public DateTime? AtualizadoEmUtc { get; set; }
}
