using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class Vaga
{
    public int Id { get; set; }
    [Required, StringLength(100, MinimumLength = 5)] public string Titulo { get; set; } = "";
    [Required, StringLength(100)] public string Empresa { get; set; } = "";
    [Required, StringLength(80)] public string Cidade { get; set; } = "";
    [Required, StringLength(40)] public string Modalidade { get; set; } = "Presencial";
    [Required, StringLength(40)] public string TipoContrato { get; set; } = "CLT";
    [StringLength(60)] public string? FaixaSalarial { get; set; }
    [Required, StringLength(2500, MinimumLength = 20)] public string Descricao { get; set; } = "";
    [StringLength(1400)] public string? Requisitos { get; set; }
    public string? AutorId { get; set; }
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
    public bool Ativa { get; set; } = true;
    public bool BloqueadaPelaModeracao { get; set; }
    public bool Demonstracao { get; set; }
}
