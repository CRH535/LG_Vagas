namespace LG_Vagas.Models.Portal;
public sealed class PortalHomeViewModel
{
    public string Nome { get; set; } = "Visitante";
    public List<Vaga> Vagas { get; set; } = new();
    public List<Servico> Servicos { get; set; } = new();
    public int TotalVagas { get; set; }
    public int TotalServicos { get; set; }
    public int MinhasCandidaturas { get; set; }
    public int TotalProfissionais { get; set; }
    public List<ProfissionalDestaque> Profissionais { get; set; } = new();
}
public sealed record ProfissionalDestaque(string Id, string Nome, string? Titulo, string? Cidade);
public sealed class VagasViewModel
{
    public List<Vaga> Itens { get; set; } = new();
    public VagaFiltros Filtros { get; set; } = new();
    public List<string> Areas { get; set; } = new();
    public List<string> Contratos { get; set; } = new();
    public List<string> Experiencias { get; set; } = new();
}
public sealed class VagaFiltros
{
    public string? Busca { get; set; }
    public string? Modalidade { get; set; }
    public string? Area { get; set; }
    public string? Contrato { get; set; }
    public string? Salario { get; set; }
    public string? Experiencia { get; set; }
    public string? Data { get; set; }

    public bool Ativos => new[] { Busca, Modalidade, Area, Contrato, Salario, Experiencia, Data }
        .Any(valor => !string.IsNullOrWhiteSpace(valor));
}
public sealed class ServicosViewModel
{
    public List<Servico> Itens { get; set; } = new();
    public string? Busca { get; set; }
    public string? Categoria { get; set; }
}
public sealed class MeusAnunciosViewModel
{
    public List<Vaga> Vagas { get; set; } = new();
    public List<Servico> Servicos { get; set; } = new();
}
