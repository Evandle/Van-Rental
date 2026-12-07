-- 003_grants_and_policies.sql
-- What this does:
--   1. Resets privileges on the four tables and the view, then grants only what is needed.
--   2. Grants EXECUTE on the few functions the app calls (everything else stays internal).
--   3. Creates the RLS policies (TO anon / authenticated, (select auth.uid()), (select is_admin())).
--   4. Creates the public-read 'vehicle-images' Storage bucket with admin-only write policies.
-- Safe to re-run: policies are dropped before they are created.
-- Run once, after 002, in the Supabase SQL editor.

-- ---------------------------------------------------------------------------
-- 1. Table and view privileges
--    Start from zero (removes the leftover TRUNCATE/REFERENCES/TRIGGER/MAINTAIN),
--    then grant only what each role needs. RLS policies below decide WHICH ROWS.
--    No sequences exist (all keys are uuids), so there are no sequence grants.
-- ---------------------------------------------------------------------------
revoke all on table public.profiles, public.vehicles, public.reservations, public.payments
  from public, anon, authenticated;
revoke all on table public.reservation_balances from public, anon, authenticated;

-- vehicles: visitors read; signed-in users read; admin writes (policies enforce admin)
grant select                         on public.vehicles     to anon;
grant select, insert, update, delete on public.vehicles     to authenticated;

-- profiles: read (own row / admin); update ONLY these three columns.
-- role and email are deliberately not updatable through the API.
grant select                                  on public.profiles to authenticated;
grant update (full_name, phone, address)      on public.profiles to authenticated;

-- reservations: no DELETE for anyone. Customers cancel through cancel_my_reservation().
grant select, insert, update on public.reservations to authenticated;

-- payments: admin only (policies); no DELETE; UPDATE limited to void/notes/reference.
grant select, insert                          on public.payments to authenticated;
grant update (status, notes, reference_no)    on public.payments to authenticated;

-- balances view: signed-in only; the view itself returns zero rows to non-admins.
grant select on public.reservation_balances to authenticated;

-- ---------------------------------------------------------------------------
-- 2. Function privileges (002 already revoked everything from public/anon/authenticated)
--    Internal functions (triggers, vehicle_has_blocking_overlap) get no grants: the
--    SECURITY DEFINER functions that call them run as their owner.
-- ---------------------------------------------------------------------------
grant execute on function public.is_admin()                       to authenticated;
grant execute on function public.get_available_vehicles(date, date) to anon, authenticated;
grant execute on function public.cancel_my_reservation(uuid)      to authenticated;

-- ---------------------------------------------------------------------------
-- 3. RLS policies (RLS was enabled in 001)
-- ---------------------------------------------------------------------------

-- profiles ------------------------------------------------------------------
drop policy if exists profiles_select_own_or_admin on public.profiles;
create policy profiles_select_own_or_admin
  on public.profiles for select to authenticated
  using ( id = (select auth.uid()) or (select public.is_admin()) );

drop policy if exists profiles_update_own_or_admin on public.profiles;
create policy profiles_update_own_or_admin
  on public.profiles for update to authenticated
  using      ( id = (select auth.uid()) or (select public.is_admin()) )
  with check ( id = (select auth.uid()) or (select public.is_admin()) );

-- vehicles ------------------------------------------------------------------
drop policy if exists vehicles_select_anon on public.vehicles;
create policy vehicles_select_anon
  on public.vehicles for select to anon
  using ( status <> 'archived' );

drop policy if exists vehicles_select_authenticated on public.vehicles;
create policy vehicles_select_authenticated
  on public.vehicles for select to authenticated
  using (
    status <> 'archived'
    or (select public.is_admin())
    or exists (
      select 1
      from public.reservations r
      where r.vehicle_id = vehicles.id
        and r.customer_id = (select auth.uid())
    )
  );

drop policy if exists vehicles_insert_admin on public.vehicles;
create policy vehicles_insert_admin
  on public.vehicles for insert to authenticated
  with check ( (select public.is_admin()) );

drop policy if exists vehicles_update_admin on public.vehicles;
create policy vehicles_update_admin
  on public.vehicles for update to authenticated
  using      ( (select public.is_admin()) )
  with check ( (select public.is_admin()) );

drop policy if exists vehicles_delete_admin on public.vehicles;
create policy vehicles_delete_admin
  on public.vehicles for delete to authenticated
  using ( (select public.is_admin()) );

-- reservations --------------------------------------------------------------
drop policy if exists reservations_select_own_or_admin on public.reservations;
create policy reservations_select_own_or_admin
  on public.reservations for select to authenticated
  using ( customer_id = (select auth.uid()) or (select public.is_admin()) );

-- The BEFORE INSERT trigger (002) overwrites customer_id with the signed-in user first;
-- this check is a second lock.
drop policy if exists reservations_insert_own on public.reservations;
create policy reservations_insert_own
  on public.reservations for insert to authenticated
  with check ( customer_id = (select auth.uid()) );

-- Customers have no UPDATE policy: they cancel through cancel_my_reservation().
drop policy if exists reservations_update_admin on public.reservations;
create policy reservations_update_admin
  on public.reservations for update to authenticated
  using      ( (select public.is_admin()) )
  with check ( (select public.is_admin()) );

-- payments (admin only) -----------------------------------------------------
drop policy if exists payments_select_admin on public.payments;
create policy payments_select_admin
  on public.payments for select to authenticated
  using ( (select public.is_admin()) );

drop policy if exists payments_insert_admin on public.payments;
create policy payments_insert_admin
  on public.payments for insert to authenticated
  with check ( (select public.is_admin()) and recorded_by = (select auth.uid()) );

drop policy if exists payments_update_admin on public.payments;
create policy payments_update_admin
  on public.payments for update to authenticated
  using      ( (select public.is_admin()) )
  with check ( (select public.is_admin()) );

-- ---------------------------------------------------------------------------
-- 4. Storage: public-read bucket for van photos, admin-only writes
--    Public bucket = anyone can view a photo by its URL. Everything else (upload,
--    replace, delete, list through the API) needs an admin.
--    Do NOT run "alter table storage.objects ..." (RLS is already on, and the table
--    belongs to Supabase).
-- ---------------------------------------------------------------------------
insert into storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
values ('vehicle-images', 'vehicle-images', true, 5242880,
        array['image/jpeg', 'image/png', 'image/webp'])
on conflict (id) do update
  set public             = excluded.public,
      file_size_limit    = excluded.file_size_limit,
      allowed_mime_types = excluded.allowed_mime_types;

drop policy if exists vehicle_images_select_admin on storage.objects;
create policy vehicle_images_select_admin
  on storage.objects for select to authenticated
  using ( bucket_id = 'vehicle-images' and (select public.is_admin()) );

drop policy if exists vehicle_images_insert_admin on storage.objects;
create policy vehicle_images_insert_admin
  on storage.objects for insert to authenticated
  with check ( bucket_id = 'vehicle-images' and (select public.is_admin()) );

drop policy if exists vehicle_images_update_admin on storage.objects;
create policy vehicle_images_update_admin
  on storage.objects for update to authenticated
  using      ( bucket_id = 'vehicle-images' and (select public.is_admin()) )
  with check ( bucket_id = 'vehicle-images' and (select public.is_admin()) );

drop policy if exists vehicle_images_delete_admin on storage.objects;
create policy vehicle_images_delete_admin
  on storage.objects for delete to authenticated
  using ( bucket_id = 'vehicle-images' and (select public.is_admin()) );
