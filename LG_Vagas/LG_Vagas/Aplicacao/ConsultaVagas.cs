using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Aplicacao;

public sealed class ConsultaVagas(PortalDbContext db)
{
    internal IQueryable<Vaga> Publicadas() => db.Vagas.AsNoTracking().Where(vaga => vaga.Status == "published");

    public Task<List<Vaga>> ListarAsync(string? busca, string? modalidade, CancellationToken cancellationToken)
    {
        var query = Publicadas();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            query = query.Where(vaga => vaga.Titulo.Contains(termo) ||
                vaga.Empresa.Contains(termo) || vaga.Descricao.Contains(termo));
        }
        if (!string.IsNullOrWhiteSpace(modalidade))
        {
            var filtro = modalidade.Trim();
            query = query.Where(vaga => vaga.Modalidade == filtro);
        }

        return query.OrderByDescending(vaga => vaga.CriadaEmUtc).Take(100).ToListAsync(cancellationToken);
    }
}
