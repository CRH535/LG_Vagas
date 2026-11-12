-- Incremental expansion of the verified public schema. Existing rows and legacy tables are preserved.
-- Tested against a restored schema before remote application. No application startup DDL.
begin;
alter table public.profiles
  add column area varchar(90), add column linkedin_url varchar(300), add column website varchar(500),
  add column experiences jsonb not null default '[]', add column education jsonb not null default '[]',
  add column competencies jsonb not null default '[]', add column certifications jsonb not null default '[]',
  add column projects jsonb not null default '[]',
  add constraint profiles_professional_arrays check (
    jsonb_typeof(experiences)='array' and jsonb_typeof(education)='array' and
    jsonb_typeof(competencies)='array' and jsonb_typeof(certifications)='array' and jsonb_typeof(projects)='array'
    and jsonb_path_query_array(experiences,'$[*] ? (@.type() != "string")')='[]'::jsonb
    and jsonb_path_query_array(education,'$[*] ? (@.type() != "string")')='[]'::jsonb
    and jsonb_path_query_array(competencies,'$[*] ? (@.type() != "string")')='[]'::jsonb
    and jsonb_path_query_array(certifications,'$[*] ? (@.type() != "string")')='[]'::jsonb
    and jsonb_path_query_array(projects,'$[*] ? (@.type() != "string")')='[]'::jsonb
    and octet_length(experiences::text)<=30000 and octet_length(education::text)<=24000
    and octet_length(competencies::text)<=12000 and octet_length(certifications::text)<=24000
    and octet_length(projects::text)<=30000
  );
alter table public.profiles alter column professional_title type varchar(200);
-- New accounts are private until their owner explicitly publishes the portfolio.
alter table public.profiles alter column profile_visibility set default 'restricted';
alter table public.jobs add column company_name varchar(200) not null default '',
  add column salary_label varchar(60), add column moderation_blocked boolean not null default false;
update public.jobs j set company_name=c.trade_name from public.companies c where j.company_id=c.id and j.company_name='';
alter table public.services add column provider_name varchar(150) not null default '',
  add column price_label varchar(80), add column moderation_blocked boolean not null default false;
update public.services s set provider_name=p.full_name from public.profiles p where p.id=s.provider_id and s.provider_name='';
-- The existing application form has no resume submission; private PDFs are not attached automatically.
alter table public.applications alter column resume_path drop not null;
create table public.resumes (
  user_id uuid primary key references public.profiles(id) on delete cascade,
  content bytea not null check(octet_length(content) between 5 and 2097152 and substring(content from 1 for 5)=decode('255044462d','hex')),
  updated_at timestamptz not null default now()
);
alter table public.resumes enable row level security;
revoke all on public.resumes from public,anon,authenticated;
grant select,insert,update,delete on public.resumes to authenticated;
create policy resumes_select on public.resumes for select to authenticated using(user_id=(select auth.uid()) and (select private.is_active_user()));
create policy resumes_insert on public.resumes for insert to authenticated with check(user_id=(select auth.uid()) and (select private.is_active_user()));
create policy resumes_update on public.resumes for update to authenticated using(user_id=(select auth.uid()) and (select private.is_active_user())) with check(user_id=(select auth.uid()) and (select private.is_active_user()));
create policy resumes_delete on public.resumes for delete to authenticated using(user_id=(select auth.uid()) and (select private.is_active_user()));

-- Only internal helpers are SECURITY DEFINER; no general privileged SQL endpoint is exposed.
create or replace function private.is_active_user() returns boolean language sql stable security definer set search_path='' as $$
 select exists(select 1 from public.profiles where id=(select auth.uid()) and account_status='active' and deleted_at is null)
 and exists(select 1 from auth.sessions where id=nullif(auth.jwt()->>'session_id','')::uuid and user_id=(select auth.uid()));
$$;
create or replace function private.is_admin() returns boolean language sql stable security definer set search_path='' as $$
 select private.is_active_user() and exists(select 1 from public.profiles where id=(select auth.uid()) and role='administrador');
$$;
create or replace function private.can_publish(kind text) returns boolean language sql stable security definer set search_path='' as $$
 select private.is_active_user() and (private.is_admin() or exists(select 1 from public.access_requests
 where user_id=(select auth.uid()) and permission=kind and status='aprovada'));
$$;
revoke all on function private.can_publish(text) from public;
grant execute on function private.can_publish(text) to authenticated;

-- Keep privileges explicit. Protected columns cannot be changed even via the Data API.
revoke all on public.profiles,public.access_requests,public.companies,public.jobs,public.applications,
  public.saved_jobs,public.services,public.service_requests from anon,authenticated;
grant select(id,full_name,city,bio,professional_title,role,account_status,profile_visibility,created_at,updated_at,deleted_at,
  area,linkedin_url,website,experiences,education,competencies,certifications,projects) on public.profiles to anon,authenticated;
grant update(full_name,city,bio,professional_title,profile_visibility,updated_at,area,linkedin_url,website,
  experiences,education,competencies,certifications,projects,account_status,deleted_at) on public.profiles to authenticated;
grant select on public.companies,public.jobs,public.services to anon,authenticated;
grant insert on public.companies,public.jobs,public.services,public.access_requests,public.applications,
  public.saved_jobs,public.service_requests to authenticated;
grant select on public.access_requests,public.applications,public.saved_jobs,public.service_requests to authenticated;
grant update(legal_name,trade_name,description,logo_url,website,email,phone,city,state) on public.companies to authenticated;
grant update(title,description,category,employment_type,work_model,city,state,salary_min,salary_max,show_salary,
  experience_level,requirements,benefits,openings,application_deadline,status,company_name,salary_label,moderation_blocked,deleted_at) on public.jobs to authenticated;
grant update(title,category,description,starting_price,billing_type,city,state,remote_available,availability,status,
  provider_name,price_label,moderation_blocked,deleted_at) on public.services to authenticated;
grant update(justification,status,reviewed_by,decision_reason,requested_at,decided_at) on public.access_requests to authenticated;
grant update(status) on public.applications,public.service_requests to authenticated;
grant delete on public.saved_jobs to authenticated;

-- Enforce immutable identities, permission decisions and moderation in the database.
create or replace function private.guard_portal_write() returns trigger language plpgsql set search_path='' as $$
begin
 if tg_table_name='profiles' then
   if new.id is distinct from old.id or (new.role is distinct from old.role and current_user in('anon','authenticated')) then
     raise exception 'Protected identity or role' using errcode='42501';
   end if;
   if (new.account_status is distinct from old.account_status or new.deleted_at is distinct from old.deleted_at) and not private.is_admin() then
     raise exception 'Only administrators can change account state' using errcode='42501';
   end if;
 elsif tg_table_name='access_requests' then
   if tg_op='INSERT' and (new.user_id<>auth.uid() or new.status<>'pendente' or new.reviewed_by is not null or new.decided_at is not null or new.decision_reason is not null) then
     raise exception 'Invalid permission request' using errcode='42501';
   elsif tg_op='UPDATE' then
     if new.user_id<>old.user_id or new.permission<>old.permission then raise exception 'Immutable request owner' using errcode='42501'; end if;
     if private.is_admin() then
       if new.status<>old.status then new.reviewed_by:=auth.uid(); new.decided_at:=now(); end if;
     elsif new.user_id<>auth.uid() or old.status not in('rejeitada','revogada') or new.status<>'pendente'
       or new.reviewed_by is not null or new.decided_at is not null or new.decision_reason is not null then
       raise exception 'Only administrators decide permissions' using errcode='42501';
     end if;
   end if;
 elsif tg_table_name='jobs' then
   if tg_op='INSERT' then
     if new.author_id<>auth.uid() or not private.can_publish('publicar_vaga') or new.moderation_blocked or new.deleted_at is not null then
       raise exception 'Not allowed to publish' using errcode='42501'; end if;
   elsif new.author_id<>old.author_id or new.company_id<>old.company_id then
     raise exception 'Immutable employer' using errcode='42501';
   elsif not private.is_admin() and (new.moderation_blocked is distinct from old.moderation_blocked
     or (old.moderation_blocked and new.status='published') or (old.deleted_at is not null and new.deleted_at is null)) then
     raise exception 'Moderation is protected' using errcode='42501';
   end if;
   if new.status='published' and not private.can_publish('publicar_vaga') then raise exception 'Publication permission required' using errcode='42501'; end if;
   if not exists(select 1 from public.companies c where c.id=new.company_id and c.owner_id=new.author_id and c.deleted_at is null) then
     raise exception 'Company belongs to another employer' using errcode='42501'; end if;
 elsif tg_table_name='services' then
   if tg_op='INSERT' then
     if new.provider_id<>auth.uid() or not private.can_publish('publicar_servico') or new.moderation_blocked or new.deleted_at is not null then
       raise exception 'Not allowed to publish' using errcode='42501'; end if;
   elsif new.provider_id<>old.provider_id then raise exception 'Immutable provider' using errcode='42501';
   elsif not private.is_admin() and (new.moderation_blocked is distinct from old.moderation_blocked
     or (old.moderation_blocked and new.status='published') or (old.deleted_at is not null and new.deleted_at is null)) then
     raise exception 'Moderation is protected' using errcode='42501';
   end if;
   if new.status='published' and not private.can_publish('publicar_servico') then raise exception 'Publication permission required' using errcode='42501'; end if;
 elsif tg_table_name='applications' then
   if tg_op='INSERT' and (new.candidate_id<>auth.uid() or new.status<>'submitted' or not exists(select 1 from public.jobs j
     where j.id=new.job_id and j.status='published' and j.deleted_at is null and j.author_id<>auth.uid()
       and (j.application_deadline is null or j.application_deadline>=current_date))) then
     raise exception 'Invalid application' using errcode='42501'; end if;
 elsif tg_table_name='service_requests' then
   if tg_op='INSERT' and (new.client_id<>auth.uid() or new.status<>'requested' or new.client_id=new.provider_id
     or not exists(select 1 from public.services s where s.id=new.service_id and s.provider_id=new.provider_id and s.status='published' and s.deleted_at is null)) then
     raise exception 'Invalid service recipient' using errcode='42501'; end if;
 end if;
 return new;
end; $$;
revoke all on function private.guard_portal_write() from public,anon,authenticated;
create trigger guard_portal_write before update on public.profiles for each row execute function private.guard_portal_write();
create trigger guard_portal_write before insert or update on public.access_requests for each row execute function private.guard_portal_write();
create trigger guard_portal_write before insert or update on public.jobs for each row execute function private.guard_portal_write();
create trigger guard_portal_write before insert or update on public.services for each row execute function private.guard_portal_write();
create trigger guard_portal_write before insert or update on public.applications for each row execute function private.guard_portal_write();
create trigger guard_portal_write before insert or update on public.service_requests for each row execute function private.guard_portal_write();

-- Replace only policies incompatible with the verified interface. Other policies remain in place.
drop policy profiles_own_update on public.profiles;
create policy profiles_own_update on public.profiles for update to authenticated
 using(id=(select auth.uid()) or private.is_admin()) with check(id=(select auth.uid()) or private.is_admin());
-- Private phone is deliberately not granted to public or other authenticated users.
create policy profiles_admin_read on public.profiles for select to authenticated using(private.is_admin());
create policy access_requests_resubmit on public.access_requests for update to authenticated
 using(user_id=(select auth.uid()) and status in('rejeitada','revogada'))
 with check(user_id=(select auth.uid()) and status='pendente');
-- Existing policies require an approved request; administrators are also employers.
create policy jobs_admin_insert on public.jobs for insert to authenticated with check(private.is_admin() and author_id=(select auth.uid()));
create policy services_admin_insert on public.services for insert to authenticated with check(private.is_admin() and provider_id=(select auth.uid()));

-- Existing insert policy had the tautology s.provider_id=s.provider_id.
drop policy service_requests_client_insert on public.service_requests;
create policy service_requests_client_insert on public.service_requests for insert to authenticated
 with check(client_id=(select auth.uid()) and client_id<>provider_id and status='requested' and exists(
   select 1 from public.services s where s.id=service_requests.service_id and s.provider_id=service_requests.provider_id and s.status='published' and s.deleted_at is null));

-- UI supports submitted -> under_review -> approved/rejected, and requested -> in_progress -> completed.
create or replace function private.enforce_status_transition() returns trigger language plpgsql set search_path='' as $$
declare allowed boolean := false;
begin
 if tg_op='UPDATE' and old.status is distinct from new.status then
   allowed := case tg_table_name
    when 'access_requests' then (old.status='pendente' and new.status in('aprovada','rejeitada')) or (old.status='aprovada' and new.status='revogada') or (old.status in('rejeitada','revogada') and new.status='pendente')
    when 'jobs' then (old.status='draft' and new.status in('published','cancelled')) or (old.status='published' and new.status in('paused','closed','cancelled')) or (old.status='paused' and new.status in('published','closed','cancelled'))
    when 'services' then (old.status='draft' and new.status in('published','closed')) or (old.status='published' and new.status in('paused','closed')) or (old.status='paused' and new.status in('published','closed'))
    when 'applications' then (old.status='submitted' and new.status in('under_review','rejected','cancelled')) or (old.status='under_review' and new.status in('selected','interview','approved','rejected','cancelled')) or (old.status='selected' and new.status in('interview','approved','rejected','cancelled')) or (old.status='interview' and new.status in('approved','rejected','cancelled'))
    when 'service_requests' then (old.status='requested' and new.status in('accepted','in_progress','rejected','cancelled')) or (old.status='accepted' and new.status in('in_progress','cancelled')) or (old.status='in_progress' and new.status in('completed','cancelled'))
    else false end;
   if not allowed then raise exception 'Invalid status transition' using errcode='23514'; end if;
 end if;
 if tg_table_name='jobs' then
   if new.status='published' and new.published_at is null then new.published_at:=now(); end if;
   if new.status in('closed','cancelled') then new.closed_at:=coalesce(new.closed_at,now()); end if;
 elsif tg_table_name='services' then
   if new.status='published' and new.published_at is null then new.published_at:=now(); end if;
 elsif tg_table_name='service_requests' then
   if new.status='completed' then new.completed_at:=coalesce(new.completed_at,now()); end if;
 end if;
 return new;
end; $$;

-- Runtime login has no inherited access until the backend selects a request-scoped role.
do $$ begin
 if not exists(select 1 from pg_roles where rolname='lgvagas_runtime') then
   create role lgvagas_runtime nologin noinherit nosuperuser nocreatedb nocreaterole noreplication nobypassrls;
 end if;
end $$;
grant anon,authenticated to lgvagas_runtime;
revoke all on function private.enforce_status_transition() from public,anon,authenticated;
notify pgrst, 'reload schema';
commit;
