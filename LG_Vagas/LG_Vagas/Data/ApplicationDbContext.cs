using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Data;

// Contexto usado pelo ASP.NET Core Identity. Compartilha o modelo PostgreSQL completo.
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : LGVagasDbContext(options)
{
}
