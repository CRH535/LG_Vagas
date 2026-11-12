begin;
-- Restricted helpers avoid jobs <-> applications RLS recursion and return only membership.
create function private.has_application(target_job uuid) returns boolean
language sql stable security definer set search_path='' as $$
  select private.is_active_user() and exists(select 1 from public.applications
    where job_id=target_job and candidate_id=(select auth.uid()));
$$;
create function private.has_service_request(target_service uuid) returns boolean
language sql stable security definer set search_path='' as $$
  select private.is_active_user() and exists(select 1 from public.service_requests
    where service_id=target_service and client_id=(select auth.uid()));
$$;
revoke all on function private.has_application(uuid),private.has_service_request(uuid) from public,anon;
grant execute on function private.has_application(uuid),private.has_service_request(uuid) to authenticated;
create policy jobs_candidate_history on public.jobs for select to authenticated
  using(private.has_application(id));
create policy services_client_history on public.services for select to authenticated
  using(private.has_service_request(id));
notify pgrst,'reload schema';
commit;
