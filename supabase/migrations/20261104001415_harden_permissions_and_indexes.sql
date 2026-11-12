-- Historical migration exported unchanged from supabase_migrations.schema_migrations.
-- Hardening incremental: mantém dados existentes e pode ser revertido sem apagar tabelas.

-- Índices ausentes em FKs e índice compatível com a busca textual do backend.
create index if not exists access_requests_reviewed_by_idx on public.access_requests(reviewed_by) where reviewed_by is not null;
create index if not exists jobs_company_idx on public.jobs(company_id);
create index if not exists application_history_changed_by_idx on public.application_status_history(changed_by) where changed_by is not null;
create index if not exists saved_jobs_job_idx on public.saved_jobs(job_id);
create index if not exists service_requests_service_idx on public.service_requests(service_id);
create index if not exists reviews_author_idx on public.reviews(author_id);
create index if not exists profile_skills_skill_idx on public.profile_skills(skill_id);
create index if not exists messages_sender_idx on public.messages(sender_id);
create index if not exists audit_logs_admin_idx on public.audit_logs(admin_id);
create index if not exists profiles_search_idx on public.profiles using gin((full_name || ' ' || coalesce(professional_title,'')) gin_trgm_ops);
-- Conta bloqueada não pode contornar o Express chamando PostgREST/Storage diretamente.
create or replace function private.is_active_user() returns boolean
language sql stable security definer set search_path=''
as $$
  select exists(
    select 1 from public.profiles
    where id=(select auth.uid()) and account_status='active' and deleted_at is null
  );
$$;
revoke all on function private.is_active_user() from public, anon, service_role;
grant usage on schema private to authenticated;
grant execute on function private.is_active_user() to authenticated;
do $$
declare
  target_table text;
begin
  foreach target_table in array array[
    'profiles','access_requests','companies','jobs','applications','application_status_history',
    'saved_jobs','services','service_media','service_requests','reviews','skills','profile_skills',
    'portfolio_items','conversations','conversation_participants','messages','notifications',
    'user_preferences','audit_logs'
  ] loop
    execute format('drop policy if exists active_authenticated_only on public.%I', target_table);
    execute format(
      'create policy active_authenticated_only on public.%I as restrictive for all to authenticated using ((select private.is_active_user())) with check ((select private.is_active_user()))',
      target_table
    );
  end loop;
end;
$$;
-- Relações e mutações que as políticas antigas deixavam amplas demais.
drop policy if exists profiles_public_read on public.profiles;
create policy profiles_public_read on public.profiles for select to anon,authenticated
using(
  deleted_at is null and (
    (account_status='active' and profile_visibility='public')
    or id=(select auth.uid())
    or private.is_admin()
  )
);
drop policy if exists companies_public_read on public.companies;
create policy companies_public_read on public.companies for select to anon,authenticated
using(deleted_at is null and (status='active' or owner_id=(select auth.uid()) or private.is_admin()));
drop policy if exists companies_owner_insert on public.companies;
create policy companies_owner_insert on public.companies for insert to authenticated
with check(owner_id=(select auth.uid()) and status='active' and deleted_at is null);
drop policy if exists companies_owner_update on public.companies;
create policy companies_owner_update on public.companies for update to authenticated
using(owner_id=(select auth.uid()) or private.is_admin())
with check(owner_id=(select auth.uid()) or private.is_admin());
drop policy if exists jobs_author_insert on public.jobs;
create policy jobs_author_insert on public.jobs for insert to authenticated
with check(
  author_id=(select auth.uid())
  and deleted_at is null
  and exists(
    select 1 from public.companies c
    where c.id=company_id and c.owner_id=(select auth.uid()) and c.status='active' and c.deleted_at is null
  )
  and exists(
    select 1 from public.access_requests a
    where a.user_id=(select auth.uid()) and a.permission='publicar_vaga' and a.status='aprovada'
  )
);
drop policy if exists jobs_author_update on public.jobs;
create policy jobs_author_update on public.jobs for update to authenticated
using(author_id=(select auth.uid()) or private.is_admin())
with check(
  private.is_admin()
  or (
    author_id=(select auth.uid())
    and exists(
      select 1 from public.companies c
      where c.id=company_id and c.owner_id=(select auth.uid()) and c.deleted_at is null
    )
    and (
      status<>'published'
      or exists(
        select 1 from public.access_requests a
        where a.user_id=(select auth.uid()) and a.permission='publicar_vaga' and a.status='aprovada'
      )
    )
  )
);
drop policy if exists applications_candidate_insert on public.applications;
create policy applications_candidate_insert on public.applications for insert to authenticated
with check(
  candidate_id=(select auth.uid())
  and status='submitted'
  and exists(
    select 1 from public.jobs j
    where j.id=job_id and j.status='published' and j.deleted_at is null
      and (j.application_deadline is null or j.application_deadline>=current_date)
      and j.author_id<>(select auth.uid())
  )
);
drop policy if exists applications_authorized_update on public.applications;
drop policy if exists applications_candidate_cancel on public.applications;
create policy applications_candidate_cancel on public.applications for update to authenticated
using(candidate_id=(select auth.uid()) and status not in('approved','rejected','cancelled'))
with check(candidate_id=(select auth.uid()) and status='cancelled');
drop policy if exists applications_manager_update on public.applications;
create policy applications_manager_update on public.applications for update to authenticated
using(
  private.is_admin()
  or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid()))
)
with check(
  private.is_admin()
  or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid()))
);
drop policy if exists services_provider_insert on public.services;
create policy services_provider_insert on public.services for insert to authenticated
with check(
  provider_id=(select auth.uid()) and deleted_at is null
  and exists(
    select 1 from public.access_requests a
    where a.user_id=(select auth.uid()) and a.permission='publicar_servico' and a.status='aprovada'
  )
);
drop policy if exists services_provider_update on public.services;
create policy services_provider_update on public.services for update to authenticated
using(provider_id=(select auth.uid()) or private.is_admin())
with check(
  private.is_admin()
  or (
    provider_id=(select auth.uid())
    and (
      status<>'published'
      or exists(
        select 1 from public.access_requests a
        where a.user_id=(select auth.uid()) and a.permission='publicar_servico' and a.status='aprovada'
      )
    )
  )
);
drop policy if exists service_requests_client_insert on public.service_requests;
create policy service_requests_client_insert on public.service_requests for insert to authenticated
with check(
  client_id=(select auth.uid()) and client_id<>provider_id and status='requested'
  and exists(
    select 1 from public.services s
    where s.id=service_id and s.provider_id=provider_id and s.status='published' and s.deleted_at is null
  )
);
drop policy if exists service_requests_participants_update on public.service_requests;
drop policy if exists service_requests_client_cancel on public.service_requests;
create policy service_requests_client_cancel on public.service_requests for update to authenticated
using(client_id=(select auth.uid()) and status in('requested','accepted','in_progress'))
with check(client_id=(select auth.uid()) and status='cancelled');
drop policy if exists service_requests_provider_update on public.service_requests;
create policy service_requests_provider_update on public.service_requests for update to authenticated
using(provider_id=(select auth.uid()) and status not in('rejected','completed','cancelled'))
with check(provider_id=(select auth.uid()));
drop policy if exists service_requests_admin_update on public.service_requests;
create policy service_requests_admin_update on public.service_requests for update to authenticated
using(private.is_admin()) with check(private.is_admin());
drop policy if exists reviews_author_insert on public.reviews;
create policy reviews_author_insert on public.reviews for insert to authenticated
with check(
  author_id=(select auth.uid()) and status='published'
  and exists(
    select 1 from public.service_requests r
    where r.id=service_request_id and r.client_id=(select auth.uid())
      and r.provider_id=reviewed_user_id and r.status='completed'
  )
);
drop policy if exists messages_participant_update on public.messages;
create policy messages_participant_update on public.messages for update to authenticated
using(sender_id<>(select auth.uid()) and private.is_conversation_participant(conversation_id))
with check(sender_id<>(select auth.uid()) and private.is_conversation_participant(conversation_id));
-- Validação centralizada das máquinas de estado, inclusive para Data API e SQL acidental.
create or replace function private.enforce_status_transition() returns trigger
language plpgsql set search_path=''
as $$
declare
  allowed boolean := false;
begin
  if tg_op='UPDATE' and old.status is distinct from new.status then
    allowed := case tg_table_name
      when 'access_requests' then
        (old.status='pendente' and new.status in('aprovada','rejeitada'))
        or (old.status='aprovada' and new.status='revogada')
      when 'jobs' then
        (old.status='draft' and new.status in('published','cancelled'))
        or (old.status='published' and new.status in('paused','closed','cancelled'))
        or (old.status='paused' and new.status in('published','closed','cancelled'))
      when 'services' then
        (old.status='draft' and new.status in('published','closed'))
        or (old.status='published' and new.status in('paused','closed'))
        or (old.status='paused' and new.status in('published','closed'))
      when 'applications' then
        (old.status='submitted' and new.status in('under_review','rejected','cancelled'))
        or (old.status='under_review' and new.status in('selected','interview','rejected','cancelled'))
        or (old.status='selected' and new.status in('interview','approved','rejected','cancelled'))
        or (old.status='interview' and new.status in('approved','rejected','cancelled'))
      when 'service_requests' then
        (old.status='requested' and new.status in('accepted','rejected','cancelled'))
        or (old.status='accepted' and new.status in('in_progress','cancelled'))
        or (old.status='in_progress' and new.status in('completed','cancelled'))
      else false
    end;
    if not allowed then
      raise exception using
        errcode='23514',
        message=format('Transição de status inválida em %s: %s -> %s',tg_table_name,old.status,new.status);
    end if;
  end if;

  if tg_table_name='jobs' then
    if new.status='published' and new.published_at is null then new.published_at := now(); end if;
    if new.status in('closed','cancelled') then new.closed_at := coalesce(new.closed_at,now());
    elsif new.status in('draft','published','paused') then new.closed_at := null;
    end if;
  elsif tg_table_name='services' then
    if new.status='published' and new.published_at is null then new.published_at := now(); end if;
  elsif tg_table_name='service_requests' then
    if new.status='completed' then new.completed_at := coalesce(new.completed_at,now()); end if;
  end if;
  return new;
end;
$$;
revoke all on function private.enforce_status_transition() from public, anon, authenticated;
drop trigger if exists jobs_status_transition on public.jobs;
create trigger jobs_status_transition before insert or update of status on public.jobs
for each row execute function private.enforce_status_transition();
drop trigger if exists access_requests_status_transition on public.access_requests;
create trigger access_requests_status_transition before insert or update of status on public.access_requests
for each row execute function private.enforce_status_transition();
drop trigger if exists services_status_transition on public.services;
create trigger services_status_transition before insert or update of status on public.services
for each row execute function private.enforce_status_transition();
drop trigger if exists applications_status_transition on public.applications;
create trigger applications_status_transition before insert or update of status on public.applications
for each row execute function private.enforce_status_transition();
drop trigger if exists service_requests_status_transition on public.service_requests;
create trigger service_requests_status_transition before insert or update of status on public.service_requests
for each row execute function private.enforce_status_transition();
create or replace function private.set_updated_at() returns trigger
language plpgsql set search_path=''
as $$
begin
  new.updated_at := now();
  return new;
end;
$$;
revoke all on function private.set_updated_at() from public, anon, authenticated;
do $$
declare
  target_table text;
begin
  foreach target_table in array array[
    'profiles','access_requests','companies','jobs','applications','services','service_requests',
    'reviews','portfolio_items','conversations','user_preferences'
  ] loop
    execute format('drop trigger if exists set_updated_at on public.%I', target_table);
    execute format(
      'create trigger set_updated_at before update on public.%I for each row execute function private.set_updated_at()',
      target_table
    );
  end loop;
end;
$$;
-- Buckets públicos entregam o arquivo publicamente, mas listagem/metadados ficam por dono.
drop policy if exists public_assets_read on storage.objects;
drop policy if exists own_assets_insert on storage.objects;
drop policy if exists own_assets_update on storage.objects;
drop policy if exists own_assets_delete on storage.objects;
drop policy if exists own_resume_read on storage.objects;
drop policy if exists active_authenticated_only on storage.objects;
create policy active_authenticated_only on storage.objects as restrictive for all to authenticated
using((select private.is_active_user())) with check((select private.is_active_user()));
create policy own_assets_select on storage.objects for select to authenticated
using(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_insert on storage.objects for insert to authenticated
with check(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_update on storage.objects for update to authenticated
using(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text)
with check(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_delete on storage.objects for delete to authenticated
using(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text);
-- Grants mínimos. O backend usa conexão PostgreSQL privilegiada; estes grants protegem a Data API.
revoke all privileges on table
  public.profiles,public.access_requests,public.companies,public.jobs,public.applications,
  public.application_status_history,public.saved_jobs,public.services,public.service_media,
  public.service_requests,public.reviews,public.skills,public.profile_skills,public.portfolio_items,
  public.conversations,public.conversation_participants,public.messages,public.notifications,
  public.user_preferences,public.audit_logs
from anon,authenticated;
grant select(id,full_name,city,state,bio,professional_title,avatar_url,cover_url,profile_visibility,created_at,updated_at)
  on public.profiles to anon,authenticated;
grant select on public.companies,public.jobs,public.services,public.service_media,public.reviews,
  public.skills,public.profile_skills,public.portfolio_items to anon,authenticated;
grant select on public.access_requests,public.applications,public.application_status_history,public.saved_jobs,
  public.service_requests,public.conversations,public.conversation_participants,public.messages,
  public.notifications,public.user_preferences,public.audit_logs to authenticated;
grant update(full_name,phone,city,state,bio,professional_title,avatar_url,cover_url,profile_visibility)
  on public.profiles to authenticated;
grant insert(user_id,permission,justification) on public.access_requests to authenticated;
grant update(status,reviewed_by,decision_reason,decided_at) on public.access_requests to authenticated;
grant insert(owner_id,legal_name,trade_name,cnpj,description,logo_url,website,email,phone,city,state)
  on public.companies to authenticated;
grant update(legal_name,trade_name,cnpj,description,logo_url,website,email,phone,city,state)
  on public.companies to authenticated;
grant insert(company_id,author_id,title,description,category,employment_type,work_model,city,state,
  salary_min,salary_max,show_salary,experience_level,requirements,benefits,openings,application_deadline,status)
  on public.jobs to authenticated;
grant update(title,description,category,employment_type,work_model,city,state,salary_min,salary_max,
  show_salary,experience_level,requirements,benefits,openings,application_deadline,status)
  on public.jobs to authenticated;
grant insert(job_id,candidate_id,resume_path,cover_message) on public.applications to authenticated;
grant update(status) on public.applications to authenticated;
grant insert(user_id,job_id),delete on public.saved_jobs to authenticated;
grant insert(provider_id,title,category,description,starting_price,billing_type,city,state,remote_available,
  availability,status) on public.services to authenticated;
grant update(title,category,description,starting_price,billing_type,city,state,remote_available,availability,status)
  on public.services to authenticated;
grant insert(service_id,url,storage_path,media_type,display_order),update(display_order),delete
  on public.service_media to authenticated;
grant insert(service_id,client_id,provider_id,need_description,proposed_budget,desired_date)
  on public.service_requests to authenticated;
grant update(status) on public.service_requests to authenticated;
grant insert(author_id,reviewed_user_id,service_request_id,rating,comment) on public.reviews to authenticated;
grant update(rating,comment) on public.reviews to authenticated;
grant insert(profile_id,skill_id,proficiency),update(proficiency),delete on public.profile_skills to authenticated;
grant insert(user_id,title,description,image_url,link_url),update(title,description,image_url,link_url),delete
  on public.portfolio_items to authenticated;
grant insert(conversation_id,sender_id,content),update(read_at) on public.messages to authenticated;
grant update(read_at) on public.notifications to authenticated;
grant update(notification_settings,privacy_settings,interest_categories,preferred_work_models,preferred_city,
  salary_min,salary_max,service_availability) on public.user_preferences to authenticated;
