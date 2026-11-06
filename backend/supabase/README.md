# Migrações Supabase

As migrations em `migrations/` são aplicadas em ordem pela CLI oficial com `npm run migrate`. A migration inicial cria o domínio; `20261104001415_harden_permissions_and_indexes.sql` endurece RLS, grants, Storage, índices e transições de status; `20261104003446_secure_legacy_tables.sql` preserva e isola as tabelas vazias do protótipo anterior; as migrations seguintes eliminam avisos dos Advisors e corrigem o guard administrativo usado nas políticas públicas.

## Aplicação segura

1. Faça backup ou snapshot do banco e aplique primeiro em um projeto de homologação.
2. Confirme que a conexão aponta para o projeto LG Vagas; não aplique em outro projeto da conta.
3. Execute `npm run migrate:status`, faça `npx supabase db push --remote --dry-run` e só então execute `npm run migrate`.
4. Verifique Security Advisor, Performance Advisor e os fluxos de autenticação, vaga, candidatura, serviço, mensagem e upload.
5. A CLI registra cada arquivo em `supabase_migrations.schema_migrations`; uma migration já registrada não é reaplicada.

## Rollback

O arquivo correspondente em `rollbacks/` deve ser executado manualmente, dentro do SQL Editor ou por `psql`, somente após restaurar/confirmar um backup. O rollback da migration de hardening não apaga dados nem tabelas, mas restaura as permissões antigas e deliberadamente reduz a segurança. Depois dele, repare o histórico oficial com `supabase migration repair` apenas se a intenção for corrigir e reaplicar a migration; não edite a tabela de histórico manualmente.

Não foi usado rollback automático porque mudanças de segurança exigem decisão operacional explícita e uma janela de manutenção.
