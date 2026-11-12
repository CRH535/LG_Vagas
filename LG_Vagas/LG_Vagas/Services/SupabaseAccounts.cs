using System.Security.Claims;
using LG_Vagas.Data;
using LG_Vagas.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LG_Vagas.Services;

// Names are resolved with the same transaction and RLS as the portal.
public sealed class SupabaseAccounts(PortalDbContext db)
{
    public string? GetUserId(ClaimsPrincipal principal) => principal.FindFirstValue(ClaimTypes.NameIdentifier);
    public Task<ApplicationUser?> GetUserAsync(ClaimsPrincipal principal) => Task.FromResult(principal.Identity?.IsAuthenticated == true
        ? new ApplicationUser { Id = GetUserId(principal)!, NomeCompleto = principal.FindFirstValue("full_name") ?? "", Email = principal.Identity.Name }
        : null);
    public async Task<Dictionary<string, ApplicationUser>> FindByIdsAsync(IEnumerable<string> ids)
    {
        var targets = ids.Where(id => Guid.TryParse(id, out _)).Distinct().ToArray();
        if (targets.Length == 0) return [];
        // Project only the fields displayed for another account. RLS still filters rows.
        return await db.Perfis.AsNoTracking().Where(profile => targets.Contains(profile.UsuarioId))
            .Select(profile => new ApplicationUser { Id = profile.UsuarioId, NomeCompleto = profile.NomeCompleto })
            .ToDictionaryAsync(user => user.Id);
    }

    public async Task<HashSet<string>> PendingDeletionIdsAsync(IEnumerable<string> ids)
    {
        var targets = ids.Select(Guid.Parse).Distinct().ToArray();
        if (targets.Length == 0) return [];
        // The same administrator-checked function is evaluated in one server round trip.
        var pending = await db.Database.SqlQueryRaw<Guid>("""
            select id as "Value" from public.profiles
            where id = any(@ids) and private.account_deletion_pending(id)
            """, new NpgsqlParameter<Guid[]>("ids", targets)).ToListAsync();
        return pending.Select(id => id.ToString()).ToHashSet();
    }
}
