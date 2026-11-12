# Integração LG Vagas com Supabase

Data: 11/11/2026. Branch: `db`, baseada em `origin/db` (`72f09ab`). Alterações mantidas no working tree; nenhum commit, push, merge ou deploy foi realizado.

## A. Análise inicial

- O checkout começou limpo em `audit/segunda-auditoria-linkedin`. A branch `db` estava no remoto, foi buscada e aberta preservando a branch anterior e os arquivos locais ignorados.
- Stack da branch solicitada: ASP.NET Core MVC/Razor .NET 10, C#, EF Core, Npgsql, Bootstrap e JavaScript. A branch já tinha controllers de contas, portal e administração, portfólio, upload PDF e formulários funcionais.
- A implementação inicial pretendia criar um segundo modelo no schema `lgvagas`, com ASP.NET Identity e criação automática de tabelas na inicialização. Isso não correspondia ao banco encontrado; esse schema não tinha tabelas e a conexão não estava configurada.
- Pelo MCP autenticado, foram encontrados os projetos LG_Vagas e bovitrack. Todas as mudanças desta execução foram direcionadas exclusivamente ao **LG_Vagas**, referência **`xvkowermbihkqslcgwzo`**, região us-east-2, PostgreSQL **17.11**.
- O banco tinha 23 tabelas públicas, cinco migrações registradas e um modelo ligado a Supabase Auth: `profiles`, `companies`, `jobs`, `applications`, permissões, serviços e outros módulos. Tabelas, colunas, FKs, constraints, índices, triggers, grants, funções e políticas foram inspecionados. A estrutura não foi recriada.
- O MCP indicava ausência de linhas nas tabelas públicas, e `auth.users` tinha contagem exata zero. Não havia hashes de usuários remotos para migrar. As três tabelas legadas estavam protegidas e explicitamente marcadas como legado.
- Os SQLite locais foram inspecionados somente em modo read-only: zero usuários, perfis, currículos, permissões ou candidaturas; três vagas e três serviços, todos com `Demonstracao=1`. Seus arquivos foram preservados e os exemplos não foram importados.
- Graphify foi usado para mapear código e dependências, complementado pela leitura dos controllers/modelos e pelo histórico Git. A documentação oficial atual do Supabase e o changelog foram consultados antes da implementação.

## B. Implementação

Foi preservado o MVC, os controllers do portal, as vistas Razor e o visual. A incompatibilidade foi resolvida usando o modelo remoto existente, Supabase Auth para contas e EF Core para os dados transacionais. Os identificadores foram adaptados aos UUIDs existentes; URLs de vagas/serviços/candidaturas agora usam UUID.

Arquivos novos de execução/configuração:

- `.gitignore` e `.env.example`.
- `LG_Vagas/LG_Vagas/Services/SupabaseAuth.cs`: cadastro, login, consulta autenticada do usuário, renovação, logout, troca de senha, cookies e revalidação do papel no banco.
- `LG_Vagas/LG_Vagas/Services/SupabaseAccounts.cs`: resolução de nomes/identidades sob RLS, preservando o uso pelos controllers.
- `LG_Vagas/LG_Vagas/Data/SupabaseRequestTransaction.cs`: contexto de identidade e role limitado à mesma transação/conexão usada pelo EF.
- `LG_Vagas/LG_Vagas/Data/PortalStatus.cs`: conversão e validação de transições entre estados da interface e do banco.
- `LG_Vagas/LG_Vagas/Models/Portal/Empresa.cs`: associação ao empregador e às vagas no modelo de empresas existente.
- `tests/LG_Vagas.SupabaseTests/{LG_Vagas.SupabaseTests.csproj,Program.cs,packages.lock.json}`.
- `tests/supabase/{fixture.sql,Restore-LocalFixture.ps1,remote-rls.sql,live-smoke.cjs}`.
- Sete arquivos em `supabase/migrations`: cinco exportações históricas e duas migrações novas.
- Este relatório. Os resultados e screenshots de diagnóstico ficam em `output/`, ignorado pelo Git.

Arquivos modificados, agrupados por função:

- Inicialização: `Program.cs`, `appsettings.json`.
- Autenticação/administração: `Controllers/AccountController.cs`, `AdminAcessoController.cs`, `AdminController.cs`.
- Portal: `Controllers/PortalController.cs`, `PortalController.Gestao.cs`, `PortalController.Portfolio.cs`.
- Dados: `Data/LGVagasDbContext.cs`, `PortalDbContext.cs`, `ApplicationDbContext.cs`, `PortalDeletionService.cs`.
- Modelos: `Models/Portal/Vaga.cs`, `Servico.cs`, `Candidatura.cs`, `Gestao.cs`, `PerfilProfissional.cs`, `PortalForms.cs`.
- Vistas: `Views/Admin/Usuarios.cshtml`, `Views/Home/Privacy.cshtml`, `Views/Portal/Candidaturas.cshtml`, `GerenciarVaga.cshtml`, `MeusAnuncios.cshtml`, `MinhasSolicitacoes.cshtml`, `Perfil.cshtml`, `Portfolio.cshtml`, `Servico.cshtml`.
- Estado de envio: `wwwroot/js/site.js`.
- Documentação: `README.md`, `SUPABASE-SETUP.md`, `LEIA-ME-ANTES-DE-ENVIAR.md`.

Fluxos com persistência real:

- `/Account/Register`, `/Account/Login`, `/Account/Logout`, `/Account/MinhaConta`, `/Account/TrocarSenha` usam Supabase Auth e sessões protegidas.
- `/Portal/Perfil` e `/Portal/Portfolio/{id}` usam `profiles`; certificações foram incluídas no formulário. Experiências, formação, competências, certificações e projetos são arrays JSONB de textos, com validação SQL e limites no formulário.
- Listagem, detalhes, publicação, edição, pausa/reativação e retirada de vagas usam `jobs` e `companies`. A empresa é vinculada ao autor e o banco valida esse vínculo.
- Candidaturas, histórico, consulta pelo empregador, atualização de status e cancelamento pelo candidato usam `applications`. A unicidade `(job_id,candidate_id)` impede duplicação inclusive sob concorrência.
- Vagas salvas usam a chave composta de `saved_jobs`.
- Serviços, publicação/edição/moderação e solicitações usam `services` e `service_requests`, com validação do prestador correto e de transições de status.
- PDFs usam `resumes`, com upload validado, conteúdo bytea privado e download exclusivo do titular.
- Solicitação e aprovação de publicação usam `access_requests`. Vagas e serviços têm permissões independentes.
- Históricos permanecem disponíveis aos participantes quando anúncios são pausados ou retirados. Retirada de circulação e desativação preservam registros e relacionamentos.
- As telas tratam envios em andamento; erros de dados/conexão não são convertidos em mensagens de sucesso. O servidor confirma COMMIT antes de enviar o resultado MVC.

`ApplicationDbContext`, `AdminBootstrap` e o seed antigo permanecem como fontes legadas; não são registrados/executados pelo programa atual. Não existem criação de tabelas, conta fixa ou inserção de exemplos na inicialização.

## C. Banco de dados

Tabelas usadas pelo fluxo atual: `profiles`, `companies`, `jobs`, `applications`, `saved_jobs`, `access_requests`, `services`, `service_requests`, `resumes`; o trigger existente de cadastro também cria `user_preferences`.

Relacionamentos confirmados e preservados:

- `profiles.id → auth.users.id`.
- `companies.owner_id → profiles.id`; `jobs.company_id → companies.id`; `jobs.author_id → profiles.id`.
- `applications.job_id → jobs.id`; `applications.candidate_id → profiles.id`.
- `saved_jobs → profiles/jobs`; `access_requests.user_id/reviewed_by → profiles`.
- `services.provider_id → profiles`; `service_requests → services/profiles`.
- Novo `resumes.user_id → profiles.id`, chave primária por titular.

Migrações novas efetivamente aplicadas após testes em PostgreSQL isolado:

1. **`20261111234424_integrate_mvc_existing_schema`**: campos profissionais JSONB/URLs, rótulos já usados pela interface, flags de moderação, currículo privado, adequação do currículo opcional nas candidaturas, grants, guards de escrita, regras de status e role restrita do backend. Amplia o título profissional sem remover conteúdo existente.
2. **`20261111235610_preserve_participant_history`**: leitura específica para candidato/cliente que já participa do anúncio, evitando recursão entre políticas de vagas/candidaturas e mantendo os históricos após a retirada de circulação.

As cinco migrações anteriores foram exportadas do histórico oficial do projeto e mantêm seus identificadores originais. Os nomes locais das duas novas foram sincronizados com os identificadores atribuídos pelo MCP remoto. As sete entradas correspondem ao histórico consultado no Supabase.

RLS está ativo nas **24 tabelas públicas** após a expansão. O currículo tem políticas separadas de SELECT/INSERT/UPDATE/DELETE por titular. As demais tabelas conservaram suas políticas aplicáveis, com substituições pontuais para ressubmissão de permissões, proteção de escrita e associação correta dos serviços.

O modelo legado `usuarios/informacoes_usuarios/vagas`, inclusive o booleano `empregador`, não foi removido nem reinterpretado como usuário Supabase Auth. No modelo atual, a permissão protegida `publicar_vaga=aprovada` representa a autorização de empregador. Não há autopromoção por cadastro ou metadados editáveis.

## D. Segurança

- Senhas de usuários são verificadas/armazenadas pelo Supabase Auth. Nenhum hash legado foi presumido compatível, nenhuma senha de usuário é armazenada nas tabelas do portal.
- Cookies criptografados, HttpOnly, SameSite=Lax e Secure em produção; tokens não são disponibilizados ao JavaScript. O chaveiro persistente permite reabrir a sessão após reinício; no Windows usa DPAPI.
- O usuário é validado pelo endpoint Auth e seu papel/estado é relido em `profiles`. Metadados editáveis servem apenas ao nome inicial, nunca a decisões de acesso.
- A existência da sessão em `auth.sessions` faz parte da política de usuário ativo. Foi confirmado que o logout bloqueia a Data API mesmo com um access token ainda dentro da validade.
- Todas as mutações MVC têm antifalsificação. A identidade do autor/candidato/titular vem da sessão, não do formulário.
- A role `lgvagas_runtime` foi provisionada sem propriedade de tabelas, SUPERUSER, BYPASSRLS, CREATEDB ou CREATEROLE e sem herança automática. O processo usa SET LOCAL ROLE dentro da transação; não usa `postgres` como usuário de runtime.
- A conexão pelo session pooler foi observada com `VerifyFull` e CA oficial; o primeiro teste sem a CA falhou corretamente, foi diagnosticado e corrigido sem desabilitar verificação TLS.
- Chave publicável no cliente HTTP do servidor; nenhuma `service_role` foi obtida ou usada pela aplicação. Senha do login restrito e credencial da conta de validação ficaram nos User Secrets externos ao repositório.
- Proteções mantidas/reforçadas e verificadas: publicação autorizada, papel/estado protegido, propriedade de registros, moderação, contas/sessões revogadas e grants que não divulgam telefone privado. Correções comprovadas de integração incluem o destinatário incorreto de solicitação de serviço causado pela antiga comparação `s.provider_id=s.provider_id`, a persistência no schema incompatível e a perda de histórico após encerramento.
- A conta confirmada `pfalgg7@gmail.com` foi promovida a administradora inicial somente após escolha explícita do usuário e por operação administrativa no banco. As telas administrativas e os diagnósticos foram acessados com essa conta e a sessão de teste foi encerrada.
- Arquivos gerados/segredos estão ignorados. Não foram criados commits, portanto não houve introdução de segredos no histórico Git. Arquivos antigos de banco e branches anteriores permanecem preservados.

## E. Testes e evidências

| Verificação | Comando/método | Resultado |
| --- | --- | --- |
| Build C#/Razor | `dotnet build LG_Vagas/LG_Vagas/LG_Vagas.csproj -c Release --no-restore --nologo -warnaserror` | Zero avisos e erros |
| Dependências | `dotnet list LG_Vagas/LG_Vagas/LG_Vagas.csproj package --vulnerable --include-transitive` | Nenhuma vulnerabilidade informada pelas fontes NuGet consultadas |
| Analisadores direcionados | `dotnet format analyzers LG_Vagas/LG_Vagas/LG_Vagas.csproj --verify-no-changes --no-restore --diagnostics IDE0005 --severity warn` | Passou |
| JavaScript | `node --check` em `wwwroot/js/site.js` e `tests/supabase/live-smoke.cjs` | Passou |
| PostgreSQL local | `tests/supabase/Restore-LocalFixture.ps1` + executor console | 40 verificações EF/PostgreSQL/RLS aprovadas; fixtures revertidos |
| TLS/login técnico | Executor com `--probe` | Conexão real ao pooler e credencial restrita |
| Auth real | Executor com `--auth` | Login, refresh, logout e revogação de acesso RLS aprovados |
| HTTP real | `live-smoke.cjs write`, `verify-restart`, `restore-logout` | Cadastro confirmado pelo usuário, login HttpOnly, atualização JSONB, recuperação após reinício, antifalsificação, bloqueio de publicação pelo candidato, restauração do perfil e logout |
| Administração real | `live-smoke.cjs admin` | `/Admin`, `/Admin/Usuarios`, `/Admin/Moderacao`, formulários de publicação e os dois diagnósticos com HTTP 200; logout ao final |
| PostgreSQL hospedado | `remote-rls.sql` pelo MCP | CRUD transacional de perfis/vagas, aprovação, duplicidade/cancelamento, isolamento de PDFs e preservação de histórico aprovados no PostgreSQL 17; rollback integral |
| Navegador | Playwright CLI/Chromium, viewport 390×844 | Página do portal com dados reais/vazio correto, screenshot inspecionado, zero mensagens de console |
| Falha de conexão | Primeira conexão sem CA, pela aplicação | HTTP 503 com referência de erro, sem sucesso falso; corrigido com CA e novo teste HTTP 200 |

Os 40 checks locais incluem JSONB inválido, autopromoção, alteração de perfil de terceiros, divulgação de telefone, publicação por candidato, moderação, acesso a PDFs alheios, duplicidade de candidatura, controle de status pelo empregador, pedidos de serviço e contas/sessões revogadas. Não são testes SQLite ou mocks usados como prova de conectividade remota.

O fixture local usa PostgreSQL 18 e substitutos mínimos de Auth/Storage; os testes HTTP/Auth e o SQL transacional remoto complementam essa limitação com evidência no Supabase PostgreSQL 17 real. A publicação/edição de vagas foi exercitada por EF no banco local e por SQL/RLS no remoto; não foi criado um anúncio fictício permanente pela interface remota.

A tentativa de `dotnet format --verify-no-changes` global apontou o estilo compacto existente em vários arquivos; nenhuma reformatação geral foi aplicada. O gate direcionado de analisadores, o compilador com avisos como erro e as verificações funcionais são os resultados acima. `dotnet test` não representa este executor: execute `dotnet run --project tests/LG_Vagas.SupabaseTests`.

Estado remoto após os testes: uma conta Auth confirmada, uma administradora, zero vagas, candidaturas, serviços e currículos de teste persistentes. Os campos profissionais temporários foram restaurados. Os usuários/sessões sintéticos dos testes SQL não foram mantidos.

O cluster local usado nos testes foi encerrado e seus arquivos foram preservados. A aplicação conectada ao Supabase foi deixada disponível em `http://localhost:5087` para revisão.

## F. Pendências, operação e rollback

- **Advisor externo:** proteção contra senhas vazadas desativada no Auth. A função depende de Pro ou superior; nenhuma contratação ou mudança de plano foi feita. [Orientação oficial](https://supabase.com/docs/guides/auth/password-security#password-strength-and-leaked-password-protection).
- Para publicação, definir domínio real/Site URL/Redirect URLs, política de senha também no Auth, SMTP, responsável pelo serviço/retenção e proteção/backup do chaveiro de cookies. A validação foi local contra o Supabase real; não houve deploy da aplicação.
- A senha aleatória da conta de validação está em `IntegrationTest:Password` nos User Secrets locais. O usuário pode definir sua própria senha usando o fluxo autenticado. Não cole os valores no chat nem no repositório.
- A troca de senha foi integrada com reautenticação e envio de `current_password`; não foi executada contra a conta real para alterar sua credencial durante a validação. Essa funcionalidade não é apresentada como testada remotamente.
- Os SQLite antigos têm apenas exemplos e foram mantidos. Se outro ambiente contiver usuários reais, planejar migração de identidades separadamente: nunca importar hashes presumindo compatibilidade com Supabase Auth.
- O código antigo de Identity/seed não executado permanece por compatibilidade de fonte; sua retirada futura pode ser feita em tarefa própria.

Rollback operacional seguro: pare a aplicação, preserve o backup e mantenha as colunas novas; não execute DROP/TRUNCATE nem recrie o banco. As expansões são aditivas. Se for necessário bloquear o novo backend, um operador pode suspender o login dedicado (`ALTER ROLE lgvagas_runtime NOLOGIN`), mantendo registros e migrações para inspeção, e reabilitá-lo após correção. Reverter políticas requer revisar o histórico e aplicar uma migração corretiva; não restaurar políticas inseguras automaticamente. As branches e arquivos SQLite anteriores continuam disponíveis para consulta, sem migração inversa presumida.

Referências: [Supabase Auth REST oficial](https://github.com/supabase/auth/blob/master/openapi.yaml), [RLS](https://supabase.com/docs/guides/database/postgres/row-level-security), [TLS](https://supabase.com/docs/guides/platform/ssl-enforcement), [conexão PostgreSQL](https://supabase.com/docs/guides/database/connecting-to-postgres).
