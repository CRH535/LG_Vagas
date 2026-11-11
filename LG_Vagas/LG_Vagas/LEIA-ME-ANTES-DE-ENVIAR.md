# LG Vagas — pacote de compartilhamento

Este ZIP foi limpo para compartilhamento entre desenvolvedores. Contém projeto ASP.NET Core MVC .NET 10, código, vistas, CSS, JavaScript e imagens do próprio site.

## Removido do pacote
- Diretório `.git` inteiro e histórico do Git;
- `bin`, `obj` e chaves temporárias de ferramentas;
- Arquivos de banco local, backups e possíveis segredos da máquina;
- Nenhum usuário/cadastro do Supabase é exportado.

## Como iniciar
1. Instale o SDK .NET 10.
2. Abra `SUPABASE-SETUP.md`.
3. Configure **em segredo no ambiente** a conexão `ConnectionStrings__SupabasePostgres` do Supabase da equipe.
4. Execute `dotnet restore`, `dotnet build` e `dotnet run`.
5. Valide criação das tabelas e os fluxos do site no banco de destino.

**Importante:** o pacote está preparado para Supabase PostgreSQL, porém não foi executado contra o projeto Supabase dos destinatários. Antes de publicar, testem as funções de admin, vagas, currículos e permissões. Os currículos são armazenados no próprio PostgreSQL (`bytea`), não no Supabase Storage.
