using System.ComponentModel.DataAnnotations;

namespace LG_Vagas.Models.Portal;

// Aprovação separada por tipo; ninguém se atribui permissão via cadastro.
public sealed class PermissaoPublicacao
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, StringLength(450)] public string UsuarioId { get; set; } = "";
    [Required, StringLength(20)] public string Tipo { get; set; } = "Vaga";
    [Required, StringLength(20)] public string Status { get; set; } = "Pendente";
    [StringLength(500)] public string Justificativa { get; set; } = "";
    [StringLength(500)] public string? Observacao { get; set; }
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
    public DateTime? AvaliadaEmUtc { get; set; }
    [StringLength(450)] public string? AvaliadorId { get; set; }
}

public sealed class SolicitacaoServico
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ServicoId { get; set; }
    public string PrestadorId { get; set; } = "";
    public Servico Servico { get; set; } = null!;
    [Required, StringLength(450)] public string SolicitanteId { get; set; } = "";
    [Required, StringLength(1000)] public string Mensagem { get; set; } = "";
    [Required, StringLength(30)] public string Status { get; set; } = "Recebida";
    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
}

public sealed class SolicitarPermissaoForm
{
    [Required] public string Tipo { get; set; } = "Vaga";
    [Required, StringLength(500, MinimumLength = 15)] public string Justificativa { get; set; } = "";
}

public sealed class SolicitarServicoForm
{
    [Required, StringLength(1000, MinimumLength = 15)] public string Mensagem { get; set; } = "";
}

public sealed class AdminDashboardViewModel
{
    public List<PermissaoPublicacao> Solicitacoes { get; set; } = new();
    public Dictionary<string, string> Nomes { get; set; } = new();
    public int Usuarios { get; set; }
    public int Vagas { get; set; }
    public int Servicos { get; set; }
}

public sealed class GerenciarVagaViewModel
{
    public Vaga Vaga { get; set; } = null!;
    public List<Candidatura> Candidaturas { get; set; } = new();
    public Dictionary<string, string> Candidatos { get; set; } = new();
    public HashSet<Guid> CandidaturasComCurriculo { get; set; } = new();
}

public sealed class MinhasSolicitacoesViewModel
{
    public List<SolicitacaoServico> Enviadas { get; set; } = new();
    public List<SolicitacaoServico> Recebidas { get; set; } = new();
    public Dictionary<string, string> Clientes { get; set; } = new();
}

public sealed class AdminUsuarioViewModel
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public bool Administrador { get; set; }
    public bool Ativa { get; set; }
    public bool ExclusaoPendente { get; set; }
}

public sealed class AdminUsuariosViewModel
{
    public List<AdminUsuarioViewModel> Itens { get; set; } = new();
    public string? Busca { get; set; }
    public int Pagina { get; set; }
    public int TotalPaginas { get; set; }
    public int Total { get; set; }
    public string? UsuarioAtualId { get; set; }
}
