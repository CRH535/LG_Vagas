-- Durable lease coordinates Auth/Storage retries without retaining profile data.
create table private.account_deletions (
 user_id uuid primary key, requested_by uuid not null, lease_id uuid not null,
 lease_until timestamptz not null, started_at timestamptz not null default now(),
 completed_at timestamptz
);
alter table private.account_deletions enable row level security;
revoke all on private.account_deletions from public,anon,authenticated,service_role;

create function private.guard_deleting_profile() returns trigger
language plpgsql security definer set search_path='' as $$
begin
 if exists(select 1 from private.account_deletions where user_id=old.id and completed_at is null)
  and (new.account_status<>'deleted' or new.deleted_at is null or new.role<>old.role) then
  raise exception 'Permanent deletion already started' using errcode='55000';
 end if;
 return new;
end $$;
revoke all on function private.guard_deleting_profile() from public,anon,authenticated,service_role;
create trigger guard_deleting_profile before update on public.profiles for each row execute function private.guard_deleting_profile();

create function private.assert_managed_account(target uuid) returns void
language plpgsql security definer set search_path='' as $$
begin
 if not private.is_admin() or target=auth.uid() then raise exception 'Administrator required' using errcode='42501'; end if;
 if exists(select 1 from public.profiles where id=target and role='administrador') then
  raise exception 'Protected administrator' using errcode='42501';
 end if;
end $$;
revoke all on function private.assert_managed_account(uuid) from public,anon,authenticated;

create function private.account_deletion_pending(target uuid) returns boolean
language sql stable security definer set search_path='' as $$
 select private.is_admin() and exists(select 1 from private.account_deletions where user_id=target and completed_at is null);
$$;
revoke all on function private.account_deletion_pending(uuid) from public,anon;
grant execute on function private.account_deletion_pending(uuid) to authenticated;

-- Keep the pre-existing publishing permissions and professional data intact.
create function public.admin_set_account_state(target uuid, reactivate boolean) returns integer
language plpgsql security definer set search_path='' as $$
begin
 perform private.assert_managed_account(target);
 perform 1 from public.profiles where id=target for update;
 if not found then return 0; end if;
 if exists(select 1 from private.account_deletions where user_id=target) then
  raise exception 'Permanent deletion already started' using errcode='55000';
 end if;
 if reactivate then
  update public.profiles set account_status='active',deleted_at=null where id=target;
 else
  update public.jobs set deleted_at=coalesce(deleted_at,now()),status=case when status='published' then 'paused' else status end where author_id=target;
  update public.services set deleted_at=coalesce(deleted_at,now()),status=case when status='published' then 'paused' else status end where provider_id=target;
  update public.profiles set account_status='blocked',deleted_at=coalesce(deleted_at,now()) where id=target;
 end if;
 return 1;
end $$;
revoke all on function public.admin_set_account_state(uuid,boolean) from public,anon;
grant execute on function public.admin_set_account_state(uuid,boolean) to authenticated;

-- Shared records are blocked rather than deleting another person's history.
create function private.assert_account_deletable(target uuid) returns void
language plpgsql security definer set search_path='' as $$
begin
 if exists(select 1 from public.applications a join public.jobs j on j.id=a.job_id where j.author_id=target and a.candidate_id<>target)
 or exists(select 1 from public.service_requests where provider_id=target and client_id<>target)
 or exists(select 1 from public.reviews where reviewed_user_id=target and author_id<>target)
 or exists(select 1 from public.reviews r join public.service_requests s on s.id=r.service_request_id where s.client_id=target and r.author_id<>target)
 or exists(select 1 from public.messages m where m.sender_id=target and exists(select 1 from public.conversation_participants p where p.conversation_id=m.conversation_id and p.user_id<>target))
 or exists(select 1 from public.application_status_history h join public.applications a on a.id=h.application_id where h.changed_by=target and a.candidate_id<>target)
 or exists(select 1 from public.audit_logs where admin_id=target)
 or exists(select 1 from public.jobs j join public.companies c on c.id=j.company_id where c.owner_id=target and j.author_id<>target)
 then raise exception 'third_party_relationships' using errcode='23503'; end if;
end $$;
revoke all on function private.assert_account_deletable(uuid) from public,anon,authenticated,service_role;

create function public.admin_begin_account_deletion(target uuid) returns jsonb
language plpgsql security definer set search_path='' as $$
declare task private.account_deletions;
begin
 perform private.assert_managed_account(target);
 -- Serializes state changes, competing deletions and reactivation.
 perform 1 from public.profiles where id=target for update;
 if not found then
  if exists(select 1 from private.account_deletions where user_id=target and completed_at is not null) then
   return jsonb_build_object('complete',true);
  end if;
  raise exception 'not_found' using errcode='P0002';
 end if;
 perform private.assert_account_deletable(target);
 select * into task from private.account_deletions where user_id=target for update;
 if found and task.completed_at is null and task.lease_until>now() then
  raise exception 'operation_in_progress' using errcode='55P03';
 end if;
 insert into private.account_deletions(user_id,requested_by,lease_id,lease_until)
 values(target,auth.uid(),gen_random_uuid(),now()+interval '90 seconds')
 on conflict(user_id) do update set requested_by=excluded.requested_by,lease_id=excluded.lease_id,lease_until=excluded.lease_until
 returning * into task;
 update public.jobs set deleted_at=coalesce(deleted_at,now()),status=case when status='published' then 'paused' else status end where author_id=target;
 update public.services set deleted_at=coalesce(deleted_at,now()),status=case when status='published' then 'paused' else status end where provider_id=target;
 update public.profiles set account_status='deleted',deleted_at=coalesce(deleted_at,now()) where id=target;
 return jsonb_build_object('complete',false,'lease',task.lease_id);
end $$;
revoke all on function public.admin_begin_account_deletion(uuid) from public,anon;
grant execute on function public.admin_begin_account_deletion(uuid) to authenticated;

-- Only the Edge Function's private service credential can use this API.
create function public.account_deletion_files(target uuid, lease uuid, release boolean default false) returns jsonb
language plpgsql security definer set search_path='' as $$
begin
 update private.account_deletions set lease_until=case when release then now() else now()+interval '90 seconds' end
 where user_id=target and lease_id=lease and completed_at is null and lease_until>now();
 if not found then raise exception 'operation_in_progress' using errcode='55P03'; end if;
 if release then return '[]'::jsonb; end if;
 return coalesce((select jsonb_agg(jsonb_build_object('bucket',bucket_id,'name',name)) from
  (select bucket_id,name from storage.objects where owner_id=target::text or owner=target order by bucket_id,name limit 100) batch),'[]'::jsonb);
end $$;
revoke all on function public.account_deletion_files(uuid,uuid,boolean) from public,anon,authenticated;
grant execute on function public.account_deletion_files(uuid,uuid,boolean) to service_role;

-- Auth Admin DELETE owns the transaction: a failure rolls back Auth and relational purge.
-- Storage objects must have been removed through the Storage API beforehand.
create function private.purge_account_before_profile_delete() returns trigger
language plpgsql security definer set search_path='' as $$
begin
 if not exists(select 1 from private.account_deletions where user_id=old.id and completed_at is null) then return old; end if;
 if old.role='administrador' or old.account_status<>'deleted' then raise exception 'Protected account' using errcode='42501'; end if;
 perform private.assert_account_deletable(old.id);
 if exists(select 1 from storage.objects where owner_id=old.id::text or owner=old.id) then
  raise exception 'Storage cleanup incomplete' using errcode='55000';
 end if;
 delete from public.reviews where author_id=old.id;
 delete from public.applications where candidate_id=old.id;
 delete from public.service_requests where client_id=old.id and provider_id<>old.id;
 delete from public.service_requests where provider_id=old.id;
 delete from public.messages where sender_id=old.id;
 delete from public.jobs where author_id=old.id;
 delete from public.services where provider_id=old.id;
 delete from public.companies where owner_id=old.id;
 -- Remaining profile-owned rows and Auth sessions use their existing CASCADE FKs.
 update private.account_deletions set completed_at=now(),lease_until=now() where user_id=old.id;
 return old;
end $$;
revoke all on function private.purge_account_before_profile_delete() from public,anon,authenticated,service_role;
create trigger purge_account_before_profile_delete before delete on public.profiles
 for each row execute function private.purge_account_before_profile_delete();
