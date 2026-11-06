-- Rollback não destrutivo da proteção aplicada às tabelas legadas.
begin;

drop index if exists public.vagas_empregador_id_idx;

alter table public.usuarios disable row level security;
alter table public.informacoes_usuarios disable row level security;
alter table public.vagas disable row level security;

comment on table public.usuarios is null;
comment on table public.informacoes_usuarios is null;
comment on table public.vagas is null;

commit;
