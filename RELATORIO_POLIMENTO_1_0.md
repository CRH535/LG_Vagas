# Polimento 1.0 — LG Vagas

## Resumo

Refatoração executada inicialmente em `polimento-1.0`, no worktree `C:\Users\pfalg\Downloads\LG_Vagas-polimento-1.0`. O espaço do nome solicitado foi convertido em hífen para compatibilidade com Git. A branch `db`, o HEAD e as alterações preexistentes no diretório original foram preservados. Após aprovação da entrega, o usuário solicitou publicar o projeto na branch `polimento` e documentar a hospedagem no README. Sem merge ou implantação.

A auditoria cobriu MVC/Razor .NET 10, EF/Npgsql, rotas, serviços, modelos, configurações, dependências e testes. Os principais custos encontrados foram consultas por usuário dentro de laços, validação administrativa repetida e código remanescente de Identity e dados demonstrativos. A aplicação não possui frontend React ou hooks a reorganizar.

## Refatoração

- Consultas de nomes consolidadas em `SupabaseAccounts.FindByIdsAsync`; estado de exclusão consultado em lote.
- Onze verificações equivalentes de proprietário/administrador centralizadas, mantendo as verificações específicas das demais ações.
- Opções de modalidade/contrato compartilhadas entre formulários e validações; mensagens existentes preservadas. Códigos HTTP de erros Auth/perfil centralizados.
- Três fontes sem uso enviados à Lixeira: `AdminBootstrap`, `PortalDemoSeed`, `ApplicationDbContext`. Quatorze artefatos `obj` também enviados à Lixeira e retirados do versionamento; futuras gerações são ignoradas.
- Removidos um viewmodel, dois métodos sem consumidores, configuração de seed, imports e comentários obsoletos.
- Removida a dependência Identity/EF; `ApplicationUser` passou a modelo simples. EF Relational permanece explicitamente em 10.0.14. Quatro dependências transitivas adicionais saíram da árvore de testes; nenhuma versão restante foi alterada.

Delta contra o estado inicial: 21 arquivos existentes alterados, três fontes novos, este relatório novo e três fontes obsoletos enviados à Lixeira. Artefatos gerados são contabilizados separadamente. Os 207 arquivos originais foram conferidos por SHA-256; as dez migrações e os dois arquivos da Edge Function permanecem idênticos.

## Arquitetura

Gestão administrativa de contas separada em `AdminController.Accounts.cs`, mantendo rotas e filtros da classe parcial. Sem novas bibliotecas, cache ou camada genérica. Autenticação permanece em Supabase Auth; informações cadastrais em `profiles`; entidades relacionais em suas próprias tabelas.

Skills utilizadas: Caveman para comunicação compacta; Fast Jev para busca offline de evidências; Supabase; safe-refactor; code-simplification; verify-and-stop; Playwright. Não houve medição de economia de tokens nem ativação de compactação ao vivo.

## Supabase

Medições com 20 usuários relacionados, no mesmo fixture PostgreSQL local antes/depois:

| Página | Comandos SQL antes | Depois |
|---|---:|---:|
| Painel administrativo | 25 | 5 |
| Usuários administrativos | 22 | 3 |
| Candidaturas da vaga | 23 | 3 |
| Solicitações de serviços | 22 | 3 |

Login administrativo: chamadas a `/auth/v1/user` e ao perfil caíram de duas para uma por recurso. Projeções evitam carregar JSON profissional nessas listagens. Estes números medem comandos/requisições, não latência de produção.

## Segurança

Preservados: validação fresca da sessão e do papel protegido a cada requisição; refresh; cookies HttpOnly; antiforgery; autorização de publicação separada do login; transação/conexão única para RLS; confirmações e proteções de exclusão. Teste adicional confirma perda imediata de acesso após revogação administrativa.

Nenhuma alteração remota de esquema, políticas ou dados cadastrais nesta execução. Migrações e Edge Function preservadas. Credenciais administrativas continuam fora do código.

## Testes

- Build Release com warnings como erros: zero avisos/erros.
- PostgreSQL/EF/RLS: **49** verificações aprovadas.
- HTTP/MVC com Auth controlado e PostgreSQL isolado: **69** aprovadas, incluindo orçamento de consultas, login, cadastro, perfis, publicação, candidaturas e autorização.
- Ciclo de contas no PostgreSQL isolado: **31** aprovadas; Edge Function: **7** testes aprovados com APIs simuladas.
- Imports/analisadores .NET, sintaxe dos dois scripts JavaScript e check/lint Deno aprovados. Não existe etapa TypeScript nesta aplicação.
- NuGet, incluindo transitivas: nenhuma vulnerabilidade conhecida nas fontes consultadas.
- Catálogo Supabase real: **79** campos EF e vínculos mapeados compatíveis. Login, refresh, logout/revogação e conexão TLS VerifyFull com papel restrito aprovados no serviço real.
- Navegador local: login administrativo, publicação persistida, opções preservadas na edição e controles de exclusão pendente. Layout administrativo em 390×844 sem overflow; console sem erros/avisos.

Evidências locais em `output/polimento/`; capturas em `output/playwright-polimento/`. O primeiro roteiro de navegador esperava retorno a Meus Anúncios; a aplicação corretamente retornou aos detalhes da vaga. A publicação foi conferida sem repetir o envio.

## Pendências

Não foram repetidas exclusões definitivas nem cadastros por e-mail no Supabase real: a cobertura destrutiva usa fixtures locais. O endpoint existente de remoção de exemplos foi mantido por possuir rota e interface públicas. A publicação em `polimento` inclui também o trabalho anterior copiado; o delta específico desta refatoração está registrado contra `baseline.json`. A configuração da hospedagem e do domínio público permanece uma etapa separada.
