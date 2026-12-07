-- 000_reset.sql: removes everything 001-003 created. Keeps accounts, the bucket, btree_gist.
-- After running it: run 001, 002, 003, then the profile repair below, then 005 (and 004 whenever you want the checks).
drop trigger if exists on_auth_user_created on auth.users;

drop policy if exists vehicle_images_select_admin on storage.objects;
drop policy if exists vehicle_images_insert_admin on storage.objects;
drop policy if exists vehicle_images_update_admin on storage.objects;
drop policy if exists vehicle_images_delete_admin on storage.objects;

drop view if exists public.reservation_balances;
drop table if exists public.payments, public.reservations, public.vehicles, public.profiles cascade;

drop function if exists public.cancel_my_reservation(uuid);
drop function if exists public.get_available_vehicles(date, date);
drop function if exists public.reservations_before_update();
drop function if exists public.reservations_before_insert();
drop function if exists public.vehicle_has_blocking_overlap(uuid, date, date, uuid);
drop function if exists public.profiles_guard_role();
drop function if exists public.handle_new_user();
drop function if exists public.is_admin();
drop function if exists public.set_updated_at();

drop type if exists public.payment_status, public.payment_method, public.payment_kind,
  public.reservation_status, public.fuel_type, public.transmission_type,
  public.vehicle_status, public.user_role;

-- Profile repair (run AFTER 001-003 when accounts already exist): recreates the profile rows that the
-- reset deleted. Everyone becomes a customer; 005_seed.sql promotes the admin.
-- insert into public.profiles (id, email, full_name)
-- select u.id, coalesce(u.email, ''), left(btrim(coalesce(u.raw_user_meta_data ->> 'full_name', '')), 120)
-- from auth.users u
-- where not exists (select 1 from public.profiles p where p.id = u.id);
