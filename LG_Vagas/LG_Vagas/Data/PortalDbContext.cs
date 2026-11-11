using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Data;

// Contexto usado pelos controllers do portal. As tabelas ficam no mesmo Supabase do Identity.
public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : LGVagasDbContext(options)
{
}
