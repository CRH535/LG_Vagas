using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class Vaga
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public string Categoria { get; set; } = "Geral";
    public string? NivelExperiencia { get; set; }
    public DateTime? ExcluidaEmUtc { get; set; }
    [Required, StringLength(100, MinimumLength = 5)] public string Titulo { get; set; } = "";
    [Required, StringLength(100)] public string Empresa { get; set; } = "";
    [StringLength(80)] public string? Cidade { get; set; }
    [Required, StringLength(40)] public string Modalidade { get; set; } = "Presencial";
    [Required, StringLength(40)] public string TipoContrato { get; set; } = "CLT";
    [StringLength(60)] public string? FaixaSalarial { get; set; }
    [Required, StringLength(2500, MinimumLength = 20)] public string Descricao { get; set; } = "";
    public string[] RequisitosItens { get; set; } = [];
    [System.ComponentModel.DataAnnotations.Schema.NotMapped, StringLength(1400)]
    public string? Requisitos
    {
        get => string.Join("\n", RequisitosItens);
        set => RequisitosItens = (value ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
    public string AutorId { get; set; } = "";
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "published";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool Ativa { get => Status == "published"; set => Status = value ? "published" : "paused"; }
    public bool BloqueadaPelaModeracao { get; set; }
    public bool Demonstracao { get; set; }
}
