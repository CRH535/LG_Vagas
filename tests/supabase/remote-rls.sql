-- Run through an administrative SQL connection only. All fixtures remain inside a rolled-back transaction.
-- This exercises hosted PostgreSQL roles/RLS. It does not simulate an Auth API login.
begin;
do $$
declare
  adm uuid:=gen_random_uuid(); emp uuid:=gen_random_uuid(); cand uuid:=gen_random_uuid(); outsider uuid:=gen_random_uuid();
  sa uuid:=gen_random_uuid(); se uuid:=gen_random_uuid(); sc uuid:=gen_random_uuid(); so uuid:=gen_random_uuid();
  company uuid:=gen_random_uuid(); job uuid:=gen_random_uuid(); application uuid:=gen_random_uuid(); v_permission uuid:=gen_random_uuid();
  n integer;
begin
  insert into auth.users(id,email,raw_user_meta_data) values
    (adm,adm||'@example.invalid','{"full_name":"Transactional RLS Admin"}'),
    (emp,emp||'@example.invalid','{"full_name":"Transactional RLS Employer"}'),
    (cand,cand||'@example.invalid','{"full_name":"Transactional RLS Candidate"}'),
    (outsider,outsider||'@example.invalid','{"full_name":"Transactional RLS Outsider"}');
  insert into auth.sessions(id,user_id) values(sa,adm),(se,emp),(sc,cand),(so,outsider);
  update public.profiles set role='administrador' where id=adm;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',cand,'session_id',sc,'role','authenticated')::text,true);
  set local role authenticated;
  update public.profiles set experiences='["Transactional JSONB test"]',certifications='["RLS test"]' where id=cand;
  if not exists(select 1 from public.profiles where id=cand and jsonb_array_length(experiences)=1) then raise exception 'Profile write failed'; end if;
  update public.profiles set bio='intrusion' where id=emp;
  get diagnostics n=row_count; if n<>0 then raise exception 'Cross-user profile update allowed'; end if;
  begin
    update public.profiles set role='administrador' where id=cand;
    raise exception 'Role escalation allowed';
  exception when insufficient_privilege then null; end;
  begin
    insert into public.access_requests(user_id,permission,status,justification) values(cand,'publicar_vaga','aprovada','intrusion');
    raise exception 'Self-approval allowed';
  exception when insufficient_privilege then null; end;
  insert into public.companies(id,owner_id,legal_name,trade_name) values(company,cand,'Transactional Company','Transactional Company');
  begin
    insert into public.jobs(company_id,author_id,title,description,category,employment_type,work_model,status)
      values(company,cand,'Unauthorized','Unauthorized candidate job','Test','CLT','remoto','published');
    raise exception 'Candidate publication allowed';
  exception when insufficient_privilege then null; end;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',emp,'session_id',se,'role','authenticated')::text,true);
  set local role authenticated;
  insert into public.access_requests(id,user_id,permission,justification) values(v_permission,emp,'publicar_vaga','Transactional request');
  insert into public.companies(owner_id,legal_name,trade_name) values(emp,'Transactional Employer','Transactional Employer') returning id into company;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',adm,'session_id',sa,'role','authenticated')::text,true);
  set local role authenticated;
  update public.access_requests set status='aprovada' where id=v_permission;
  get diagnostics n=row_count; if n<>1 then raise exception 'Administrator approval failed'; end if;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',emp,'session_id',se,'role','authenticated')::text,true);
  set local role authenticated;
  insert into public.jobs(id,company_id,author_id,title,description,category,employment_type,work_model,status,company_name)
    values(job,company,emp,'Transactional job','Transactional test job description','Test','CLT','remoto','published','Transactional Employer');
  update public.jobs set description='Updated by employer' where id=job;
  get diagnostics n=row_count; if n<>1 then raise exception 'Employer update failed'; end if;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',outsider,'session_id',so,'role','authenticated')::text,true);
  set local role authenticated;
  update public.jobs set title='intrusion' where id=job;
  get diagnostics n=row_count; if n<>0 then raise exception 'Cross-employer update allowed'; end if;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',cand,'session_id',sc,'role','authenticated')::text,true);
  set local role authenticated;
  insert into public.applications(id,job_id,candidate_id,cover_message) values(application,job,cand,'Transactional cover letter');
  begin
    insert into public.applications(job_id,candidate_id) values(job,cand);
    raise exception 'Duplicate application allowed';
  exception when unique_violation then null; end;
  update public.applications set status='cancelled' where id=application;
  get diagnostics n=row_count; if n<>1 then raise exception 'Candidate cancellation failed'; end if;
  insert into public.resumes(user_id,content) values(cand,decode('255044462d312e37','hex'));
  if not exists(select 1 from public.resumes where user_id=cand) then raise exception 'Private PDF write failed'; end if;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',outsider,'session_id',so,'role','authenticated')::text,true);
  set local role authenticated;
  if exists(select 1 from public.applications where id=application) then raise exception 'Unrelated application read allowed'; end if;
  if exists(select 1 from public.resumes where user_id=cand) then raise exception 'Unrelated PDF read allowed'; end if;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',emp,'session_id',se,'role','authenticated')::text,true);
  set local role authenticated;
  update public.jobs set status='paused',deleted_at=now() where id=job;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',cand,'session_id',sc,'role','authenticated')::text,true);
  set local role authenticated;
  if not exists(select 1 from public.applications a join public.jobs j on j.id=a.job_id where a.id=application) then
    raise exception 'Candidate history disappeared after job removal'; end if;
  reset role;
end $$;
rollback;
select 'PASS: hosted PostgreSQL 17 Auth-linked profiles, JSONB, permission approval, job CRUD, application uniqueness/cancellation and private PDF isolation; all fixtures rolled back' as result;
