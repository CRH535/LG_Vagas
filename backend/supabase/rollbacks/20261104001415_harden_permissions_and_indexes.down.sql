-- Rollback emergencial da migration 20261104001415.
-- Ele restaura as políticas/grants anteriores e, portanto, remove proteções de segurança.
begin;

do $$
declare target_table text;
begin
  foreach target_table in array array[
    'profiles','access_requests','companies','jobs','applications','application_status_history',
    'saved_jobs','services','service_media','service_requests','reviews','skills','profile_skills',
    'portfolio_items','conversations','conversation_participants','messages','notifications',
    'user_preferences','audit_logs'
  ] loop
    execute format('drop policy if exists active_authenticated_only on public.%I',target_table);
  end loop;
end;
$$;

drop policy if exists active_authenticated_only on storage.objects;
drop policy if exists own_assets_select on storage.objects;
drop policy if exists own_assets_insert on storage.objects;
drop policy if exists own_assets_update on storage.objects;
drop policy if exists own_assets_delete on storage.objects;
create policy public_assets_read on storage.objects for select to anon,authenticated
  using(bucket_id in('avatars','covers','portfolio','service-media'));
create policy own_assets_insert on storage.objects for insert to authenticated
  with check(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_update on storage.objects for update to authenticated
  using((storage.foldername(name))[1]=(select auth.uid())::text)
  with check((storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_delete on storage.objects for delete to authenticated
  using((storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_resume_read on storage.objects for select to authenticated
  using(bucket_id='resumes' and (storage.foldername(name))[1]=(select auth.uid())::text);

drop policy if exists profiles_public_read on public.profiles;
create policy profiles_public_read on public.profiles for select to anon,authenticated
  using(deleted_at is null and account_status='active' and (profile_visibility='public' or id=(select auth.uid()) or private.is_admin()));
drop policy if exists companies_public_read on public.companies;
create policy companies_public_read on public.companies for select to anon,authenticated using(deleted_at is null and status='active');
drop policy if exists companies_owner_insert on public.companies;
create policy companies_owner_insert on public.companies for insert to authenticated with check(owner_id=(select auth.uid()));
drop policy if exists companies_owner_update on public.companies;
create policy companies_owner_update on public.companies for update to authenticated
  using(owner_id=(select auth.uid()) or private.is_admin()) with check(owner_id=(select auth.uid()) or private.is_admin());

drop policy if exists jobs_author_insert on public.jobs;
create policy jobs_author_insert on public.jobs for insert to authenticated
  with check(author_id=(select auth.uid()) and exists(select 1 from public.access_requests where user_id=(select auth.uid()) and permission='publicar_vaga' and status='aprovada'));
drop policy if exists jobs_author_update on public.jobs;
create policy jobs_author_update on public.jobs for update to authenticated
  using(author_id=(select auth.uid()) or private.is_admin()) with check(author_id=(select auth.uid()) or private.is_admin());

drop policy if exists applications_candidate_insert on public.applications;
create policy applications_candidate_insert on public.applications for insert to authenticated with check(candidate_id=(select auth.uid()));
drop policy if exists applications_candidate_cancel on public.applications;
drop policy if exists applications_manager_update on public.applications;
create policy applications_authorized_update on public.applications for update to authenticated
  using(candidate_id=(select auth.uid()) or private.is_admin() or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid())))
  with check(candidate_id=(select auth.uid()) or private.is_admin() or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid())));

drop policy if exists services_provider_insert on public.services;
create policy services_provider_insert on public.services for insert to authenticated
  with check(provider_id=(select auth.uid()) and exists(select 1 from public.access_requests where user_id=(select auth.uid()) and permission='publicar_servico' and status='aprovada'));
drop policy if exists services_provider_update on public.services;
create policy services_provider_update on public.services for update to authenticated
  using(provider_id=(select auth.uid()) or private.is_admin()) with check(provider_id=(select auth.uid()) or private.is_admin());

drop policy if exists service_requests_client_insert on public.service_requests;
create policy service_requests_client_insert on public.service_requests for insert to authenticated with check(client_id=(select auth.uid()));
drop policy if exists service_requests_client_cancel on public.service_requests;
drop policy if exists service_requests_provider_update on public.service_requests;
drop policy if exists service_requests_admin_update on public.service_requests;
create policy service_requests_participants_update on public.service_requests for update to authenticated
  using(client_id=(select auth.uid()) or provider_id=(select auth.uid()) or private.is_admin())
  with check(client_id=(select auth.uid()) or provider_id=(select auth.uid()) or private.is_admin());

drop policy if exists reviews_author_insert on public.reviews;
create policy reviews_author_insert on public.reviews for insert to authenticated
  with check(author_id=(select auth.uid()) and exists(select 1 from public.service_requests r where r.id=service_request_id and r.client_id=(select auth.uid()) and r.status='completed'));
drop policy if exists messages_participant_update on public.messages;
create policy messages_participant_update on public.messages for update to authenticated
  using(private.is_conversation_participant(conversation_id)) with check(private.is_conversation_participant(conversation_id));

do $$
declare target_table text;
begin
  foreach target_table in array array[
    'profiles','access_requests','companies','jobs','applications','services','service_requests',
    'reviews','portfolio_items','conversations','user_preferences'
  ] loop
    execute format('drop trigger if exists set_updated_at on public.%I',target_table);
  end loop;
end;
$$;
drop trigger if exists jobs_status_transition on public.jobs;
drop trigger if exists access_requests_status_transition on public.access_requests;
drop trigger if exists services_status_transition on public.services;
drop trigger if exists applications_status_transition on public.applications;
drop trigger if exists service_requests_status_transition on public.service_requests;
drop function if exists private.set_updated_at();
drop function if exists private.enforce_status_transition();
drop function if exists private.is_active_user();

drop index if exists public.access_requests_reviewed_by_idx;
drop index if exists public.jobs_company_idx;
drop index if exists public.application_history_changed_by_idx;
drop index if exists public.saved_jobs_job_idx;
drop index if exists public.service_requests_service_idx;
drop index if exists public.reviews_author_idx;
drop index if exists public.profile_skills_skill_idx;
drop index if exists public.messages_sender_idx;
drop index if exists public.audit_logs_admin_idx;
drop index if exists public.profiles_search_idx;

revoke all privileges on table
  public.profiles,public.access_requests,public.companies,public.jobs,public.applications,
  public.application_status_history,public.saved_jobs,public.services,public.service_media,
  public.service_requests,public.reviews,public.skills,public.profile_skills,public.portfolio_items,
  public.conversations,public.conversation_participants,public.messages,public.notifications,
  public.user_preferences,public.audit_logs
from anon,authenticated;
grant select on public.profiles,public.companies,public.jobs,public.services,public.service_media,
  public.reviews,public.skills,public.profile_skills,public.portfolio_items to anon,authenticated;
grant select,insert,update,delete on public.profiles,public.access_requests,public.companies,public.jobs,
  public.applications,public.application_status_history,public.saved_jobs,public.services,public.service_media,
  public.service_requests,public.reviews,public.skills,public.profile_skills,public.portfolio_items,
  public.conversations,public.conversation_participants,public.messages,public.notifications,
  public.user_preferences,public.audit_logs to authenticated;

commit;
