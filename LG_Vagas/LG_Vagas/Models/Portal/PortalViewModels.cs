namespace LG_Vagas.Models.Portal;
public sealed class PortalHomeViewModel
{
    public string Nome { get; set; } = "Visitante";
    public List<Vaga> Vagas { get; set; } = new();
    public List<Servico> Servicos { get; set; } = new();
    public int TotalVagas { get; set; }
    public int TotalServicos { get; set; }
    public int MinhasCandidaturas { get; set; }
}
public sealed class VagasViewModel
{
    public List<Vaga> Itens { get; set; } = new();
    public string? Busca { get; set; }
    public string? Modalidade { get; set; }
}
public sealed class ServicosViewModel
{
    public List<Servico> Itens { get; set; } = new();
    public string? Busca { get; set; }
    public string? Categoria { get; set; }
}
public sealed class CandidaturaItemViewModel
{
    public Candidatura Candidatura { get; set; } = null!;
    public Vaga Vaga { get; set; } = null!;
}
public sealed class MeusAnunciosViewModel
{
    public List<Vaga> Vagas { get; set; } = new();
    public List<Servico> Servicos { get; set; } = new();
}
