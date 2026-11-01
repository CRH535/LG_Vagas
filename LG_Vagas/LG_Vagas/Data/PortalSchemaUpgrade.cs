using System.Data;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Data;

// Atualização não destrutiva do banco SQLite criado pela V2 com EnsureCreated.
// Novos bancos são criados pelo EF; instalações anteriores recebem só colunas/tabelas ausentes.
public static class PortalSchemaUpgrade
{
    public static async Task ApplyAsync(PortalDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            foreach (var (table, column) in new[] { ("Vagas", "Ativa"), ("Servicos", "Ativo") })
            {
                using var pragma = connection.CreateCommand();
                pragma.CommandText = $"PRAGMA table_info(\"{table}\")";
                using var reader = await pragma.ExecuteReaderAsync();
                var present = false;
                while (await reader.ReadAsync())
                    if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) present = true;
                await reader.CloseAsync();
                if (!present)
                    await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" INTEGER NOT NULL DEFAULT 1");
            }
            // Compatibilidade com a V2: EnsureCreated não adiciona tabelas em bancos existentes.
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "Permissoes" (
                  "Id" INTEGER NOT NULL CONSTRAINT "PK_Permissoes" PRIMARY KEY AUTOINCREMENT,
                  "UsuarioId" TEXT NOT NULL, "Tipo" TEXT NOT NULL, "Status" TEXT NOT NULL,
                  "Justificativa" TEXT NULL, "Observacao" TEXT NULL,
                  "CriadaEmUtc" TEXT NOT NULL, "AvaliadaEmUtc" TEXT NULL, "AvaliadorId" TEXT NULL
                );
                """);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_Permissoes_UsuarioId_Tipo" ON "Permissoes" ("UsuarioId", "Tipo");
                """);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "SolicitacoesServicos" (
                  "Id" INTEGER NOT NULL CONSTRAINT "PK_SolicitacoesServicos" PRIMARY KEY AUTOINCREMENT,
                  "ServicoId" INTEGER NOT NULL, "SolicitanteId" TEXT NOT NULL,
                  "Mensagem" TEXT NOT NULL, "Status" TEXT NOT NULL, "CriadaEmUtc" TEXT NOT NULL,
                  CONSTRAINT "FK_SolicitacoesServicos_Servicos_ServicoId" FOREIGN KEY ("ServicoId") REFERENCES "Servicos" ("Id") ON DELETE CASCADE
                );
                """);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_SolicitacoesServicos_ServicoId_SolicitanteId"
                ON "SolicitacoesServicos" ("ServicoId", "SolicitanteId");
                """);
        }
        finally { await connection.CloseAsync(); }
    }
}
