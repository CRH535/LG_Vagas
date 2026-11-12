using Microsoft.EntityFrameworkCore;
namespace LG_Vagas.Data;
// Soft deletion preserves existing records and relationships. The request owns the transaction.
public static class PortalDeletionService
{
    public static async Task<bool> ExcluirVagaAsync(PortalDbContext db, Guid id)
        => await db.Vagas.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ExcluidaEmUtc, DateTime.UtcNow).SetProperty(x => x.Status, x => x.Status == "published" ? "paused" : x.Status)) > 0;
    public static async Task<bool> ExcluirServicoAsync(PortalDbContext db, Guid id)
        => await db.Servicos.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ExcluidoEmUtc, DateTime.UtcNow).SetProperty(x => x.Status, x => x.Status == "published" ? "paused" : x.Status)) > 0;
    public static Task<(int Vagas, int Servicos)> ExcluirExemplosAsync(PortalDbContext db) => Task.FromResult((0, 0));
}
