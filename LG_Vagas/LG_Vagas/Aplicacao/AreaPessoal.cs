using LG_Vagas.Data;
using LG_Vagas.Models;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Aplicacao;

public sealed class AreaPessoal(PortalDbContext db)
{
    public async Task<PerfilPessoal> PerfilAsync(ApplicationUser conta, CancellationToken ct)
    {
        var perfil = await db.Perfis.AsNoTracking().FirstOrDefaultAsync(item => item.UsuarioId == conta.Id, ct);
        var temCurriculo = await db.Curriculos.AnyAsync(item => item.UsuarioId == conta.Id, ct);
        return new(conta.Id, conta.NomeCompleto, conta.Email, perfil is not null, temCurriculo, new EditarPerfilForm
        {
            Area = perfil?.Area, Cidade = perfil?.Cidade, Apresentacao = perfil?.Apresentacao,
            TituloProfissional = perfil?.TituloProfissional, LinkedInUrl = perfil?.LinkedInUrl,
            Experiencias = perfil?.Experiencias, Formacao = perfil?.Formacao, Competencias = perfil?.Competencias,
            Certificacoes = perfil?.Certificacoes, Projetos = perfil?.Projetos, SiteProfissional = perfil?.SiteProfissional,
            Publico = perfil?.Publico ?? false
        });
    }

    public async Task SalvarPerfilAsync(ApplicationUser conta, EditarPerfilForm dados, CancellationToken ct)
    {
        var perfil = await db.Perfis.FirstOrDefaultAsync(item => item.UsuarioId == conta.Id, ct);
        if (perfil is null)
        {
            perfil = new PerfilProfissional { UsuarioId = conta.Id, NomeCompleto = conta.NomeCompleto };
            db.Perfis.Add(perfil);
        }
        perfil.Area = Limpar(dados.Area);
        perfil.Cidade = Limpar(dados.Cidade);
        perfil.Apresentacao = Limpar(dados.Apresentacao);
        perfil.TituloProfissional = Limpar(dados.TituloProfissional);
        perfil.LinkedInUrl = Limpar(dados.LinkedInUrl);
        perfil.Experiencias = Limpar(dados.Experiencias);
        perfil.Formacao = Limpar(dados.Formacao);
        perfil.Competencias = Limpar(dados.Competencias);
        perfil.Certificacoes = Limpar(dados.Certificacoes);
        perfil.Projetos = Limpar(dados.Projetos);
        perfil.SiteProfissional = Limpar(dados.SiteProfissional);
        perfil.Publico = dados.Publico;
        perfil.AtualizadoEmUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task SalvarCurriculoAsync(string usuarioId, IFormFile? arquivo, CancellationToken ct)
    {
        var bytes = await CurriculoValidator.LerPdfAsync(arquivo, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public.resumes (user_id, content, updated_at)
            VALUES ({Guid.Parse(usuarioId)}, {bytes}, {DateTime.UtcNow})
            ON CONFLICT (user_id) DO UPDATE SET content = excluded.content, updated_at = excluded.updated_at
            """, ct);
    }

    public async Task<byte[]?> CurriculoAsync(string usuarioId, CancellationToken ct) =>
        await db.Curriculos.AsNoTracking().Where(item => item.UsuarioId == usuarioId)
            .Select(item => item.Conteudo).FirstOrDefaultAsync(ct);

    public async Task SalvarFotoAsync(string usuarioId, string tipo, IFormFile? arquivo, CancellationToken ct)
    {
        var (conteudo, contentType) = await FotoProfissionalValidator.LerAsync(arquivo, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public.profile_photos (user_id, kind, content, content_type, updated_at)
            VALUES ({Guid.Parse(usuarioId)}, {tipo}, {conteudo}, {contentType}, {DateTime.UtcNow})
            ON CONFLICT (user_id, kind) DO UPDATE SET content = excluded.content,
                content_type = excluded.content_type, updated_at = excluded.updated_at
            """, ct);
    }

    public Task<FotoProfissional?> FotoAsync(string usuarioId, string tipo, CancellationToken ct) =>
        db.FotosProfissionais.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == usuarioId && x.Tipo == tipo, ct);

    public Task RemoverFotoAsync(string usuarioId, string tipo, CancellationToken ct) =>
        db.FotosProfissionais.Where(x => x.UsuarioId == usuarioId && x.Tipo == tipo).ExecuteDeleteAsync(ct);

    public Task<List<Vaga>> FavoritosAsync(string usuarioId, CancellationToken ct) =>
        db.VagasSalvas.AsNoTracking().Where(item => item.UsuarioId == usuarioId)
            .OrderByDescending(item => item.CriadaEmUtc).Select(item => item.Vaga).ToListAsync(ct);

    public async Task<bool?> DefinirFavoritoAsync(string usuarioId, Guid vagaId, bool? salvar, CancellationToken ct)
    {
        var favoritos = db.VagasSalvas.Where(item => item.UsuarioId == usuarioId && item.VagaId == vagaId);
        var destino = salvar ?? !await favoritos.AnyAsync(ct);
        if (salvar != false && !await db.Vagas.AnyAsync(item => item.Id == vagaId, ct)) return null;
        if (destino)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO public.saved_jobs (user_id, job_id) VALUES ({Guid.Parse(usuarioId)}, {vagaId})
                ON CONFLICT (user_id, job_id) DO NOTHING
                """, ct);
        }
        else
        {
            await favoritos.ExecuteDeleteAsync(ct);
        }
        return destino;
    }

    private static string Limpar(string? valor) => (valor ?? "").Trim();
}

public sealed record PerfilPessoal(string UsuarioId, string Nome, string? Email, bool TemPerfil, bool TemCurriculo,
    EditarPerfilForm Perfil);
