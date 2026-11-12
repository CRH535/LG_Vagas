# Ciclo de contas — 11/11/2026

Branch `db`, Supabase LG_Vagas `xvkowermbihkqslcgwzo`. Alterações anteriores preservadas. Sem merge/push ou exclusão de contas reais.

## 1. Arquivos alterados

- `Controllers/AdminController.cs`, `Models/Portal/Gestao.cs`, `Views/Admin/Usuarios.cshtml`: estado da conta, desativação/reativação e modal de exclusão.
- `Services/AccountLifecycleClient.cs`, `Program.cs`, `wwwroot/js/account-lifecycle.js`: chamada segura da Edge Function, mensagens, confirmação exata e prevenção de envios duplicados.
- Migrações `20261112013843_account_lifecycle.sql` e `20261112014113_account_lifecycle_rpc_boundaries.sql`: funções administrativas, coordenador privado e purge transacional. **Aplicadas no projeto existente**; sem recriar tabelas de aplicação ou remover FKs.
- `supabase/functions/delete-account/`, `supabase/config.toml`: função publicada e testes Deno. Testes C#/PostgreSQL e verificação remota não destrutiva adicionados em `tests/`.
- README e guia Supabase atualizados.

## 2. Reativação

Usa o UUID existente e restaura `profiles.account_status='active'`, `deleted_at=null`. Mantém os cinco arrays JSONB profissionais e as aprovações de publicação. Contas antigas desativadas com `account_status='deleted'` também podem ser reativadas, desde que a exclusão permanente não tenha começado. Anúncios retirados de circulação não são republicados automaticamente.

O fluxo de desativação continua preservando dados; agora usa o estado `blocked`. O bloqueio é conferido no login, cookies e RLS. O fluxo anterior não aplicava banimento no Supabase Auth; nenhuma restrição Auth externa é removida indevidamente.

## 3. Exclusão e relacionamentos

Modal identifica nome/UUID, explica os dados afetados e exige `EXCLUIR`. O servidor repete a validação. A função verifica vínculos antes de iniciar, bloqueia a conta e registra um lease em `private.account_deletions`. A tabela não é exposta pela Data API, não guarda perfil e mantém apenas controle mínimo da operação para retomada/idempotência.

Arquivos identificados por `storage.objects.owner_id` ou `owner` são removidos exclusivamente pela API Storage, em lotes. A identidade é removida por Auth Admin com `should_soft_delete=false`. O trigger de `profiles` remove candidaturas próprias/histórico dependente, avaliações próprias, solicitações próprias permitidas, mensagens próprias não compartilhadas, vagas, serviços e empresas próprios. As FKs existentes removem currículo, favoritos, preferências, portfólio, competências, participantes e demais dependentes exclusivos. Sessões e identidades Auth seguem as cascatas do próprio Auth.

Vínculos que exigiriam apagar registros compartilhados de terceiros **bloqueiam a exclusão**: por exemplo, candidaturas de terceiros às vagas do empregador ou atendimentos recebidos. Não foi criada anonimização que mudasse colunas obrigatórias ou relações existentes. Referências novas não previstas continuam protegidas pelas FKs.

Storage e Auth não compartilham transação. Uma falha depois de remover arquivos mantém o perfil bloqueado e a operação retomável; reativação é proibida. A exclusão Auth e o purge relacional compartilham a transação do Auth: falha em FK reverte ambos. Repetir uma operação concluída retorna conclusão, sem repetir a exclusão.

## 4. Segurança

Somente administração ativa e sessão validada podem executar as ações. Ser empregador não concede administração. Própria conta administrativa e outras contas administrativas são protegidas. Antifalsificação no MVC, confirmação no MVC/Edge, papel conferido no banco, controle concorrente no servidor e botões desabilitados durante envio.

RPCs públicas usam `SECURITY INVOKER`; helpers privilegiados ficam em `private`, com autorização explícita e `search_path=''`. Manifesto de Storage exige a credencial privada de serviço. A função valida `/auth/v1/user` mesmo com `verify_jwt=false`; esse parâmetro evita depender da verificação antiga do gateway e não libera chamadas anônimas.

Advisor após aplicação: nenhum novo WARN de função privilegiada exposta. Há INFO intencional de RLS sem políticas em `private.account_deletions` (acesso direto negado) e o aviso anterior de senhas vazadas desativado. Referências: [INFO RLS](https://supabase.com/docs/guides/database/database-linter?lint=0008_rls_enabled_no_policy), [proteção de senhas](https://supabase.com/docs/guides/auth/password-security#password-strength-and-leaked-password-protection).

## 5. Testes executados

| Camada | Resultado |
|---|---|
| PostgreSQL isolado, migrations e regressão EF/RLS | 49 verificações aprovadas |
| Ciclo de contas em PostgreSQL isolado | 31 verificações: preservação JSONB/permissões, exclusão de identidade de teste e dependentes, sessão antiga, arquivos próprios/terceiros, concorrência, retomada e rollback por FK inesperada |
| MVC/cookies/antifalsificação + PostgreSQL real local; Auth/Edge controlados | 50 verificações, incluindo desativar, negar login, reativar, voltar a entrar, excluir fixture, remover da listagem, negar sessão antiga e nunca anunciar sucesso em erro |
| Deno, transporte Auth/Storage controlado | 7 testes: autenticação, autorização, ordem Storage/Auth, falhas, concorrência e idempotência |
| Playwright/Chromium, banco local isolado | Confirmação exata, cancelamento sem POST, uma requisição ao tentar envio duplicado, erro visível e retomada; screenshots desktop e 390×844 sem overflow |
| Projeto hospedado | 8 verificações **não destrutivas** de autenticação/autorizações, RPCs e proteção administrativa; listagem MVC real e novos controles também carregados com a role restrita; zero operações de exclusão iniciadas em contas existentes |
| Build/tipos/lint | Release com zero erros/avisos, analisadores IDE0005, `deno check`, `deno lint` e sintaxe JavaScript aprovados |

No navegador, o único HTTP 503 foi induzido pelo transporte local para testar falhas; não houve erro JavaScript nem aviso de acessibilidade após o ajuste de foco. Evidências locais em `output/lifecycle-*.txt` e `output/playwright/account-lifecycle-*.png`.

Reprodução: preparar base com `tests/supabase/Restore-LocalFixture.ps1`; executar o projeto console `tests/LG_Vagas.SupabaseTests` com `--lifecycle` e `--http`, usando `LGVAGAS_TEST_POSTGRES` da base local isolada. Deno: `deno test supabase/functions/delete-account/index_test.ts`. O script `tests/supabase/account-lifecycle-live.cjs` só testa alvos inexistentes/protegidos.

## 6. Pendências e limites

Nenhuma conta real foi apagada. O caminho irreversível nos serviços Auth/Storage hospedados não foi executado nesta tarefa; foi validado em fixtures locais e transportes controlados. A migração e a Edge Function estão publicadas; os controles remotos de autorização foram exercitados.

Rollback operacional: ocultar os novos controles e revogar execução das novas RPCs, mantendo checkpoints de operações iniciadas. Não remover checkpoints nem reativar contas com limpeza parcial. Não executar rollback destrutivo das tabelas.

Otimização: Caveman e busca local Fast Jev utilizados. A instalação não oferece seletor Caveman `full`; não foi alegada redução medida de tokens nem substituição da compactação nativa pelo Jev.
