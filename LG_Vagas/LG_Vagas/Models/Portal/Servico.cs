using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class Servico
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TipoCobranca { get; set; } = "orcamento";
    public DateTime? ExcluidoEmUtc { get; set; }
    [Required, StringLength(100, MinimumLength = 5)] public string Titulo { get; set; } = "";
    [Required, StringLength(60)] public string Categoria { get; set; } = "";
    [StringLength(80)] public string? Cidade { get; set; }
    [Required, StringLength(2500, MinimumLength = 20)] public string Descricao { get; set; } = "";
    [StringLength(80)] public string? PrecoIndicativo { get; set; }
    [StringLength(100)] public string Profissional { get; set; } = "";
    public string AutorId { get; set; } = "";
    public DateTime CriadoEmUtc { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "published";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool Ativo { get => Status == "published"; set => Status = value ? "published" : "paused"; }
    public bool BloqueadoPelaModeracao { get; set; }
    public bool Demonstracao { get; set; }
}
