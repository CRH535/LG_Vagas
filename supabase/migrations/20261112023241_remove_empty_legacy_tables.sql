-- User approved these exact three tables on 11/11/2026 (America/Sao_Paulo).
-- Target project: LG_Vagas (xvkowermbihkqslcgwzo).
-- Scoped backup, empty counts and dependency checks were revalidated before apply.
-- No Auth/Storage schema changes; no data migration is needed while targets are empty.
begin;
set local lock_timeout='3s';
lock table public.usuarios,public.informacoes_usuarios,public.vagas in access exclusive mode;
do $$
begin
 if exists(select 1 from public.usuarios)
 or exists(select 1 from public.informacoes_usuarios)
 or exists(select 1 from public.vagas) then
  raise exception 'Legacy tables contain data. Abort cleanup and audit migration requirements.' using errcode='55000';
 end if;
end $$;
-- Children first; RESTRICT aborts if any dependency outside the approved scope remains.
drop table public.informacoes_usuarios restrict;
drop table public.vagas restrict;
drop table public.usuarios restrict;
commit;
