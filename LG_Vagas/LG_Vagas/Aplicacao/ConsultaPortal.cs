using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LG_Vagas.Aplicacao;

public sealed class ConsultaPortal(PortalDbContext db, ConsultaVagas vagas, SupabaseAccounts accounts)
{
    private IQueryable<Servico> ServicosPublicados() =>
        db.Servicos.AsNoTracking().Where(servico => servico.Status == "published");

    public async Task<PortalHomeViewModel> ResumoAsync(ClaimsPrincipal usuario, CancellationToken ct)
    {
        var conta = await accounts.GetUserAsync(usuario);
        var vagasPublicadas = vagas.Publicadas();
        var servicos = ServicosPublicados();
        var profissionais = db.Perfis.AsNoTracking().Where(perfil => perfil.Publico &&
            perfil.EstadoConta == "active" && perfil.ExcluidoEmUtc == null);
        return new PortalHomeViewModel
        {
            Nome = conta?.NomeCompleto ?? "Visitante",
            Vagas = await vagasPublicadas.OrderByDescending(vaga => vaga.CriadaEmUtc).Take(4).ToListAsync(ct),
            Servicos = await servicos.OrderByDescending(servico => servico.CriadoEmUtc).Take(3).ToListAsync(ct),
            TotalVagas = await vagasPublicadas.CountAsync(ct),
            TotalServicos = await servicos.CountAsync(ct),
            TotalProfissionais = await profissionais.CountAsync(ct),
            Profissionais = await profissionais.OrderByDescending(perfil => perfil.AtualizadoEmUtc != null)
                .ThenByDescending(perfil => perfil.AtualizadoEmUtc).ThenBy(perfil => perfil.UsuarioId).Take(3)
                .Select(perfil => new ProfissionalDestaque(perfil.UsuarioId, perfil.NomeCompleto,
                    perfil.TituloProfissional, perfil.Cidade)).ToListAsync(ct),
            MinhasCandidaturas = conta is null ? 0 : await db.Candidaturas.CountAsync(item => item.CandidatoId == conta.Id, ct)
        };
    }

    public async Task<VagaDetalhada?> VagaAsync(Guid id, string? usuarioId, CancellationToken ct)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, ct);
        if (vaga is null) return null;
        var jaCandidatou = usuarioId is not null &&
            await db.Candidaturas.AnyAsync(item => item.CandidatoId == usuarioId && item.VagaId == id, ct);
        var salva = usuarioId is not null &&
            await db.VagasSalvas.AnyAsync(item => item.UsuarioId == usuarioId && item.VagaId == id, ct);
        return new(vaga, jaCandidatou, salva);
    }

    public Task<List<Servico>> ListarServicosAsync(string? busca, string? categoria, CancellationToken ct)
    {
        var query = ServicosPublicados();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            query = query.Where(item => item.Titulo.Contains(termo) || item.Descricao.Contains(termo) ||
                item.Profissional.Contains(termo) ||
                (item.Cidade != null && item.Cidade.Contains(termo)));
        }
        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var filtro = categoria.Trim();
            query = query.Where(item => item.Categoria == filtro);
        }
        return query.OrderByDescending(item => item.CriadoEmUtc).Take(100).ToListAsync(ct);
    }

    public Task<Servico?> ServicoAsync(Guid id, CancellationToken ct) =>
        db.Servicos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, ct);

    public async Task<PerfilProfissional?> PortfolioAsync(string id, string? usuarioId, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out _)) return null;
        var perfil = await db.Perfis.AsNoTracking().FirstOrDefaultAsync(item => item.UsuarioId == id, ct);
        return perfil is not null && (perfil.Publico || perfil.UsuarioId == usuarioId) ? perfil : null;
    }
}

public sealed record VagaDetalhada(Vaga Vaga, bool JaCandidatou, bool Salva);
