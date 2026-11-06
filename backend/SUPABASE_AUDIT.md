# Auditoria de compatibilidade Supabase

Data da revisão: 2026-11-03.

## Resultado

O modelo do backend é compatível com Supabase Auth, PostgreSQL, Storage e Data API. A API Express usa uma conexão PostgreSQL privilegiada como camada canônica; por isso, autenticação e autorização são verificadas no backend. RLS e grants protegem acessos diretos feitos com os papéis `anon` e `authenticated`. A chave `service_role` é usada somente no servidor para Storage e nunca deve chegar ao frontend.

As migrations incrementais corrigem a segurança sem apagar ou transformar dados existentes.

## Matriz de acesso

| Papel | Acesso permitido |
|---|---|
| `anon` | Leitura de perfis públicos sem telefone/role/status, empresas ativas, vagas e serviços publicados, mídias publicadas, avaliações, skills e portfólio público. |
| `authenticated` ativo | Tudo que `anon` lê, mais recursos próprios ou dos quais participa. Escritas são limitadas por coluna e RLS. |
| usuário bloqueado | Sem acesso via Data API ou Storage; o middleware da API também bloqueia o token. |
| administrador | Administração pela API Express e leitura/alteração autorizada pelas políticas administrativas. |
| `service_role` | Uso exclusivo do backend; ignora RLS e por isso deve permanecer como secret. |

## Correções implementadas

- Listagens públicas sempre forçam `published`; filtros enviados pelo cliente não expõem `draft` ou `paused`.
- PATCH de vaga/serviço não aplica defaults nem aceita troca indireta de empresa/status.
- Publicação e mudança de status exigem a permissão aprovada correspondente.
- Relações são validadas por RLS: vaga/empresa/autor, candidatura/vaga/candidato, serviço/solicitação/prestador e avaliação/solicitação.
- Candidatos não podem alterar livremente o processo seletivo; somente cancelam a própria candidatura.
- Máquinas de estado são validadas também no PostgreSQL para vagas, serviços, candidaturas, solicitações de serviço e permissões.
- Contas bloqueadas são barradas por política restritiva em todas as tabelas e em `storage.objects`.
- Grants amplos foram trocados por operações e colunas mínimas.
- Metadados do Storage só podem ser listados/manipulados pelo dono; currículos continuam privados.
- Uploads validam assinatura binária, desfazem o objeto se a gravação de negócio falhar e removem a mídia ao excluir seu registro.
- Foram adicionados índices para FKs não cobertas e as buscas agora usam as mesmas expressões dos índices trigram.
- Perfil público não retorna telefone, role, status ou `deleted_at`.
- Há rollback manual documentado e sem exclusão de dados/tabelas.

## Pendências operacionais

1. Preencher localmente `DATABASE_URL` com a senha real e `SUPABASE_SECRET_KEY`; esses dois segredos não foram gravados no repositório.
2. Configurar URL de redirecionamento do Auth e SMTP real para confirmação e recuperação de senha.
3. Fazer o teste integrado autenticado dos fluxos Auth → API → banco → Storage quando o `.env` estiver completo.

As cinco migrations locais estão aplicadas e sincronizadas no projeto remoto `LG_Vagas`. Todas as 23 tabelas públicas têm RLS; os cinco buckets existem; leituras públicas de `profiles`, `jobs` e `services` retornam HTTP 200; colunas privadas e tabelas legadas retornam 401. Security e Performance Advisors não apresentam itens em nível `warn` ou `error`.

## Aplicação e rollback

Consulte `supabase/README.md`. O forward está em `supabase/migrations/20261104001415_harden_permissions_and_indexes.sql`; o rollback emergencial correspondente está em `supabase/rollbacks/20261104001415_harden_permissions_and_indexes.down.sql`.
