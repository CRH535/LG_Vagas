# Compartilhamento e publicação

Compartilhe somente o código versionado. Não inclua `.env`, cookies de teste, App_Data, bancos SQLite, bin, obj ou output. Compartilhe `.env.example` como modelo sem credenciais; o destinatário deve preencher seu próprio `.env`.

As configurações necessárias estão em [SUPABASE-SETUP.md](SUPABASE-SETUP.md). A aplicação usa Supabase Auth e o schema public existente. Ela não cria tabelas automaticamente e não utiliza o antigo bootstrap de ASP.NET Identity.

As duas novas migrações foram testadas e aplicadas no projeto identificado no relatório. Outro ambiente precisa de inspeção e aplicação controlada das migrações; não suponha que seu esquema seja idêntico.

PDFs privados ficam em PostgreSQL (bytea), protegidos por titular. Os buckets Storage existentes não foram removidos nem substituídos.

Antes de publicar, configure HTTPS, domínio/Redirect URLs do Auth, SMTP, política de senha, backup e chaveiro persistente. Consulte as evidências e pendências em [RELATORIO_INTEGRACAO_SUPABASE.md](../../RELATORIO_INTEGRACAO_SUPABASE.md).
