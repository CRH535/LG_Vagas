using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class Candidatura
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VagaId { get; set; }
    public Vaga Vaga { get; set; } = null!;
    [Required] public string CandidatoId { get; set; } = "";
    [StringLength(1000)] public string? Mensagem { get; set; }
    public string Status { get; set; } = "Recebida";
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadaEmUtc { get; set; }
}
public sealed class CurriculoCandidatura
{
    public Guid CandidaturaId { get; set; }
    public Candidatura Candidatura { get; set; } = null!;
    public byte[] Conteudo { get; set; } = [];
}
public sealed class VagaSalva
{
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
    public Guid VagaId { get; set; }
    public Vaga Vaga { get; set; } = null!;
    [Required] public string UsuarioId { get; set; } = "";
}
