create table public.application_resumes (
  application_id uuid primary key references public.applications(id) on delete cascade,
  content bytea not null
    check (octet_length(content) between 16 and 2097152
      and substring(content from 1 for 5) = decode('255044462d', 'hex'))
);

alter table public.application_resumes enable row level security;
revoke all on public.application_resumes from public, anon, authenticated;
grant select, insert on public.application_resumes to authenticated;

create policy application_resumes_read on public.application_resumes
  for select to authenticated
  using (
    (select private.is_active_user()) and exists (
      select 1 from public.applications a
      join public.jobs j on j.id = a.job_id
      where a.id = application_id
        and (a.candidate_id = (select auth.uid())
          or j.author_id = (select auth.uid())
          or private.is_admin())
    )
  );

create policy application_resumes_insert on public.application_resumes
  for insert to authenticated
  with check (
    (select private.is_active_user()) and exists (
      select 1 from public.applications a
      where a.id = application_id and a.candidate_id = (select auth.uid())
    )
  );
