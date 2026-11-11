using LG_Vagas.Models;
using LG_Vagas.Models.Portal;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Data;

// Modelo único no PostgreSQL: Identity e dados do portal compartilham o mesmo banco
// Supabase, permitindo que a primeira criação do schema inclua todas as tabelas.
public abstract class LGVagasDbContext(DbContextOptions options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Vaga> Vagas => Set<Vaga>();
    public DbSet<Servico> Servicos => Set<Servico>();
    public DbSet<Candidatura> Candidaturas => Set<Candidatura>();
    public DbSet<VagaSalva> VagasSalvas => Set<VagaSalva>();
    public DbSet<PerfilProfissional> Perfis => Set<PerfilProfissional>();
    public DbSet<CurriculoProfissional> Curriculos => Set<CurriculoProfissional>();
    public DbSet<PermissaoPublicacao> Permissoes => Set<PermissaoPublicacao>();
    public DbSet<SolicitacaoServico> SolicitacoesServicos => Set<SolicitacaoServico>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("lgvagas");
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<PermissaoPublicacao>().HasIndex(x => new { x.UsuarioId, x.Tipo }).IsUnique();
        modelBuilder.Entity<SolicitacaoServico>().HasIndex(x => new { x.ServicoId, x.SolicitanteId }).IsUnique();
        modelBuilder.Entity<SolicitacaoServico>().HasOne(x => x.Servico).WithMany().HasForeignKey(x => x.ServicoId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Candidatura>().HasIndex(x => new { x.VagaId, x.CandidatoId }).IsUnique();
        modelBuilder.Entity<VagaSalva>().HasIndex(x => new { x.VagaId, x.UsuarioId }).IsUnique();
        modelBuilder.Entity<PerfilProfissional>().HasIndex(x => x.UsuarioId).IsUnique();
        modelBuilder.Entity<Candidatura>().HasOne(x => x.Vaga).WithMany().HasForeignKey(x => x.VagaId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<VagaSalva>().HasOne(x => x.Vaga).WithMany().HasForeignKey(x => x.VagaId).OnDelete(DeleteBehavior.Cascade);
    }
}
