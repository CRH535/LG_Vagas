# Recuperação e comparação do legado

Os arquivos restantes desta pasta são material de recuperação e auditoria; não são migrações automáticas.

- A remoção de `public.usuarios`, `public.informacoes_usuarios` e `public.vagas` foi aprovada e aplicada. O arquivo foi movido para [`../migrations/20261112023241_remove_empty_legacy_tables.sql`](../migrations/20261112023241_remove_empty_legacy_tables.sql), com a versão real registrada pelo Supabase.
- `restore_empty_legacy.sql`: recuperação do trio vazio a partir do catálogo real. Não sobrepõe tabelas existentes e não contém credenciais Auth.
- `legacy-column-map.csv`: comparação das 32 colunas do legado com o modelo atual.

Não reaplicar a migração já registrada. A restauração do legado é uma operação de recuperação separada; não é feita automaticamente. Não reescrever as migrações históricas nem usar CASCADE para contornar dependências.

Ensaio local: com o cluster isolado em `127.0.0.1:55439` iniciado, executar `node tests/supabase/test-legacy-cleanup.cjs` na raiz do repositório. O script lê o caminho do backup em `output/cleanup-audit/backup-path.txt`, verifica hashes, cria uma nova base local, testa guardas, remoção, aplicação e restauração. Nunca aceita conexão remota. O backup específico precisa estar presente; nenhum segredo de produção é necessário.

Veja [a auditoria completa](../../AUDITORIA_LIMPEZA_BANCO.md).
