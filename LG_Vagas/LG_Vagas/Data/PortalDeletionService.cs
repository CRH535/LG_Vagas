using LG_Vagas.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Data;

public static class PortalDeletionService
{
    public static async Task<bool> ExcluirVagaAsync(PortalDbContext db, int id)
    {
        var vaga = await db.Vagas.FindAsync(id);
        if (vaga is null) return false;
        await using var transacao = await db.Database.BeginTransactionAsync();
        await db.Candidaturas.Where(x => x.VagaId == id).ExecuteDeleteAsync();
        await db.VagasSalvas.Where(x => x.VagaId == id).ExecuteDeleteAsync();
        db.Vagas.Remove(vaga);
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
        return true;
    }

    public static async Task<bool> ExcluirServicoAsync(PortalDbContext db, int id)
    {
        var servico = await db.Servicos.FindAsync(id);
        if (servico is null) return false;
        await using var transacao = await db.Database.BeginTransactionAsync();
        await db.SolicitacoesServicos.Where(x => x.ServicoId == id).ExecuteDeleteAsync();
        db.Servicos.Remove(servico);
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
        return true;
    }

    // Exclusão em lote restrita a anúncios sinalizados como demonstração.
    // Apaga também as referências dependentes, sem modificar vagas/serviços reais.
    public static async Task<(int Vagas, int Servicos)> ExcluirExemplosAsync(PortalDbContext db)
    {
        await using var transacao = await db.Database.BeginTransactionAsync();
        var vagasDeExemplo = await db.Vagas.Where(x => x.Demonstracao).Select(x => x.Id).ToListAsync();
        var servicosDeExemplo = await db.Servicos.Where(x => x.Demonstracao).Select(x => x.Id).ToListAsync();

        await db.Candidaturas.Where(x => vagasDeExemplo.Contains(x.VagaId)).ExecuteDeleteAsync();
        await db.VagasSalvas.Where(x => vagasDeExemplo.Contains(x.VagaId)).ExecuteDeleteAsync();
        await db.SolicitacoesServicos.Where(x => servicosDeExemplo.Contains(x.ServicoId)).ExecuteDeleteAsync();

        var vagasExcluidas = await db.Vagas.Where(x => x.Demonstracao).ExecuteDeleteAsync();
        var servicosExcluidos = await db.Servicos.Where(x => x.Demonstracao).ExecuteDeleteAsync();
        await transacao.CommitAsync();
        return (vagasExcluidas, servicosExcluidos);
    }

    // Exclusão dos registros ligados a uma conta. Usada após exclusão pelo Identity.
    // Identity e Portal usam contextos/bancos separados nesta configuração local; não há transação distribuída.
    public static async Task ExcluirDadosUsuarioAsync(PortalDbContext db, string userId)
    {
        await using var transacao = await db.Database.BeginTransactionAsync();
        var vagas = await db.Vagas.Where(x => x.AutorId == userId).Select(x => x.Id).ToListAsync();
        var servicos = await db.Servicos.Where(x => x.AutorId == userId).Select(x => x.Id).ToListAsync();
        await db.Candidaturas.Where(x => x.CandidatoId == userId || vagas.Contains(x.VagaId)).ExecuteDeleteAsync();
        await db.VagasSalvas.Where(x => x.UsuarioId == userId || vagas.Contains(x.VagaId)).ExecuteDeleteAsync();
        await db.SolicitacoesServicos.Where(x => x.SolicitanteId == userId || servicos.Contains(x.ServicoId)).ExecuteDeleteAsync();
        await db.Vagas.Where(x => x.AutorId == userId).ExecuteDeleteAsync();
        await db.Servicos.Where(x => x.AutorId == userId).ExecuteDeleteAsync();
        await db.Perfis.Where(x => x.UsuarioId == userId).ExecuteDeleteAsync();
        await db.Curriculos.Where(x => x.UsuarioId == userId).ExecuteDeleteAsync();
        await db.Permissoes.Where(x => x.UsuarioId == userId).ExecuteDeleteAsync();
        await transacao.CommitAsync();
    }
}
