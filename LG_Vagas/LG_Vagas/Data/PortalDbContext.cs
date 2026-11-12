using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Data;

// Contexto dos controllers do portal, sujeito a RLS dentro da transação da requisição.
public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : LGVagasDbContext(options)
{
}
