-- Exposed RPCs run as the caller; only the private administrator-checked helpers
-- have elevated rights. No privileged authenticated function stays in public.
alter function public.admin_set_account_state(uuid,boolean) set schema private;
alter function public.admin_begin_account_deletion(uuid) set schema private;

create function public.admin_set_account_state(target uuid, reactivate boolean) returns integer
language sql security invoker set search_path='' as $$ select private.admin_set_account_state(target,reactivate) $$;
revoke all on function public.admin_set_account_state(uuid,boolean) from public,anon;
grant execute on function public.admin_set_account_state(uuid,boolean) to authenticated;

create function public.admin_begin_account_deletion(target uuid) returns jsonb
language sql security invoker set search_path='' as $$ select private.admin_begin_account_deletion(target) $$;
revoke all on function public.admin_begin_account_deletion(uuid) from public,anon;
grant execute on function public.admin_begin_account_deletion(uuid) to authenticated;
