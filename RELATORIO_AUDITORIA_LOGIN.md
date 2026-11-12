# Auditoria de banco e login — branch `db`

Verificação em 11/11/2026, projeto LG_Vagas `xvkowermbihkqslcgwzo`. Alterações locais anteriores preservadas; sem merge, push ou nova migração nesta auditoria.

## Banco e mapeamento

Catálogo real: **24 tabelas públicas, 229 colunas, RLS habilitado nas 24**. Inspecionados tipos, nulabilidade, defaults, PK/FK, índices, triggers e políticas. O executor `--mapping` compara os **79 campos EF**, PKs, FKs declaradas e índices únicos com o banco hospedado. Resultado: nenhuma divergência nos itens comparados. `text` e `varchar` são tratados como tipos de texto compatíveis; o teste não exige igualdade literal entre essas declarações.

Referência completa gerada localmente em `output/audit-mapping.json`: tabela, coluna, tipo PostgreSQL, nulabilidade, default, constraints e propriedade que a utiliza. Catálogo detalhado anterior: `output/audit-schema.json`. Ambos são evidências locais ignoradas pelo Git, sem credenciais.

| Tabela real | Identificadores/uso | Código responsável |
|---|---|---|
| `profiles` | `id` = UUID Auth; `role`, `account_status`; cinco arrays JSONB profissionais | `PerfilProfissional`, `SupabaseAuth`, `PortalController.Perfil` |
| `companies` | `id`, `owner_id`; `legal_name`, `trade_name` | `Empresa`, publicação/edição de vagas |
| `jobs` | `company_id`, `author_id`, `status`, `requirements` text[] | `Vaga`, `PortalController`, gestão/moderação |
| `applications` | `job_id`, `candidate_id`, `cover_message`, `status` | `Candidatura`, candidaturas/gestão |
| `saved_jobs` | PK (`user_id`, `job_id`) | `VagaSalva`, salvar/listar |
| `access_requests` | `user_id`, `permission`, `status`, `reviewed_by` | `PermissaoPublicacao`, solicitação/aprovação |
| `services` | `provider_id`, `status`, `city` | `Servico`, publicação/gestão |
| `service_requests` | `service_id`, `client_id`, `provider_id`, `status` | `SolicitacaoServico`, solicitações |
| `resumes` | `user_id`, PDF privado `content` bytea | `CurriculoProfissional`, upload/download próprio |

`LGVagasDbContext` concentra os nomes SQL. `SupabaseAccounts` consulta os perfis correspondentes ao UUID autenticado. `auth.users`/`auth.sessions` permanecem sob Supabase Auth; tabelas legadas preservadas sem uso no login.

## Causa e correções

- Não foi reproduzida uma condição geral de login exclusivo para empregadores. A autorização funcional vem de `access_requests.permission = publicar_vaga`, aprovada pela administração; o papel da conta continua `usuario`.
- Bug confirmado: perfil ausente era transformado em erro HTTP de autenticação e exibido como credenciais inválidas. Agora `SupabaseProfileException` distingue perfil ausente/inacessível de conta inativa. Perfil indisponível retorna 503; conta inativa, 403; senha errada conserva a mensagem específica do Auth. IDs Auth/perfil são comparados antes da criação da sessão.
- Falha temporária ao consultar perfil preserva o cookie. Renovação de tokens já concluída também é persistida quando o perfil falha; permissões não são concedidas como compensação.
- `jobs.status`/`services.status` agora conservam os valores reais. Antes, a conversão para booleano reduzia rascunhos e encerramentos a pausas. Estados terminais não podem ser reabertos pelos endpoints ou botões de gestão/moderação.
- Corrigidos nulabilidade de `city`/`cover_message`, campos JSONB obrigatórios, semântica de FK sem cascade, índice parcial de solicitações ativas e índices únicos declarados indevidamente em serviços/favoritos.
- Novo `auth-return.js`: mensagem coerente para link expirado/já usado, sem reproduzir HTML da URL; remove fragmentos de autenticação, inclusive após redirecionamento para página autenticada. O retorno não autentica o usuário.

Arquivos principais: `Services/SupabaseAuth.cs`, controllers `Account`/`AdminAcesso`/`Portal`/`Admin`, `Program.cs`, `Data/LGVagasDbContext.cs`, `PortalDeletionService`, modelos e views de status/retorno. Nenhuma coluna/tabela foi recriada.

## RLS

Revisadas leitura do próprio perfil, atualização de campos permitidos, vagas públicas, publicação aprovada, propriedade de anúncios, candidaturas, currículos e histórico. As políticas atuais passaram nos testes de isolamento; **não exigiram nova alteração nesta auditoria**. RLS continuou habilitado. A aplicação usa a role restrita do backend, sem chave administrativa no navegador. Metadados/formulários com `role`/`empregador` não elevam privilégios.

## Resultados executados

| Validação | Resultado |
|---|---|
| PostgreSQL local real + EF/RLS | **49 verificações**, incluindo JSONB, UUID, PDF, candidaturas, isolamento, estados exatos e campos nulos; transação revertida |
| MVC/antifalsificação/cookies + PostgreSQL/RLS local; transporte Auth controlado | **33 verificações**: candidato, empregador, senha errada, perfil ausente/403/coluna inválida/ID divergente, sessão/refresh, cadastro sem privilégio, aprovação, publicação, candidatura e bloqueio de reabertura |
| Supabase Auth, Data API e PostgreSQL hospedados, acessados pelo MVC local | **16 verificações reais**: cadastro previamente confirmado, login candidato, perfil privado, reload, bloqueio de publicação, senha errada, isolamento, solicitação/aprovação administrativa, novo login como empregador, publicação e pausa, logout |
| Mapeamento contra catálogo hospedado | **79 campos**, PK/FK e índices únicos declarados aprovados |
| Retorno JavaScript | Quatro cenários executados em Node: erro, retorno de confirmação, página sem container específico e hash alheio à autenticação |
| C#/Razor e tipos | Build Release com avisos tratados como erros: zero erros/avisos |
| Analisadores/JavaScript/dependências | `dotnet format analyzers` IDE0005; `node --check`; consulta NuGet sem pacote vulnerável informado |

Os testes HTTP locais usam Auth controlado para induzir falhas raras; não são apresentados como testes do serviço Auth hospedado. No teste remoto, **uma mesma identidade de teste autorizada** foi validada antes/depois da aprovação funcional. O segundo alias não foi criado: Supabase retornou `429 over_email_send_rate_limit`. Nenhum dado de usuário real foi alterado para simular papéis. A vaga nova de teste foi mantida **pausada**; nenhum registro existente foi excluído.

Comandos reproduzíveis: `tests/supabase/Restore-LocalFixture.ps1`; com `LGVAGAS_TEST_POSTGRES` apontando para a base isolada, `dotnet run --project tests/LG_Vagas.SupabaseTests -c Release -- --http`; catálogo hospedado com `--mapping`. Credenciais permanecem nos User Secrets. Evidências compactas em `output/login-*-tests.txt`, `output/login-live-receipt.json` e `output/login-mapping-test.txt`.

## Retorno por e-mail e pendências reais

A conta de teste está confirmada e seu login real passou. A captura recebida tinha `otp_expired` e retorno a `localhost:3000`, sem servidor nessa porta. Links usados/expirados não devem ser tratados como nova confirmação bem-sucedida.

Após orientação, os três Redirect URLs locais e o Site URL foram salvos pelo usuário e **validados remotamente**, usando token fictício, sem novo e-mail. O retorno padrão agora aponta para `http://localhost:5087/Account/Login`; também passaram os retornos explícitos nas portas 5087, 7023 e 5165. O navegador automatizado foi interrompido por não conseguir verificar a URL atual; o painel não foi alterado por automação. O fluxo completo de um novo e-mail com a configuração corrigida continua limitado pela quota de envio. O aplicativo atualizado foi iniciado na porta 5087, e a página de login e seu novo script foram conferidos por HTTP.

Configuração de produção (domínio HTTPS definitivo, SMTP e política de senha no Auth) continua tarefa de implantação. O aviso previamente registrado de proteção contra senhas vazadas desativada permanece; nenhuma assinatura foi modificada.

Otimização utilizada: **Caveman** para comunicação compacta (a skill instalada não oferece seletor `full`), **Fast Jev** para arquivo e busca local de evidências e **Supabase MCP** para catálogo/RLS. Não foi reivindicada economia medida de tokens nem compactação nativa pelo Jev. Também aplicadas as skills de investigação, correção pontual e Graphify conforme o escopo.

Referências oficiais: [retornos Auth](https://supabase.com/docs/guides/auth/redirect-urls), [RLS](https://supabase.com/docs/guides/database/postgres/row-level-security), [WebApplicationFactory](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Mvc/Mvc.Testing/src/WebApplicationFactory.cs).
