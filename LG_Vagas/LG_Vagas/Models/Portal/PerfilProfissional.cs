using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class PerfilProfissional
{
    public int Id { get; set; }
    [Required] public string UsuarioId { get; set; } = "";
    [StringLength(90)] public string? Area { get; set; }
    [StringLength(80)] public string? Cidade { get; set; }
    [StringLength(600)] public string? Apresentacao { get; set; }
}
