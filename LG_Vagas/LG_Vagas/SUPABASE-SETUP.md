# LG Vagas — Supabase como banco principal

O projeto foi configurado para usar **PostgreSQL do Supabase** como banco único da aplicação. O ASP.NET Core Identity (contas, senhas com hash, papéis e tokens) e os dados do portal (vagas, serviços, candidaturas, perfis, permissões, solicitações e currículos) usam a mesma conexão PostgreSQL, no schema `lgvagas`.

## 1. Configurar a conexão

No painel Supabase, abra **Project Settings → Database → Connection string** e copie a URI/connection string PostgreSQL. Prefira a conexão indicada para seu ambiente (direct ou session pooler). O usuário precisa ter permissão para criar o schema `lgvagas` e suas tabelas.

Configure a variável de ambiente no computador/servidor onde o site vai rodar:

- Windows PowerShell (sessão atual):

```powershell
$env:ConnectionStrings__SupabasePostgres = "Host=...;Port=5432;Database=postgres;Username=postgres;Password=<SENHA_DO_BANCO_DE_CADA_PESSOA>;SSL Mode=Require"
```

- Linux/macOS:

```bash
export ConnectionStrings__SupabasePostgres='Host=...;Port=5432;Database=postgres;Username=postgres;Password=<SENHA_DO_BANCO_DE_CADA_PESSOA>;SSL Mode=Require'
```

Não coloque a senha no `appsettings.json`, no GitHub, em JavaScript ou no navegador. Não use a `service_role` key no frontend. A aplicação usa a conexão PostgreSQL do servidor; não precisa expor chave Supabase ao navegador.

## 2. Inicialização

Com a variável configurada, execute o projeto normalmente (`dotnet restore` e `dotnet run`). Na primeira inicialização, a aplicação:

1. conecta ao PostgreSQL Supabase;
2. cria o schema `lgvagas` se ainda não existir;
3. verifica apenas o schema `lgvagas` e cria todas as tabelas Identity + portal se estiver vazio;
4. provisiona o administrador inicial somente se as configurações de bootstrap forem fornecidas.

A conta administradora pode ser configurada por variáveis de ambiente `AdminBootstrap__Email` e `AdminBootstrap__Password`. Use senha forte e guarde-a fora do repositório.

## 3. Dados e arquivos

Os dados transacionais do site ficam no PostgreSQL Supabase. O PDF do currículo continua armazenado como `bytea` na tabela de currículos, dentro do banco, protegido pelas rotas autenticadas existentes. Esta versão **não cria nem configura um bucket Supabase Storage**.

## 4. Importante antes de produção

- Faça backup do banco antes de publicar.
- O banco SQLite anterior não é migrado automaticamente. Se ele já contém usuários/vagas, é necessário fazer uma migração de dados separada; não apague os arquivos antigos até validar a importação.
- A criação inicial usa `IRelationalDatabaseCreator.CreateTablesAsync` quando o schema `lgvagas` está vazio, pois `EnsureCreated` detectaria outras tabelas internas do Supabase e poderia ignorar a criação. Para futuras alterações de modelo em produção, crie e aplique migrations EF Core versionadas; `EnsureCreated` não atualiza tabelas já existentes.
- Configure HTTPS, variáveis secretas no provedor de hospedagem e política de backup/restore.
- A conexão real só pode ser validada depois que a connection string do seu projeto Supabase for configurada no ambiente de execução.

## 5. Entrega para outra equipe

Este pacote contém **somente o código-fonte**. Não contém usuários, registros de vagas, dados do banco, credenciais ou arquivos locais de Git.
Cada pessoa configura `ConnectionStrings__SupabasePostgres` no próprio ambiente para usar **seu** projeto Supabase.
Não copie credenciais reais para arquivos `appsettings*.json` nem compartilhe a variável de ambiente.
O projeto usa ASP.NET Identity no PostgreSQL do Supabase; não usa o serviço Supabase Auth nem Supabase Storage.
