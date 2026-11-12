-- Historical migration exported unchanged from supabase_migrations.schema_migrations.
-- Remove avisos estruturais dos advisors sem alterar dados ou a API observável.
alter extension pg_trgm set schema extensions;
create policy legacy_deny_all on public.usuarios as restrictive for all to anon,authenticated
using(false) with check(false);
create policy legacy_deny_all on public.informacoes_usuarios as restrictive for all to anon,authenticated
using(false) with check(false);
create policy legacy_deny_all on public.vagas as restrictive for all to anon,authenticated
using(false) with check(false);
drop policy if exists applications_candidate_cancel on public.applications;
drop policy if exists applications_manager_update on public.applications;
create policy applications_authorized_update on public.applications for update to authenticated
using(
  (candidate_id=(select auth.uid()) and status not in('approved','rejected','cancelled'))
  or private.is_admin()
  or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid()))
)
with check(
  (candidate_id=(select auth.uid()) and status='cancelled')
  or private.is_admin()
  or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid()))
);
drop policy if exists portfolio_owner_all on public.portfolio_items;
create policy portfolio_owner_insert on public.portfolio_items for insert to authenticated
with check(user_id=(select auth.uid()));
create policy portfolio_owner_update on public.portfolio_items for update to authenticated
using(user_id=(select auth.uid())) with check(user_id=(select auth.uid()));
create policy portfolio_owner_delete on public.portfolio_items for delete to authenticated
using(user_id=(select auth.uid()));
drop policy if exists profile_skills_public_read on public.profile_skills;
drop policy if exists profile_skills_owner_all on public.profile_skills;
create policy profile_skills_public_read on public.profile_skills for select to anon,authenticated
using(
  profile_id=(select auth.uid())
  or exists(
    select 1 from public.profiles p
    where p.id=profile_id and p.profile_visibility='public' and p.account_status='active' and p.deleted_at is null
  )
);
create policy profile_skills_owner_insert on public.profile_skills for insert to authenticated
with check(profile_id=(select auth.uid()));
create policy profile_skills_owner_update on public.profile_skills for update to authenticated
using(profile_id=(select auth.uid())) with check(profile_id=(select auth.uid()));
create policy profile_skills_owner_delete on public.profile_skills for delete to authenticated
using(profile_id=(select auth.uid()));
drop policy if exists service_media_owner_all on public.service_media;
create policy service_media_owner_insert on public.service_media for insert to authenticated
with check(exists(select 1 from public.services s where s.id=service_id and (s.provider_id=(select auth.uid()) or private.is_admin())));
create policy service_media_owner_update on public.service_media for update to authenticated
using(exists(select 1 from public.services s where s.id=service_id and (s.provider_id=(select auth.uid()) or private.is_admin())))
with check(exists(select 1 from public.services s where s.id=service_id and (s.provider_id=(select auth.uid()) or private.is_admin())));
create policy service_media_owner_delete on public.service_media for delete to authenticated
using(exists(select 1 from public.services s where s.id=service_id and (s.provider_id=(select auth.uid()) or private.is_admin())));
drop policy if exists service_requests_client_cancel on public.service_requests;
drop policy if exists service_requests_provider_update on public.service_requests;
drop policy if exists service_requests_admin_update on public.service_requests;
create policy service_requests_authorized_update on public.service_requests for update to authenticated
using(
  (client_id=(select auth.uid()) and status in('requested','accepted','in_progress'))
  or (provider_id=(select auth.uid()) and status not in('rejected','completed','cancelled'))
  or private.is_admin()
)
with check(
  (client_id=(select auth.uid()) and status='cancelled')
  or provider_id=(select auth.uid())
  or private.is_admin()
);
