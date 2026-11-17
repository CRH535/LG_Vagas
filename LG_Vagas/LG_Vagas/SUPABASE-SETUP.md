# LG Vagas — Supabase

A branch `db` usa ASP.NET Core MVC/Razor .NET 10, EF Core/Npgsql e as tabelas existentes do schema `public`. Contas e senhas pertencem ao **Supabase Auth**. O servidor não cria tabelas ao iniciar e não carrega anúncios de demonstração.

O projeto verificado é **LG_Vagas**, referência `xvkowermbihkqslcgwzo`, PostgreSQL 17. Após auditoria, backup testado e aprovação explícita, as tabelas vazias legadas `usuarios`, `informacoes_usuarios` e `vagas` foram removidas com `RESTRICT`. O esquema atual tem 21 tabelas públicas e uma privada. Auth, perfis e demais dados existentes foram preservados.

## Configuração local

URL, chave publicável e conexão restrita são lidas **exclusivamente do `.env`**. Copie `.env.example` para `.env` na raiz do repositório e preencha as três credenciais antes de executar. Veja [onde obter cada valor](../../README.md#onde-pegar-cada-valor-do-env). Nada disso deve ser copiado para arquivos versionados.

```powershell
dotnet restore .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --locked-mode
dotnet run --project .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --launch-profile https
```

Abra https://localhost:7023. Para o endereço HTTP usado nos testes:

```powershell
dotnet run --project .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --no-launch-profile -- --environment Development --urls http://localhost:5087
```

Para outro computador, copie [`.env.example`](../../.env.example) para `.env` na raiz do repositório e preencha os dados do mesmo projeto Supabase. O aplicativo carrega esse arquivo automaticamente. Também aceita um `.env` ao lado do `.csproj` (ou na pasta da aplicação publicada), que tem preferência sobre o da raiz. Não procura arquivos em outros diretórios ancestrais.

O `.env` é obrigatório, e as três credenciais precisam estar presentes e preenchidas nele. User Secrets, `appsettings`, variáveis do processo e argumentos não fornecem nem substituem essas credenciais. Reinicie o site depois de editar. O perfil de execução `https` seleciona `Development`; `ASPNETCORE_ENVIRONMENT` não deve ser definido no `.env`, pois o ambiente do host é selecionado antes da leitura do arquivo.

Use as seguintes chaves no `.env`:

- `Supabase__Url`: URL HTTPS do projeto.
- `Supabase__PublishableKey`: chave `sb_publishable_...`.
- `ConnectionStrings__SupabasePostgres`: login restrito `lgvagas_runtime.<referência>` pelo session pooler, porta 5432.
- `Storage__DataDirectory`: volume privado persistente para o chaveiro de proteção dos cookies.

O `.env` é ignorado pelo Git e não acompanha o artefato publicado. Na hospedagem, crie-o separadamente ao lado de `LG_Vagas.dll`, com acesso restrito à identidade do site e aos administradores responsáveis. Nunca o copie para `wwwroot`. Para executar localmente, siga os comandos do [README](../../README.md#configurar-outro-computador-com-env).

No [painel Auth → URL Configuration](https://supabase.com/dashboard/project/xvkowermbihkqslcgwzo/auth/url-configuration), salve **Site URL** como `http://localhost:5087/Account/Login` para este ambiente local. Em **Redirect URLs**, autorize `http://localhost:5087/**`, `https://localhost:7023/**` e `http://localhost:5165/**`. Cada bloco tem seu próprio botão de salvar. Em produção, use o domínio HTTPS definitivo e os caminhos exatos necessários, conforme a [documentação oficial](https://supabase.com/docs/guides/auth/redirect-urls).

O aplicativo envia o endereço de `/Account/Login` no cadastro. Após confirmar o e-mail, entre com e-mail e senha. Um link já utilizado pode retornar `otp_expired` mesmo com a conta já confirmada; isso deve ser conferido pelo login ou pelo estado da conta, sem presumir confirmação a partir da mensagem. Não reenvie links nem exponha tokens no chat. A página de retorno apresenta mensagens fixas e remove fragmentos de autenticação da URL; ela não concede sessão a partir desses parâmetros.

A senha do banco é exclusiva do servidor. O navegador não recebe conexão PostgreSQL, chave administrativa, access token ou refresh token em JavaScript. Os tokens ficam no cookie criptografado e HttpOnly, com Secure em produção, SameSite=Lax e duração máxima de oito horas.

O `.env` contém credenciais em texto e deve permanecer privado e fora do Git. No Windows, as chaves de Data Protection são protegidas por DPAPI; em outras plataformas, proteja o volume/chaveiro com o mecanismo da hospedagem.

## TLS e credencial do backend

Use `SSL Mode=VerifyFull;Root Certificate=<caminho da CA>`. O repositório inclui a CA pública em `certs/supabase-ca.crt`, utilizada pelo `.env.example`. Caminhos relativos de certificado são resolvidos a partir da pasta do `.env` carregado. Esse certificado não contém credenciais. Se o projeto usar outra CA, obtenha o certificado correspondente no painel do Supabase.

CA obtida do [download oficial](https://supabase-downloads.s3-ap-southeast-1.amazonaws.com/prod/ssl/prod-ca-2021.crt), SHA-256 `700723581420dd1ac98fd7e9ac529f0ef210eadcaf87fc868a3ad7d114c2f3b7`. Veja a [documentação de TLS](https://supabase.com/docs/guides/platform/ssl-enforcement).

A role `lgvagas_runtime` não é proprietária de tabelas, não herda privilégios automaticamente e não possui SUPERUSER/BYPASSRLS. A aplicação seleciona `anon` ou `authenticated` **dentro da transação da requisição**, na mesma conexão de todos os comandos EF. A identidade vem de um token previamente validado pelo Supabase Auth. COMMIT/ROLLBACK removem o contexto antes da reutilização da conexão.

A migração cria a role como NOLOGIN. O provisionamento da senha é uma operação administrativa separada e fica no gerenciador de segredos; não coloque senhas ou verificadores SCRAM nos arquivos SQL versionados. Nesta execução, essa credencial já foi provisionada e testada.

## Migrações

O diretório `supabase/migrations` contém cinco migrações históricas recuperadas do banco e cinco da integração/ciclo de contas/limpeza, já aplicadas neste projeto:

- `20261111234424_integrate_mvc_existing_schema.sql`
- `20261111235610_preserve_participant_history.sql`
- `20261112013843_account_lifecycle.sql`
- `20261112014113_account_lifecycle_rpc_boundaries.sql`
- `20261112023241_remove_empty_legacy_tables.sql`

Não reaplique manualmente migrações já registradas. Os cinco arquivos históricos reproduzem o histórico existente; a instalação de uma base totalmente nova também precisa das dependências Auth/Storage e do legado anterior a esse histórico. O fixture de testes oferece substitutos mínimos dessas dependências apenas para validação local.

Mudanças futuras devem ser incrementais, testadas em banco isolado e aplicadas por uma conexão de manutenção. O login do site não tem permissão de DDL.

## Ciclo administrativo de contas

Em `/Admin/Usuarios`, administradores podem desativar, reativar e excluir permanentemente contas comuns. A reativação preserva os mesmos UUID, perfil e permissões. Anúncios retirados de circulação permanecem assim. A desativação usa `profiles.account_status`/`deleted_at`; não cria um banimento no Auth e não remove aprovações anteriores.

A exclusão permanente exige `EXCLUIR`, antifalsificação e sessão administrativa válida. O backend chama a Edge Function `delete-account`, publicada no projeto. Ela valida o token com Auth e usa RPCs que verificam o papel administrativo no banco. As credenciais privilegiadas ficam no ambiente privado da Edge Function; nenhuma chave secreta adicional é necessária no MVC ou navegador.

O coordenador `private.account_deletions` guarda UUID, administrador, lease e conclusão para impedir operações simultâneas e permitir retomada. Não guarda cópia do perfil. Após o início, a conta não pode ser reativada. Arquivos próprios são removidos pela API Storage; em seguida, Auth Admin exclui a identidade. Um trigger do perfil limpa os relacionamentos dentro da mesma transação da exclusão Auth. Falhas relacionais revertem essa transação. Arquivos já removidos não são repostos: uma falha mantém a conta bloqueada e a operação retomável, sem indicar sucesso.

A política bloqueia exclusões que afetem candidaturas recebidas, atendimentos, avaliações, mensagens ou outros registros compartilhados de terceiros. Não altera FKs para forçar a remoção. Dados próprios e seus dependentes permitidos são removidos; registros independentes de terceiros permanecem. Veja [o relatório do ciclo de contas](../../RELATORIO_CICLO_CONTAS.md).

`verify_jwt=false` desta função transfere a autenticação para seu handler: **não** torna a operação anônima. Chamadas sem token, sem confirmação ou sem administração são negadas. As RPCs públicas são `SECURITY INVOKER`; os auxiliares privilegiados ficam no schema privado, com `search_path` fixo e autorização explícita.

## Contas, publicação e privacidade

A conta confirmada fornecida pelo usuário foi configurada como administradora inicial. Testes remotos opt-in leem `IntegrationTest__Email` e `IntegrationTest__Password` do `.env` privado. O script de ciclo de contas também utiliza `AuditTest__Candidate__Email` e `AuditTest__Candidate__Password`, da conta de teste autorizada. Essas credenciais não estão no repositório nem no relatório.

Outros usuários começam sem permissão de publicação. Eles enviam solicitações em `/Portal/SolicitarPermissao`; a administração decide em `/Admin`. Aprovação para vaga e para serviço são independentes. A semântica de “empregador” é preservada por essa aprovação protegida no banco. O booleano do protótipo foi retirado com a tabela legada vazia; não houve perda de permissões atuais.

A administração inicial só pode ser atribuída por um operador de banco confiável, para uma conta já confirmada. O cadastro, o frontend e os metadados editáveis do Supabase não concedem esse papel. Não há bootstrap automático com senha fixa.

Perfis novos começam privados. Experiências, formação, competências, certificações e projetos usam arrays JSONB validados de textos; cada linha do formulário representa uma entrada. Requisitos de vagas usam o `text[]` já existente. O e-mail de autenticação não é replicado em perfis públicos.

PDFs privados ficam em `public.resumes`, como bytea, com limite de 2 MiB e RLS por titular. Não são anexados automaticamente às candidaturas. Os buckets Storage previamente existentes foram preservados.

Retirar vagas/serviços de circulação e desativar contas preserva os registros. Candidatos e clientes conservam seus históricos de vagas/serviços pausados ou retirados, sem liberar essas informações para visitantes.

## Verificação

```powershell
# PostgreSQL isolado em loopback, já iniciado na porta indicada:
.\tests\supabase\Restore-LocalFixture.ps1 -Port 55439
# Consulta sem alteração de dados usando a configuração real:
dotnet run --project .\tests\LG_Vagas.SupabaseTests -c Release -- --probe
# Login, refresh e logout da conta de validação autorizada:
dotnet run --project .\tests\LG_Vagas.SupabaseTests -c Release -- --auth
```

O primeiro comando cria uma base nova em PostgreSQL local, restaura o esquema histórico e aplica todas as migrações; não use o fixture contra Supabase remoto. As 49 verificações EF/RLS rodam em transação e fazem rollback dos dados. A base de teste é mantida para inspeção.

O servidor PostgreSQL local de testes foi encerrado ao final. Nesta máquina, o caminho do cluster preservado está em `output/pg-test-path.txt`. Para reabri-lo, com os binários PostgreSQL disponíveis no PATH:

```powershell
$testDataPath = (Get-Content .\output\pg-test-path.txt -Raw).Trim()
pg_ctl -D $testDataPath -l (Join-Path $testDataPath 'server.log') -o '-p 55439 -h 127.0.0.1' -w start
```

`tests/supabase/remote-rls.sql` testa o PostgreSQL hospedado com usuários e sessões sintéticos dentro de uma transação revertida. Não substitui o teste real de cadastro/login.

`tests/supabase/live-smoke.cjs` é opt-in e usa apenas a conta de teste autorizada configurada no `.env`. Os scripts `.cjs` usam o leitor dotenv nativo do Node.js e requerem Node.js 22.16 ou superior. O modo `write` é para uma conta candidata: guarda o perfil original, grava dados temporários e mantém cookies no arquivo privado e ignorado `output/live-smoke-state.json` até `restore-logout`. Não execute `write` na conta promovida a administradora; use `admin` para verificar as telas e diagnósticos sem alterar dados de negócio.

## Antes de publicação

Defina o domínio real no Supabase Auth (Site URL e Redirect URLs), HTTPS, SMTP e proteção/backup do chaveiro. Revise a política de senha também no painel Auth, para que a Data API de autenticação aplique os mesmos requisitos da aplicação. O advisor apontou proteção contra senhas vazadas desativada; essa função exige [Pro ou superior](https://supabase.com/docs/guides/auth/password-security#password-strength-and-leaked-password-protection). Nenhuma assinatura foi alterada.

Os bancos SQLite antigos permanecem intocados: não possuem usuários, perfis ou candidaturas; contêm apenas três vagas e três serviços marcados como demonstração. Esses exemplos não foram importados.

Consulte [RELATORIO_INTEGRACAO_SUPABASE.md](../../RELATORIO_INTEGRACAO_SUPABASE.md) para a distinção entre testes locais, testes remotos e pendências.
