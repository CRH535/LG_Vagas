-- Historical migration exported unchanged from supabase_migrations.schema_migrations.
create extension if not exists pgcrypto;
create extension if not exists pg_trgm;
create schema if not exists private;
create table public.profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  full_name varchar(150) not null,
  phone varchar(30), city varchar(120), state char(2), bio text, professional_title varchar(150),
  avatar_url text, cover_url text,
  role varchar(20) not null default 'usuario' check (role in ('usuario','administrador')),
  account_status varchar(20) not null default 'active' check (account_status in ('active','blocked','deleted')),
  profile_visibility varchar(20) not null default 'public' check (profile_visibility in ('public','restricted')),
  created_at timestamptz not null default now(), updated_at timestamptz not null default now(), deleted_at timestamptz
);
create table public.access_requests (
  id uuid primary key default gen_random_uuid(), user_id uuid not null references public.profiles(id) on delete cascade,
  permission varchar(30) not null check (permission in ('publicar_vaga','publicar_servico')),
  status varchar(20) not null default 'pendente' check (status in ('pendente','aprovada','rejeitada','revogada')),
  justification text not null, reviewed_by uuid references public.profiles(id) on delete set null, decision_reason text,
  requested_at timestamptz not null default now(), decided_at timestamptz, updated_at timestamptz not null default now()
);
create unique index access_requests_one_active on public.access_requests(user_id,permission) where status in ('pendente','aprovada');
create index access_requests_status_idx on public.access_requests(status,requested_at desc);
create table public.companies (
  id uuid primary key default gen_random_uuid(), owner_id uuid not null references public.profiles(id), legal_name varchar(200) not null,
  trade_name varchar(200) not null, cnpj varchar(18), description text, logo_url text, website text, email varchar(320), phone varchar(30),
  city varchar(120), state char(2), status varchar(20) not null default 'active' check(status in('active','inactive','blocked')),
  created_at timestamptz not null default now(), updated_at timestamptz not null default now(), deleted_at timestamptz
);
create unique index companies_cnpj_unique on public.companies(cnpj) where cnpj is not null and deleted_at is null;
create index companies_owner_idx on public.companies(owner_id);
create index companies_search_idx on public.companies using gin((trade_name || ' ' || coalesce(description,'')) gin_trgm_ops);
create table public.jobs (
  id uuid primary key default gen_random_uuid(), company_id uuid not null references public.companies(id), author_id uuid not null references public.profiles(id),
  title varchar(200) not null, description text not null, category varchar(100) not null, employment_type varchar(50) not null,
  work_model varchar(20) not null check(work_model in('presencial','remoto','hibrido')), city varchar(120), state char(2),
  salary_min numeric(12,2) check(salary_min is null or salary_min>=0), salary_max numeric(12,2) check(salary_max is null or salary_max>=0),
  show_salary boolean not null default false, experience_level varchar(80), requirements text[] not null default '{}', benefits text[] not null default '{}',
  openings integer not null default 1 check(openings>0), application_deadline date,
  status varchar(20) not null default 'draft' check(status in('draft','published','paused','closed','cancelled')),
  created_at timestamptz not null default now(), published_at timestamptz, updated_at timestamptz not null default now(), closed_at timestamptz, deleted_at timestamptz,
  check(salary_min is null or salary_max is null or salary_max>=salary_min)
);
create index jobs_public_idx on public.jobs(status,published_at desc) where deleted_at is null;
create index jobs_filter_idx on public.jobs(category,state,city,work_model,employment_type);
create index jobs_author_idx on public.jobs(author_id);
create index jobs_search_idx on public.jobs using gin((title || ' ' || description) gin_trgm_ops);
create table public.applications (
  id uuid primary key default gen_random_uuid(), job_id uuid not null references public.jobs(id), candidate_id uuid not null references public.profiles(id),
  resume_path text not null, cover_message text,
  status varchar(30) not null default 'submitted' check(status in('submitted','under_review','selected','interview','approved','rejected','cancelled')),
  applied_at timestamptz not null default now(), updated_at timestamptz not null default now(), unique(job_id,candidate_id)
);
create index applications_candidate_idx on public.applications(candidate_id,applied_at desc);
create index applications_job_idx on public.applications(job_id,status);
create table public.application_status_history (
  id uuid primary key default gen_random_uuid(), application_id uuid not null references public.applications(id) on delete cascade,
  old_status varchar(30), new_status varchar(30) not null, changed_by uuid references public.profiles(id), note text, created_at timestamptz not null default now()
);
create index application_history_idx on public.application_status_history(application_id,created_at);
create table public.saved_jobs (
  user_id uuid not null references public.profiles(id) on delete cascade, job_id uuid not null references public.jobs(id) on delete cascade,
  created_at timestamptz not null default now(), primary key(user_id,job_id)
);
create table public.services (
  id uuid primary key default gen_random_uuid(), provider_id uuid not null references public.profiles(id), title varchar(200) not null,
  category varchar(100) not null, description text not null, starting_price numeric(12,2) check(starting_price is null or starting_price>=0),
  billing_type varchar(20) not null check(billing_type in('fixo','hora','orcamento')), city varchar(120), state char(2),
  remote_available boolean not null default false, availability varchar(500),
  status varchar(20) not null default 'draft' check(status in('draft','published','paused','closed')),
  created_at timestamptz not null default now(), published_at timestamptz, updated_at timestamptz not null default now(), deleted_at timestamptz
);
create index services_public_idx on public.services(status,created_at desc) where deleted_at is null;
create index services_filter_idx on public.services(category,state,city,remote_available);
create index services_provider_idx on public.services(provider_id);
create index services_search_idx on public.services using gin((title || ' ' || description) gin_trgm_ops);
create table public.service_media (
  id uuid primary key default gen_random_uuid(), service_id uuid not null references public.services(id) on delete cascade,
  url text not null, storage_path text not null, media_type varchar(20) not null check(media_type in('image','video')),
  display_order integer not null default 0, created_at timestamptz not null default now()
);
create index service_media_order_idx on public.service_media(service_id,display_order);
create table public.service_requests (
  id uuid primary key default gen_random_uuid(), service_id uuid not null references public.services(id), client_id uuid not null references public.profiles(id),
  provider_id uuid not null references public.profiles(id), need_description text not null, proposed_budget numeric(12,2) check(proposed_budget is null or proposed_budget>=0),
  desired_date date, status varchar(30) not null default 'requested' check(status in('requested','accepted','rejected','in_progress','completed','cancelled')),
  created_at timestamptz not null default now(), updated_at timestamptz not null default now(), completed_at timestamptz,
  check(client_id<>provider_id)
);
create index service_requests_client_idx on public.service_requests(client_id,created_at desc);
create index service_requests_provider_idx on public.service_requests(provider_id,status);
create table public.reviews (
  id uuid primary key default gen_random_uuid(), author_id uuid not null references public.profiles(id), reviewed_user_id uuid not null references public.profiles(id),
  service_request_id uuid not null unique references public.service_requests(id), rating smallint not null check(rating between 1 and 5), comment text,
  status varchar(20) not null default 'published' check(status in('published','hidden','removed')),
  created_at timestamptz not null default now(), updated_at timestamptz not null default now(), check(author_id<>reviewed_user_id)
);
create index reviews_profile_idx on public.reviews(reviewed_user_id,status,created_at desc);
create table public.skills (id uuid primary key default gen_random_uuid(), name varchar(100) not null unique, category varchar(100), created_at timestamptz not null default now());
create table public.profile_skills (profile_id uuid not null references public.profiles(id) on delete cascade, skill_id uuid not null references public.skills(id) on delete cascade, proficiency varchar(30), primary key(profile_id,skill_id));
create table public.portfolio_items (
  id uuid primary key default gen_random_uuid(), user_id uuid not null references public.profiles(id) on delete cascade, title varchar(200) not null,
  description text, image_url text, link_url text, created_at timestamptz not null default now(), updated_at timestamptz not null default now()
);
create index portfolio_user_idx on public.portfolio_items(user_id,created_at desc);
create table public.conversations (id uuid primary key default gen_random_uuid(), created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.conversation_participants (
  conversation_id uuid not null references public.conversations(id) on delete cascade, user_id uuid not null references public.profiles(id) on delete cascade,
  joined_at timestamptz not null default now(), primary key(conversation_id,user_id)
);
create index conversation_participant_user_idx on public.conversation_participants(user_id,conversation_id);
create table public.messages (
  id uuid primary key default gen_random_uuid(), conversation_id uuid not null references public.conversations(id) on delete cascade,
  sender_id uuid not null references public.profiles(id), content text not null check(char_length(content) between 1 and 5000), read_at timestamptz, sent_at timestamptz not null default now()
);
create index messages_conversation_idx on public.messages(conversation_id,sent_at desc);
create table public.notifications (
  id uuid primary key default gen_random_uuid(), user_id uuid not null references public.profiles(id) on delete cascade, type varchar(80) not null,
  title varchar(200) not null, message text not null, data jsonb not null default '{}', read_at timestamptz, created_at timestamptz not null default now()
);
create index notifications_user_idx on public.notifications(user_id,created_at desc);
create index notifications_unread_idx on public.notifications(user_id) where read_at is null;
create table public.user_preferences (
  user_id uuid primary key references public.profiles(id) on delete cascade,
  notification_settings jsonb not null default '{"applications":true,"messages":true,"services":true,"permissions":true}',
  privacy_settings jsonb not null default '{}', interest_categories text[] not null default '{}', preferred_work_models text[] not null default '{}',
  preferred_city varchar(120), salary_min numeric(12,2), salary_max numeric(12,2), service_availability boolean not null default false,
  created_at timestamptz not null default now(), updated_at timestamptz not null default now(),
  check(salary_min is null or salary_max is null or salary_max>=salary_min)
);
create table public.audit_logs (
  id bigint generated always as identity primary key, admin_id uuid not null references public.profiles(id), action varchar(100) not null,
  target_type varchar(80) not null, target_id text not null, details jsonb not null default '{}', ip_address inet, created_at timestamptz not null default now()
);
create index audit_logs_created_idx on public.audit_logs(created_at desc);
create index audit_logs_target_idx on public.audit_logs(target_type,target_id);
create or replace function private.handle_new_user() returns trigger language plpgsql security definer set search_path='' as $$
begin
  insert into public.profiles(id,full_name) values(new.id,coalesce(nullif(new.raw_user_meta_data->>'full_name',''),split_part(new.email,'@',1)));
  insert into public.user_preferences(user_id) values(new.id);
  return new;
end; $$;
revoke all on function private.handle_new_user() from public, anon, authenticated;
drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created after insert on auth.users for each row execute function private.handle_new_user();
create or replace function private.is_admin() returns boolean language sql stable security definer set search_path='' as $$
  select exists(select 1 from public.profiles where id=(select auth.uid()) and role='administrador' and account_status='active');
$$;
revoke all on function private.is_admin() from public;
grant usage on schema private to authenticated;
grant execute on function private.is_admin() to authenticated;
create or replace function private.is_conversation_participant(target_conversation uuid) returns boolean language sql stable security definer set search_path='' as $$
  select exists(select 1 from public.conversation_participants where conversation_id=target_conversation and user_id=(select auth.uid()));
$$;
revoke all on function private.is_conversation_participant(uuid) from public;
grant execute on function private.is_conversation_participant(uuid) to authenticated;
alter table public.profiles enable row level security;
alter table public.access_requests enable row level security;
alter table public.companies enable row level security;
alter table public.jobs enable row level security;
alter table public.applications enable row level security;
alter table public.application_status_history enable row level security;
alter table public.saved_jobs enable row level security;
alter table public.services enable row level security;
alter table public.service_media enable row level security;
alter table public.service_requests enable row level security;
alter table public.reviews enable row level security;
alter table public.skills enable row level security;
alter table public.profile_skills enable row level security;
alter table public.portfolio_items enable row level security;
alter table public.conversations enable row level security;
alter table public.conversation_participants enable row level security;
alter table public.messages enable row level security;
alter table public.notifications enable row level security;
alter table public.user_preferences enable row level security;
alter table public.audit_logs enable row level security;
create policy profiles_public_read on public.profiles for select to anon,authenticated using(deleted_at is null and account_status='active' and (profile_visibility='public' or id=(select auth.uid()) or private.is_admin()));
create policy profiles_own_update on public.profiles for update to authenticated using(id=(select auth.uid())) with check(id=(select auth.uid()) and (role='usuario' or private.is_admin()) and account_status='active');
create policy access_own_select on public.access_requests for select to authenticated using(user_id=(select auth.uid()) or private.is_admin());
create policy access_own_insert on public.access_requests for insert to authenticated with check(user_id=(select auth.uid()) and status='pendente');
create policy access_admin_update on public.access_requests for update to authenticated using(private.is_admin()) with check(private.is_admin());
create policy companies_public_read on public.companies for select to anon,authenticated using(deleted_at is null and status='active');
create policy companies_owner_insert on public.companies for insert to authenticated with check(owner_id=(select auth.uid()));
create policy companies_owner_update on public.companies for update to authenticated using(owner_id=(select auth.uid()) or private.is_admin()) with check(owner_id=(select auth.uid()) or private.is_admin());
create policy jobs_public_read on public.jobs for select to anon,authenticated using((status='published' and deleted_at is null) or author_id=(select auth.uid()) or private.is_admin());
create policy jobs_author_insert on public.jobs for insert to authenticated with check(author_id=(select auth.uid()) and exists(select 1 from public.access_requests where user_id=(select auth.uid()) and permission='publicar_vaga' and status='aprovada'));
create policy jobs_author_update on public.jobs for update to authenticated using(author_id=(select auth.uid()) or private.is_admin()) with check(author_id=(select auth.uid()) or private.is_admin());
create policy applications_authorized_read on public.applications for select to authenticated using(candidate_id=(select auth.uid()) or private.is_admin() or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid())));
create policy applications_candidate_insert on public.applications for insert to authenticated with check(candidate_id=(select auth.uid()));
create policy applications_authorized_update on public.applications for update to authenticated using(candidate_id=(select auth.uid()) or private.is_admin() or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid()))) with check(candidate_id=(select auth.uid()) or private.is_admin() or exists(select 1 from public.jobs j where j.id=job_id and j.author_id=(select auth.uid())));
create policy application_history_read on public.application_status_history for select to authenticated using(exists(select 1 from public.applications a join public.jobs j on j.id=a.job_id where a.id=application_id and (a.candidate_id=(select auth.uid()) or j.author_id=(select auth.uid()) or private.is_admin())));
create policy saved_jobs_own_all on public.saved_jobs for all to authenticated using(user_id=(select auth.uid())) with check(user_id=(select auth.uid()));
create policy services_public_read on public.services for select to anon,authenticated using((status='published' and deleted_at is null) or provider_id=(select auth.uid()) or private.is_admin());
create policy services_provider_insert on public.services for insert to authenticated with check(provider_id=(select auth.uid()) and exists(select 1 from public.access_requests where user_id=(select auth.uid()) and permission='publicar_servico' and status='aprovada'));
create policy services_provider_update on public.services for update to authenticated using(provider_id=(select auth.uid()) or private.is_admin()) with check(provider_id=(select auth.uid()) or private.is_admin());
create policy service_media_public_read on public.service_media for select to anon,authenticated using(exists(select 1 from public.services s where s.id=service_id and (s.status='published' or s.provider_id=(select auth.uid()) or private.is_admin())));
create policy service_media_owner_all on public.service_media for all to authenticated using(exists(select 1 from public.services s where s.id=service_id and (s.provider_id=(select auth.uid()) or private.is_admin()))) with check(exists(select 1 from public.services s where s.id=service_id and (s.provider_id=(select auth.uid()) or private.is_admin())));
create policy service_requests_participants_read on public.service_requests for select to authenticated using(client_id=(select auth.uid()) or provider_id=(select auth.uid()) or private.is_admin());
create policy service_requests_client_insert on public.service_requests for insert to authenticated with check(client_id=(select auth.uid()));
create policy service_requests_participants_update on public.service_requests for update to authenticated using(client_id=(select auth.uid()) or provider_id=(select auth.uid()) or private.is_admin()) with check(client_id=(select auth.uid()) or provider_id=(select auth.uid()) or private.is_admin());
create policy reviews_public_read on public.reviews for select to anon,authenticated using(status='published' or author_id=(select auth.uid()) or private.is_admin());
create policy reviews_author_insert on public.reviews for insert to authenticated with check(author_id=(select auth.uid()) and exists(select 1 from public.service_requests r where r.id=service_request_id and r.client_id=(select auth.uid()) and r.status='completed'));
create policy reviews_author_update on public.reviews for update to authenticated using(author_id=(select auth.uid()) or private.is_admin()) with check(author_id=(select auth.uid()) or private.is_admin());
create policy skills_public_read on public.skills for select to anon,authenticated using(true);
create policy profile_skills_public_read on public.profile_skills for select to anon,authenticated using(exists(select 1 from public.profiles p where p.id=profile_id and p.profile_visibility='public'));
create policy profile_skills_owner_all on public.profile_skills for all to authenticated using(profile_id=(select auth.uid())) with check(profile_id=(select auth.uid()));
create policy portfolio_public_read on public.portfolio_items for select to anon,authenticated using(exists(select 1 from public.profiles p where p.id=user_id and p.profile_visibility='public') or user_id=(select auth.uid()));
create policy portfolio_owner_all on public.portfolio_items for all to authenticated using(user_id=(select auth.uid())) with check(user_id=(select auth.uid()));
create policy conversations_participant_read on public.conversations for select to authenticated using(private.is_conversation_participant(id));
create policy participants_member_read on public.conversation_participants for select to authenticated using(private.is_conversation_participant(conversation_id));
create policy messages_participant_read on public.messages for select to authenticated using(private.is_conversation_participant(conversation_id));
create policy messages_participant_insert on public.messages for insert to authenticated with check(sender_id=(select auth.uid()) and private.is_conversation_participant(conversation_id));
create policy messages_participant_update on public.messages for update to authenticated using(private.is_conversation_participant(conversation_id)) with check(private.is_conversation_participant(conversation_id));
create policy notifications_own_select on public.notifications for select to authenticated using(user_id=(select auth.uid()));
create policy notifications_own_update on public.notifications for update to authenticated using(user_id=(select auth.uid())) with check(user_id=(select auth.uid()));
create policy preferences_own_all on public.user_preferences for all to authenticated using(user_id=(select auth.uid())) with check(user_id=(select auth.uid()));
create policy audit_admin_read on public.audit_logs for select to authenticated using(private.is_admin());
insert into storage.buckets(id,name,public,file_size_limit,allowed_mime_types) values
('avatars','avatars',true,5242880,array['image/jpeg','image/png','image/webp']),
('covers','covers',true,5242880,array['image/jpeg','image/png','image/webp']),
('portfolio','portfolio',true,5242880,array['image/jpeg','image/png','image/webp']),
('service-media','service-media',true,5242880,array['image/jpeg','image/png','image/webp']),
('resumes','resumes',false,5242880,array['application/pdf','application/msword','application/vnd.openxmlformats-officedocument.wordprocessingml.document'])
on conflict(id) do update set public=excluded.public,file_size_limit=excluded.file_size_limit,allowed_mime_types=excluded.allowed_mime_types;
create policy public_assets_read on storage.objects for select to anon,authenticated using(bucket_id in('avatars','covers','portfolio','service-media'));
create policy own_assets_insert on storage.objects for insert to authenticated with check(bucket_id in('avatars','covers','portfolio','service-media','resumes') and (storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_update on storage.objects for update to authenticated using((storage.foldername(name))[1]=(select auth.uid())::text) with check((storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_assets_delete on storage.objects for delete to authenticated using((storage.foldername(name))[1]=(select auth.uid())::text);
create policy own_resume_read on storage.objects for select to authenticated using(bucket_id='resumes' and (storage.foldername(name))[1]=(select auth.uid())::text);
grant usage on schema public to anon,authenticated;
grant select on public.profiles,public.companies,public.jobs,public.services,public.service_media,public.reviews,public.skills,public.profile_skills,public.portfolio_items to anon,authenticated;
grant select,insert,update,delete on public.profiles,public.access_requests,public.companies,public.jobs,public.applications,
  public.application_status_history,public.saved_jobs,public.services,public.service_media,public.service_requests,
  public.reviews,public.skills,public.profile_skills,public.portfolio_items,public.conversations,
  public.conversation_participants,public.messages,public.notifications,public.user_preferences,public.audit_logs to authenticated;
