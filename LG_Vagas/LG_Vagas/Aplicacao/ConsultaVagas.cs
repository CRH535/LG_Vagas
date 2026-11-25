using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Aplicacao;

public sealed class ConsultaVagas(PortalDbContext db)
{
    internal IQueryable<Vaga> Publicadas() => db.Vagas.AsNoTracking().Where(vaga => vaga.Status == "published");

    public async Task<VagasViewModel> ListarAsync(VagaFiltros filtros, CancellationToken cancellationToken)
    {
        var publicadas = Publicadas();
        var query = publicadas;

        if (!string.IsNullOrWhiteSpace(filtros.Busca))
        {
            var termo = filtros.Busca.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            var padrao = $"%{termo}%";
            query = query.Where(vaga => EF.Functions.ILike(vaga.Titulo, padrao, @"\") ||
                EF.Functions.ILike(vaga.Empresa, padrao, @"\") || EF.Functions.ILike(vaga.Descricao, padrao, @"\") ||
                (vaga.Cidade != null && EF.Functions.ILike(vaga.Cidade, padrao, @"\")));
        }

        if (filtros.Modalidade?.Trim() is { Length: > 0 } modalidade)
            query = query.Where(vaga => vaga.Modalidade == modalidade);
        if (filtros.Area?.Trim() is { Length: > 0 } area)
            query = query.Where(vaga => vaga.Categoria.Trim() == area);
        if (filtros.Contrato?.Trim() is { Length: > 0 } contrato)
            query = query.Where(vaga => vaga.TipoContrato.Trim() == contrato);
        if (filtros.Experiencia?.Trim() is { Length: > 0 } experiencia)
            query = query.Where(vaga => vaga.NivelExperiencia != null && vaga.NivelExperiencia.Trim() == experiencia);

        query = filtros.Salario switch
        {
            "informado" => query.Where(vaga => vaga.FaixaSalarial != null && vaga.FaixaSalarial.Trim() != ""),
            "nao-informado" => query.Where(vaga => vaga.FaixaSalarial == null || vaga.FaixaSalarial.Trim() == ""),
            _ => query
        };
        var periodo = filtros.Data switch { "1" => 1, "7" => 7, "30" => 30, _ => 0 };
        if (periodo != 0)
        {
            var inicio = DateTime.UtcNow.AddDays(-periodo);
            query = query.Where(vaga => vaga.CriadaEmUtc >= inicio);
        }

        return new VagasViewModel
        {
            Filtros = filtros,
            Itens = await query.OrderByDescending(vaga => vaga.CriadaEmUtc).ThenBy(vaga => vaga.Id)
                .Take(100).ToListAsync(cancellationToken),
            Areas = await publicadas.Select(vaga => vaga.Categoria.Trim()).Where(area => area != "")
                .Distinct().OrderBy(area => area).ToListAsync(cancellationToken),
            Contratos = await publicadas.Select(vaga => vaga.TipoContrato.Trim()).Where(contrato => contrato != "")
                .Distinct().OrderBy(contrato => contrato).ToListAsync(cancellationToken),
            Experiencias = await publicadas.Where(vaga => vaga.NivelExperiencia != null)
                .Select(vaga => vaga.NivelExperiencia!.Trim()).Where(nivel => nivel != "")
                .Distinct().OrderBy(nivel => nivel).ToListAsync(cancellationToken)
        };
    }
}
