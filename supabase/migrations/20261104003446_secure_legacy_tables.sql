-- Historical migration exported unchanged from supabase_migrations.schema_migrations.
-- Preserva as tabelas do protótipo antigo, mas as remove da superfície da Data API.
-- Elas estavam vazias em 2026-11-03 e não são usadas pelo backend Node atual.
alter table public.usuarios enable row level security;
alter table public.informacoes_usuarios enable row level security;
alter table public.vagas enable row level security;
revoke all privileges on table public.usuarios,public.informacoes_usuarios,public.vagas from anon,authenticated;
create index if not exists vagas_empregador_id_idx on public.vagas(empregador_id);
comment on table public.usuarios is 'LEGACY: tabela do protótipo anterior; não usar em novas integrações.';
comment on table public.informacoes_usuarios is 'LEGACY: tabela do protótipo anterior; não usar em novas integrações.';
comment on table public.vagas is 'LEGACY: tabela do protótipo anterior; use public.jobs no backend atual.';
