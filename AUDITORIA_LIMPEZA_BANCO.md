# Auditoria e limpeza aprovada — LG Vagas

Data local: 11/11/2026. Branch `db`. Projeto confirmado por MCP: **LG_Vagas**, referência `xvkowermbihkqslcgwzo`, PostgreSQL **17.11.0.003**.

## Execução autorizada

Após aprovação explícita do usuário, foi aplicada a migração [`20261112023241_remove_empty_legacy_tables.sql`](supabase/migrations/20261112023241_remove_empty_legacy_tables.sql), com sucesso confirmado pelo Supabase. Foram removidos somente `public.usuarios`, `public.informacoes_usuarios`, `public.vagas` e seus objetos internos exclusivos, usando `RESTRICT`, sem `CASCADE`.

Antes da execução, o projeto, hashes do backup recuperável, esquema, contagens zero e ausência de referências externas detectáveis foram reconfirmados. Após a execução, os três nomes e suas sequences retornaram `NULL` em `to_regclass`.

Estado atual: **22 tabelas da aplicação, 203 colunas, 83 constraints, 62 índices, 20 funções, 82 políticas (incluindo Storage) e 36 triggers**. As 22 tabelas mantêm RLS. Comparação com o snapshot anterior confirmou que tabelas, colunas, constraints, índices, funções, políticas e triggers fora do trio aprovado permaneceram iguais. Os dois usuários Auth, dois perfis e o checkpoint de exclusão foram preservados; zero perfis órfãos.

Validação real posterior: login Supabase, perfil e recarga, vagas, serviços, gerenciamento de usuários, moderação e logout passaram pelo MVC local com o backend restrito. Os 79 campos EF e FKs mapeadas continuam compatíveis com o catálogo hospedado. Evidências locais: `output/cleanup-audit/applied-catalog.json` e `post-cleanup-live.txt`.

O inventário e os ensaios abaixo descrevem o estado **anterior à remoção** e justificam o escopo aprovado.

## Banco analisado antes da remoção

**25 tabelas da aplicação**: 24 em `public` e uma em `private`; **235 colunas**, **95 constraints**, **69 índices**, **20 funções** em public/private e **85 políticas** incluindo Storage. Todas as 25 tabelas da aplicação têm RLS habilitado. Foram catalogados 36 triggers de usuário, incluindo ganchos Auth/Storage; nenhum foi alterado. Não há views/materialized views nos schemas da aplicação, publicações envolvendo suas tabelas, FDW nem `cron.job`. Schemas internos Supabase foram apenas consultados como dependências, sem modificações.

Há dois usuários Auth e dois perfis, sem órfãos; `user_preferences` tem duas linhas. A única linha de `private.account_deletions` é uma operação concluída: **manter para idempotência**, sem reativar/excluir esse checkpoint. A maioria das outras tabelas está vazia, o que não constitui motivo de remoção.

Catálogo detalhado local: [output/cleanup-audit/catalog.json](output/cleanup-audit/catalog.json). Inclui colunas/tipos/defaults, PK/FK/checks, índices, definições completas de funções/triggers, políticas, grants, dependências, publicações e estatísticas. As estatísticas têm leituras de auditoria e janela de reset não informada; não provam ausência de consumidores externos.

## Classificação das 25 tabelas

| Tabela | Linhas | Classificação | Evidência/decisão |
|---|---:|---|---|
| `private.account_deletions` | 1 | Dependente | Checkpoint, lease e idempotência da exclusão; possui uma operação concluída. |
| `public.access_requests` | 0 | Essencial | Solicitação/aprovação de publicação; autorização separada do login. |
| `public.application_status_history` | 0 | Dependente | Histórico vinculado às candidaturas e proteção de changed_by no purge. |
| `public.applications` | 0 | Essencial | Candidaturas oficiais e seus vínculos. |
| `public.audit_logs` | 0 | Dependente | Referência administrativa examinada pelo guard de exclusão; preservar retenção. |
| `public.companies` | 0 | Essencial | Empregadores e company_id obrigatório de jobs. |
| `public.conversation_participants` | 0 | Dependente | Guard de participantes e proteção de mensagens compartilhadas. |
| `public.conversations` | 0 | Dependente | Entidade pai de mensagens e participantes. |
| `public.informacoes_usuarios` | 0 | Obsoleta | Perfil do protótipo; zero linhas, substituído por profiles/Auth. |
| `public.jobs` | 0 | Essencial | Vagas oficiais; autor, empresa e candidaturas. |
| `public.messages` | 0 | Dependente | Guard/purge da exclusão protege mensagens compartilhadas; sem UI MVC identificada. |
| `public.notifications` | 0 | Incerta | Sem UI/consumidor atual ou roadmap específico identificado; API e FK existentes. |
| `public.portfolio_items` | 0 | Incerta | Portfólio rico sem UI própria; projetos atuais usam profiles.projects; formatos diferentes. |
| `public.profile_skills` | 0 | Incerta | Modelo normalizado com proficiência; UI atual usa competencies JSONB; finalidade futura não confirmada. |
| `public.profiles` | 2 | Essencial | Perfil único por UUID Auth; cadastro, login, dados profissionais e status. |
| `public.resumes` | 0 | Essencial | Currículo privado em bytea; upload/download implementados. |
| `public.reviews` | 0 | Dependente | Guard/purge e FK de atendimentos protegem avaliações de terceiros. |
| `public.saved_jobs` | 0 | Essencial | Favoritos implementados no portal. |
| `public.service_media` | 0 | Dependente | Mídias vinculadas a services; cascata existente e Storage relacionado. |
| `public.service_requests` | 0 | Essencial | Solicitação e acompanhamento de serviços implementados. |
| `public.services` | 0 | Essencial | Publicação e gestão de serviços implementadas. |
| `public.skills` | 0 | Incerta | Catálogo do modelo normalizado; não equivale integralmente ao array de competências. |
| `public.user_preferences` | 2 | Dependente | Criada automaticamente por handle_new_user; duas linhas reais. |
| `public.usuarios` | 0 | Obsoleta | Protótipo com login/hash; zero linhas, substituído por Auth/profiles. |
| `public.vagas` | 0 | Obsoleta | Vagas do protótipo; zero linhas, substituídas por jobs/companies. |

Total: **9 essenciais, 9 dependentes, 4 incertas e 3 obsoletas**. Não foi localizado roadmap específico suficiente para classificar as quatro incertas como planejadas. Elas permanecem. Também não foi comprovada duplicação integral de dados que justifique consolidação automática.

## Arquitetura e comparação das 32 colunas legadas

A arquitetura solicitada já corresponde ao caminho ativo: **Supabase Auth** administra identidade, e-mail e credenciais; `profiles.id` é simultaneamente PK UUID e FK para `auth.users.id`, garantindo um perfil por identidade. Perfil cadastral/profissional e status ficam em `profiles`. `jobs.author_id` referencia o perfil e `jobs.company_id` a empresa; candidaturas continuam em `applications`.

O login depende de credenciais e conta ativa. Publicação depende da aprovação protegida em `access_requests`, consultada por `private.can_publish`. `profiles.role` distingue usuário/administração; não foi criado um booleano duplicado de empregador nem uma condição de empregador no login. Manter solicitações/aprovações em entidade própria preserva histórico sem criar outro perfil.

Mapeamento completo: [legacy-column-map.csv](supabase/proposals/legacy-column-map.csv), com **32 colunas** comparadas individualmente. Exemplos:

- `nome_completo/telefone` já têm `profiles.full_name/phone`; e-mail pertence a `auth.users.email`.
- Experiências, formação, competências, certificações e projetos têm os cinco arrays JSONB em `profiles` usados pelo MVC.
- Vagas têm título, descrição, empresa, modalidade, contrato, experiência, salários, requisitos, benefícios, número de vagas e datas no modelo atual.
- IDs bigint antigos **não são UUIDs**. Hashes antigos não devem ser copiados para tabelas públicas nem presumidos compatíveis com Auth.
- `usuario` era nome de login, sem equivalente direto no login atual por e-mail. `localizacao` era texto livre, sem conversão automática segura para cidade/UF. Requisitos/benefícios eram texto; agora são arrays.
- `data_expiracao` era timestamp; `jobs.application_deadline` é **date**, sem horário. Não há expiração por horário implementada nem valores antigos a preservar. Datas sem fuso exigiriam origem conhecida antes de qualquer conversão.

**Os três alvos têm exatamente zero linhas. Portanto não há dados, hashes, datas ou relacionamentos pendentes de migração.** Não foram criados campos preventivos ou dados artificiais no banco remoto. Se surgirem linhas antes da execução, a proposta aborta para uma nova análise.

## Lista específica aprovada e executada

| Alvo | Linhas | Finalidade original | Dependências | Impacto e risco |
|---|---:|---|---|---|
| `public.usuarios` | 0 | Login/hash/booleano empregador do protótipo | Pai das outras duas tabelas; 2 índices/constraints e identity | Sem chamada do runtime atual; remover por último. Risco baixo no estado auditado, condicionado à ausência de consumidor externo desconhecido. |
| `public.informacoes_usuarios` | 0 | Cadastro e informações profissionais antigas | FK exclusiva para usuarios; 3 índices de constraints e identity | Coberto por profiles/Auth; nenhum dado único pendente. |
| `public.vagas` | 0 | Anúncios antigos com autor numérico | FK exclusiva para usuarios; PK, índice do autor e identity | Substituído por jobs/companies; nenhuma candidatura atual aponta para esta tabela. |

As três têm comentários **LEGACY** no catálogo. Não possuem triggers e não são referenciadas pelas 20 funções auditadas, pela Edge Function publicada ou pelas consultas MVC em execução. `pg_depend` mostra apenas objetos internos e as duas FKs entre o próprio trio. A análise incluiu definições SQL/PLpgSQL, não apenas dependências catalogadas, pois SQL dinâmico nem sempre aparece em `pg_depend`.

O usuário informou não conhecer consumidores externos e confirmou Auth/profiles/jobs como arquitetura desejada. Isso não é prova absoluta de inexistência de clientes externos. Não foram identificados clientes adicionais na documentação, código ou integrações inspecionadas.

A proposta remove **somente essas três tabelas vazias** e os objetos exclusivamente pertencentes a elas: **7 índices, 3 sequences identity, 12 constraints e 3 políticas RLS**, além dos tipos/armazenamento internos gerenciados pelo PostgreSQL. Nenhuma função, view, tabela atual, política atual ou schema de infraestrutura é incluído. Os alvos ocupavam cerca de 72 KiB incluindo seus índices: o benefício é organização, sem ganho de desempenho de negócio demonstrado.

## Estruturas redundantes e pontos mantidos

Nenhum par de índices integralmente duplicados foi encontrado pelo comparador de chaves, opclasses, collation, ordenação e predicado. O advisor marcou 16 índices como não usados; isso não comprova redundância e nenhum foi incluído para remoção. [Referência do advisor](https://supabase.com/docs/guides/database/database-linter?lint=0005_unused_index).

Há seis avisos de múltiplas políticas permissivas. As regras representam acessos distintos: administração, propriedade, leitura pública, histórico e reenvio de solicitação. Não são removidas como duplicatas. Uma eventual consolidação deve preservar a disjunção e ser uma alteração separada. [Referência do advisor](https://supabase.com/docs/guides/database/database-linter?lint=0006_multiple_permissive_policies).

`portfolio_items` e `profile_skills/skills` sobrepõem conceitos de `projects/competencies`, mas possuem formatos e atributos adicionais. Sem definição de futuro/consumo externo, não foram tratados como descarte seguro. `notifications` também permanece incerta.

## Alterações preparadas e recuperação

- [Migração aprovada](supabase/migrations/20261112023241_remove_empty_legacy_tables.sql): criada pela CLI, ensaiada em proposals e movida ao histórico após aprovação/aplicação. Usa transação, timeout de lock, locks dos três alvos, guarda de tabela vazia e **DROP RESTRICT**, com filhos antes do pai. Não usa DROP CASCADE.
- [Restauração do legado vazio](supabase/proposals/restore_empty_legacy.sql): reconstitui colunas, defaults, identity, PK/FK/checks, índices, RLS, políticas, owners e grants de tabelas/sequences a partir do catálogo remoto.
- [Ensaio reproduzível](tests/supabase/test-legacy-cleanup.cjs): aceita somente PostgreSQL de loopback, cria uma base nova com nome validado e usa o backup real do escopo.
- O teste de legado em `tests/LG_Vagas.SupabaseTests/Program.cs` aceita os estados antes/depois: acesso negado ou tabela oficialmente ausente. **Nenhum código funcional do portal foi alterado nesta etapa.** As nove migrações históricas/aplicadas foram preservadas.

Backup recuperável do escopo, com hashes SHA-256, em:

`C:/Users/pfalg/AppData/Local/LGVagas/Backups/cleanup-20261112T021811Z`

O ensaio verificou os hashes, restaurou as três tabelas do backup externo, comparou a estrutura/permissões ao catálogo remoto, removeu o trio localmente e restaurou novamente. O teste local usa PostgreSQL 18; a comparação normaliza apenas a representação de NOT NULL e casts de arrays alterada desde PostgreSQL 17, preservando os tipos, valores permitidos e nulabilidade.

**Esse backup cobre somente as três tabelas vazias e seus objetos, não o projeto inteiro, Auth ou arquivos Storage.** O plano da organização é Free; não foi confirmado backup gerenciado/PITR. A documentação recomenda exportação própria no plano gratuito. [Backups Supabase](https://supabase.com/docs/guides/platform/backups).

## Testes executados

| Verificação | Resultado |
|---|---|
| Backup inicial/rollback | Estrutura, constraints, índices, políticas, grants de tabelas/sequences equivalentes ao snapshot remoto; hashes conferidos |
| Migração com dados inesperados | Abortou; três tabelas mantidas |
| Migração com dependência inesperada | RESTRICT abortou; drops anteriores revertidos pela transação |
| Remoção isolada | Somente trio removido; relações, constraints, políticas e funções restantes iguais; perfil moderno pré-existente preservado |
| EF/PostgreSQL/RLS após remoção | **49 verificações aprovadas** |
| MVC/cookies com Auth/Edge controlados após remoção | **50 verificações aprovadas**, incluindo candidato/empregador, cadastro, perfil, publicação, candidatura, desativação, reativação e exclusão de fixture |
| Ciclo de contas PostgreSQL após remoção | **31 verificações aprovadas** |
| Edge Function | **7 testes Deno aprovados**; fonte publicada inspecionada |
| Build/tipos/lint | Release zero erros/avisos; IDE0005, deno check/lint e sintaxe Node aprovados |
| Estado remoto ao final | 24 tabelas públicas mantidas; trio ainda existe e está vazio; 2 usuários Auth/2 perfis e checkpoint preservados |

Evidências: `output/cleanup-audit/rehearsal.txt`, `result.json`, `restore-comparison.json` e logs `after-cleanup-*.log`. A base local de ensaio foi mantida para inspeção. Validação local após remoção não é apresentada como remoção ou homologação destrutiva no Supabase hospedado.

## Aprovação e encerramento

O pedido original exigia aprovação da **lista específica** antes da exclusão remota. A autorização de arquitetura não foi usada como autorização de DROP. O usuário posteriormente aprovou expressamente o trio; as verificações foram repetidas e a execução ficou restrita a ele. Não há outras remoções autorizadas ou pendentes nesta execução. As quatro tabelas incertas permanecem.

Caveman e Fast Jev usados para comunicação compacta e busca local de evidências; Supabase MCP como fonte do catálogo. Não foi alegada compactação ao vivo ou economia medida de tokens pelo Jev.
