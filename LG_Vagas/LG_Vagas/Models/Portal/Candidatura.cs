using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class Candidatura
{
    public int Id { get; set; }
    public int VagaId { get; set; }
    public Vaga Vaga { get; set; } = null!;
    [Required] public string CandidatoId { get; set; } = "";
    [StringLength(1000)] public string Mensagem { get; set; } = "";
    public string Status { get; set; } = "Recebida";
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
}
public sealed class VagaSalva
{
    public int Id { get; set; }
    public int VagaId { get; set; }
    public Vaga Vaga { get; set; } = null!;
    [Required] public string UsuarioId { get; set; } = "";
}
