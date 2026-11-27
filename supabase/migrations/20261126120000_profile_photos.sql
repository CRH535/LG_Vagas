-- Three editable images: private account avatar and two portfolio photos.
create table public.profile_photos (
  user_id uuid not null references public.profiles(id) on delete cascade,
  kind text not null check (kind in ('avatar', 'capa', 'sobre')),
  content bytea not null check (octet_length(content) between 32 and 2097152),
  content_type text not null check (content_type in ('image/jpeg', 'image/png', 'image/webp')),
  updated_at timestamptz not null default now(),
  primary key (user_id, kind)
);
alter table public.profile_photos enable row level security;
revoke all on public.profile_photos from public, anon, authenticated;
grant select on public.profile_photos to anon, authenticated;
grant insert, update, delete on public.profile_photos to authenticated;
create policy profile_photos_read on public.profile_photos for select to anon, authenticated
  using (
    (user_id = (select auth.uid()) and (select private.is_active_user()))
    or (kind <> 'avatar' and exists (
      select 1 from public.profiles p where p.id = user_id
        and p.profile_visibility = 'public' and p.account_status = 'active' and p.deleted_at is null
    ))
  );
create policy profile_photos_insert on public.profile_photos for insert to authenticated
  with check (user_id = (select auth.uid()) and (select private.is_active_user()));
create policy profile_photos_update on public.profile_photos for update to authenticated
  using (user_id = (select auth.uid()) and (select private.is_active_user()))
  with check (user_id = (select auth.uid()) and (select private.is_active_user()));
create policy profile_photos_delete on public.profile_photos for delete to authenticated
  using (user_id = (select auth.uid()) and (select private.is_active_user()));
