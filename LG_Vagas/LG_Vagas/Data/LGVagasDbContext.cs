using LG_Vagas.Models;
using LG_Vagas.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;

namespace LG_Vagas.Data;

// Maps the existing public Supabase schema. Authentication belongs to Supabase Auth.
public abstract class LGVagasDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Vaga> Vagas => Set<Vaga>();
    public DbSet<Servico> Servicos => Set<Servico>();
    public DbSet<Candidatura> Candidaturas => Set<Candidatura>();
    public DbSet<CurriculoCandidatura> CurriculosCandidaturas => Set<CurriculoCandidatura>();
    public DbSet<VagaSalva> VagasSalvas => Set<VagaSalva>();
    public DbSet<PerfilProfissional> Perfis => Set<PerfilProfissional>();
    public DbSet<FotoProfissional> FotosProfissionais => Set<FotoProfissional>();
    public DbSet<CurriculoProfissional> Curriculos => Set<CurriculoProfissional>();
    public DbSet<PermissaoPublicacao> Permissoes => Set<PermissaoPublicacao>();
    public DbSet<SolicitacaoServico> SolicitacoesServicos => Set<SolicitacaoServico>();
    public DbSet<Empresa> Empresas => Set<Empresa>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("public");
        base.OnModelCreating(modelBuilder);
        var uuid = new ValueConverter<string, Guid>(v => Guid.Parse(v), v => v.ToString());
        var optionalUuid = new ValueConverter<string?, Guid>(v => Guid.Parse(v!), v => v.ToString());
        var json = new ValueConverter<string?, string>(v => JsonSerializer.Serialize(Linhas(v), (JsonSerializerOptions?)null), v => LerJson(v));
        var perfil = modelBuilder.Entity<PerfilProfissional>();
        perfil.ToTable("profiles"); perfil.HasKey(x => x.UsuarioId);
        perfil.Property(x => x.UsuarioId).HasColumnName("id").HasConversion(uuid);
        perfil.Property(x => x.NomeCompleto).HasColumnName("full_name");
        perfil.Property(x => x.Papel).HasColumnName("role");
        perfil.Property(x => x.EstadoConta).HasColumnName("account_status");
        perfil.Property(x => x.ExcluidoEmUtc).HasColumnName("deleted_at");
        perfil.Property(x => x.Area).HasColumnName("area");
        perfil.Property(x => x.Cidade).HasColumnName("city");
        perfil.Property(x => x.Apresentacao).HasColumnName("bio");
        perfil.Property(x => x.TituloProfissional).HasColumnName("professional_title");
        perfil.Property(x => x.LinkedInUrl).HasColumnName("linkedin_url");
        perfil.Property(x => x.SiteProfissional).HasColumnName("website");
        perfil.Property(x => x.Experiencias).HasColumnName("experiences").HasConversion(json).HasColumnType("jsonb").IsRequired();
        perfil.Property(x => x.Formacao).HasColumnName("education").HasConversion(json).HasColumnType("jsonb").IsRequired();
        perfil.Property(x => x.Competencias).HasColumnName("competencies").HasConversion(json).HasColumnType("jsonb").IsRequired();
        perfil.Property(x => x.Certificacoes).HasColumnName("certifications").HasConversion(json).HasColumnType("jsonb").IsRequired();
        perfil.Property(x => x.Projetos).HasColumnName("projects").HasConversion(json).HasColumnType("jsonb").IsRequired();
        perfil.Property(x => x.Publico).HasColumnName("profile_visibility").HasConversion(v => v ? "public" : "restricted", v => v == "public");
        perfil.Property(x => x.AtualizadoEmUtc).HasColumnName("updated_at").IsRequired();

        var foto = modelBuilder.Entity<FotoProfissional>();
        foto.ToTable("profile_photos"); foto.HasKey(x => new { x.UsuarioId, x.Tipo });
        foto.Property(x => x.UsuarioId).HasColumnName("user_id").HasConversion(uuid);
        foto.Property(x => x.Tipo).HasColumnName("kind");
        foto.Property(x => x.Conteudo).HasColumnName("content");
        foto.Property(x => x.ContentType).HasColumnName("content_type");
        foto.Property(x => x.AtualizadoEmUtc).HasColumnName("updated_at");

        var vaga = modelBuilder.Entity<Vaga>(); vaga.ToTable("jobs");
        vaga.Property(x => x.Id).HasColumnName("id");
        vaga.Property(x => x.EmpresaId).HasColumnName("company_id");
        vaga.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.NoAction);
        vaga.Property(x => x.Categoria).HasColumnName("category");
        vaga.Property(x => x.NivelExperiencia).HasColumnName("experience_level");
        vaga.Property(x => x.Titulo).HasColumnName("title");
        vaga.Property(x => x.Empresa).HasColumnName("company_name");
        vaga.Property(x => x.Cidade).HasColumnName("city");
        vaga.Property(x => x.Modalidade).HasColumnName("work_model").HasConversion(v => v == "Híbrido" ? "hibrido" : v.ToLowerInvariant(), v => v == "hibrido" ? "Híbrido" : v == "remoto" ? "Remoto" : "Presencial");
        vaga.Property(x => x.TipoContrato).HasColumnName("employment_type");
        vaga.Property(x => x.FaixaSalarial).HasColumnName("salary_label");
        vaga.Property(x => x.Descricao).HasColumnName("description");
        vaga.Property(x => x.RequisitosItens).HasColumnName("requirements");
        vaga.Property(x => x.AutorId).HasColumnName("author_id").HasConversion(uuid);
        vaga.Property(x => x.CriadaEmUtc).HasColumnName("created_at");
        vaga.Property(x => x.Status).HasColumnName("status");
        vaga.Property(x => x.BloqueadaPelaModeracao).HasColumnName("moderation_blocked");
        vaga.Ignore(x => x.Demonstracao);
        vaga.Property(x => x.ExcluidaEmUtc).HasColumnName("deleted_at");
        vaga.HasQueryFilter(x => x.ExcluidaEmUtc == null);

        var empresa = modelBuilder.Entity<Empresa>(); empresa.ToTable("companies");
        empresa.Property(x => x.Id).HasColumnName("id");
        empresa.Property(x => x.ProprietarioId).HasColumnName("owner_id").HasConversion(uuid);
        empresa.Property(x => x.Nome).HasColumnName("legal_name");
        empresa.Property(x => x.NomeFantasia).HasColumnName("trade_name");

        var servico = modelBuilder.Entity<Servico>(); servico.ToTable("services");
        servico.Property(x => x.Id).HasColumnName("id");
        servico.Property(x => x.Titulo).HasColumnName("title");
        servico.Property(x => x.Categoria).HasColumnName("category");
        servico.Property(x => x.Cidade).HasColumnName("city");
        servico.Property(x => x.Descricao).HasColumnName("description");
        servico.Property(x => x.TipoCobranca).HasColumnName("billing_type");
        servico.Property(x => x.PrecoIndicativo).HasColumnName("price_label");
        servico.Property(x => x.Profissional).HasColumnName("provider_name");
        servico.Property(x => x.AutorId).HasColumnName("provider_id").HasConversion(uuid);
        servico.Property(x => x.CriadoEmUtc).HasColumnName("created_at");
        servico.Property(x => x.Status).HasColumnName("status");
        servico.Property(x => x.BloqueadoPelaModeracao).HasColumnName("moderation_blocked");
        servico.Ignore(x => x.Demonstracao);
        servico.Property(x => x.ExcluidoEmUtc).HasColumnName("deleted_at");
        servico.HasQueryFilter(x => x.ExcluidoEmUtc == null);

        var candidatura = modelBuilder.Entity<Candidatura>(); candidatura.ToTable("applications");
        candidatura.Property(x => x.Id).HasColumnName("id");
        candidatura.Property(x => x.VagaId).HasColumnName("job_id");
        candidatura.Property(x => x.CandidatoId).HasColumnName("candidate_id").HasConversion(uuid);
        candidatura.Property(x => x.Mensagem).HasColumnName("cover_message");
        candidatura.Property(x => x.Status).HasColumnName("status").HasConversion(v => PortalStatus.CandidaturaBanco(v), v => PortalStatus.CandidaturaTela(v));
        candidatura.Property(x => x.CriadaEmUtc).HasColumnName("applied_at");
        candidatura.Property(x => x.AtualizadaEmUtc).HasColumnName("updated_at").ValueGeneratedOnAddOrUpdate();
        var curriculoCandidatura = modelBuilder.Entity<CurriculoCandidatura>();
        curriculoCandidatura.ToTable("application_resumes");
        curriculoCandidatura.HasKey(x => x.CandidaturaId);
        curriculoCandidatura.Property(x => x.CandidaturaId).HasColumnName("application_id");
        curriculoCandidatura.Property(x => x.Conteudo).HasColumnName("content");
        curriculoCandidatura.HasOne(x => x.Candidatura).WithOne()
            .HasForeignKey<CurriculoCandidatura>(x => x.CandidaturaId).OnDelete(DeleteBehavior.Cascade);

        var salva = modelBuilder.Entity<VagaSalva>(); salva.ToTable("saved_jobs");
        salva.HasKey(x => new { x.UsuarioId, x.VagaId });
        salva.Property(x => x.UsuarioId).HasColumnName("user_id").HasConversion(uuid);
        salva.Property(x => x.VagaId).HasColumnName("job_id");
        salva.Property(x => x.CriadaEmUtc).HasColumnName("created_at");

        var permissao = modelBuilder.Entity<PermissaoPublicacao>(); permissao.ToTable("access_requests");
        permissao.Property(x => x.Id).HasColumnName("id");
        permissao.Property(x => x.UsuarioId).HasColumnName("user_id").HasConversion(uuid);
        permissao.Property(x => x.Tipo).HasColumnName("permission").HasConversion(v => v == "Vaga" ? "publicar_vaga" : "publicar_servico", v => v == "publicar_vaga" ? "Vaga" : "Servico");
        permissao.Property(x => x.Status).HasColumnName("status").HasConversion(v => v == "Recusada" ? "rejeitada" : v.ToLowerInvariant(), v => v == "rejeitada" ? "Recusada" : v == "aprovada" ? "Aprovada" : v == "revogada" ? "Revogada" : "Pendente");
        permissao.Property(x => x.Justificativa).HasColumnName("justification");
        permissao.Property(x => x.Observacao).HasColumnName("decision_reason");
        permissao.Property(x => x.CriadaEmUtc).HasColumnName("requested_at");
        permissao.Property(x => x.AvaliadaEmUtc).HasColumnName("decided_at");
        permissao.Property(x => x.AvaliadorId).HasColumnName("reviewed_by").HasConversion(optionalUuid);

        var pedido = modelBuilder.Entity<SolicitacaoServico>(); pedido.ToTable("service_requests");
        pedido.Property(x => x.Id).HasColumnName("id");
        pedido.Property(x => x.ServicoId).HasColumnName("service_id");
        pedido.Property(x => x.SolicitanteId).HasColumnName("client_id").HasConversion(uuid);
        pedido.Property(x => x.PrestadorId).HasColumnName("provider_id").HasConversion(uuid);
        pedido.Property(x => x.Mensagem).HasColumnName("need_description");
        pedido.Property(x => x.Status).HasColumnName("status").HasConversion(v => PortalStatus.ServicoBanco(v), v => PortalStatus.ServicoTela(v));
        pedido.Property(x => x.CriadaEmUtc).HasColumnName("created_at");

        var curriculo = modelBuilder.Entity<CurriculoProfissional>(); curriculo.ToTable("resumes");
        curriculo.Property(x => x.UsuarioId).HasColumnName("user_id").HasConversion(uuid);
        curriculo.Property(x => x.Conteudo).HasColumnName("content");
        curriculo.Property(x => x.AtualizadoEmUtc).HasColumnName("updated_at");
        modelBuilder.Entity<PermissaoPublicacao>().HasIndex(x => new { x.UsuarioId, x.Tipo }).IsUnique()
            .HasDatabaseName("access_requests_one_active").HasFilter("status in ('pendente','aprovada')");
        modelBuilder.Entity<SolicitacaoServico>().HasOne(x => x.Servico).WithMany().HasForeignKey(x => x.ServicoId).OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<Candidatura>().HasIndex(x => new { x.VagaId, x.CandidatoId }).IsUnique()
            .HasDatabaseName("applications_job_id_candidate_id_key");
        modelBuilder.Entity<Candidatura>().HasOne(x => x.Vaga).WithMany().HasForeignKey(x => x.VagaId).OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<VagaSalva>().HasOne(x => x.Vaga).WithMany().HasForeignKey(x => x.VagaId).OnDelete(DeleteBehavior.Cascade);
    }
    private static string[] Linhas(string? value) => (value ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static string LerJson(string value) => string.Join("\n", JsonSerializer.Deserialize<string[]>(value) ?? []);
}
