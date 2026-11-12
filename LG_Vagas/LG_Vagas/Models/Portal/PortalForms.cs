using System.ComponentModel.DataAnnotations;
namespace LG_Vagas.Models.Portal;
public sealed class PublicarVagaForm
{
    [Display(Name="Cargo"), Required, StringLength(100, MinimumLength=5)] public string Titulo { get; set; } = "";
    [Display(Name="Empresa"), Required, StringLength(100)] public string Empresa { get; set; } = "";
    [Display(Name="Cidade"), Required, StringLength(80)] public string Cidade { get; set; } = "";
    [Display(Name="Modalidade"), Required] public string Modalidade { get; set; } = "Presencial";
    [Display(Name="Tipo de contrato"), Required] public string TipoContrato { get; set; } = "CLT";
    [Display(Name="Salário (opcional)"), StringLength(60)] public string? FaixaSalarial { get; set; }
    [Display(Name="Descrição"), Required, StringLength(2500, MinimumLength=20)] public string Descricao { get; set; } = "";
    [Display(Name="Requisitos (opcional)"), StringLength(1400)] public string? Requisitos { get; set; }
}
public sealed class PublicarServicoForm
{
    [Display(Name="Nome do serviço"), Required, StringLength(100, MinimumLength=5)] public string Titulo { get; set; } = "";
    [Display(Name="Categoria"), Required, StringLength(60)] public string Categoria { get; set; } = "";
    [Display(Name="Cidade"), Required, StringLength(80)] public string Cidade { get; set; } = "";
    [Display(Name="Descrição"), Required, StringLength(2500, MinimumLength=20)] public string Descricao { get; set; } = "";
    [Display(Name="Preço indicativo (opcional)"), StringLength(80)] public string? PrecoIndicativo { get; set; }
}
public sealed class EditarPerfilForm
{
    [Display(Name="Área de atuação"), StringLength(90)] public string? Area { get; set; }
    [Display(Name="Cidade"), StringLength(80)] public string? Cidade { get; set; }
    [Display(Name="Sobre você"), StringLength(600)] public string? Apresentacao { get; set; }
    [Display(Name="Título profissional"), StringLength(200)] public string? TituloProfissional { get; set; }
    [Display(Name="Perfil do LinkedIn"), StringLength(300), LinkProfissional(true)] public string? LinkedInUrl { get; set; }
    [Display(Name="Experiências profissionais"), StringLength(4000)] public string? Experiencias { get; set; }
    [Display(Name="Formação acadêmica"), StringLength(3000)] public string? Formacao { get; set; }
    [Display(Name="Competências técnicas"), StringLength(1500)] public string? Competencias { get; set; }
    [Display(Name="Certificações"), StringLength(3000)] public string? Certificacoes { get; set; }
    [Display(Name="Projetos desenvolvidos"), StringLength(4000)] public string? Projetos { get; set; }
    [Display(Name="Site profissional ou projetos"), StringLength(500), LinkProfissional] public string? SiteProfissional { get; set; }
    [Display(Name="Publicar meu portfólio para quem tiver o link")] public bool Publico { get; set; }
}
