-- 002_functions_and_triggers.sql
-- What this does:
--   Creates is_admin(), the sign-up profile trigger, the role-change guard, the reservation
--   rules (insert and update triggers, no-overlap constraint), the availability and cancel
--   functions, and the reservation_balances view.
--   Every function starts with EXECUTE revoked from public/anon/authenticated. 003 grants
--   it back only where needed (is_admin -> authenticated; get_available_vehicles -> anon,
--   authenticated; cancel_my_reservation -> authenticated; the rest stay internal).
-- Run once, after 001, in the Supabase SQL editor.

-- ---------------------------------------------------------------------------
-- 1. is_admin(): is the signed-in user an admin? Reads the role from the profiles
--    table only, never from the token or user-editable metadata.
-- ---------------------------------------------------------------------------
create function public.is_admin()
returns boolean
language sql
stable
security definer
set search_path = ''
as $$
  select exists (
    select 1
    from public.profiles p
    where p.id = (select auth.uid())
      and p.role = 'admin'
  );
$$;

revoke all on function public.is_admin() from public, anon, authenticated;

-- ---------------------------------------------------------------------------
-- 2. handle_new_user(): creates the profile when someone signs up.
--    Role is ALWAYS customer. Metadata supplies only full_name and phone.
-- ---------------------------------------------------------------------------
create function public.handle_new_user()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
  insert into public.profiles (id, email, full_name, phone, role)
  values (
    new.id,
    coalesce(new.email, ''),
    left(btrim(coalesce(new.raw_user_meta_data ->> 'full_name', '')), 120),
    nullif(left(btrim(coalesce(new.raw_user_meta_data ->> 'phone', '')), 30), ''),
    'customer'
  );
  return new;
end;
$$;

revoke all on function public.handle_new_user() from public, anon, authenticated;

create trigger on_auth_user_created
  after insert on auth.users
  for each row execute function public.handle_new_user();

-- ---------------------------------------------------------------------------
-- 3. Only an admin may change a role. The owner in the SQL editor (no signed-in
--    user) may too, which is how the first admin is created.
-- ---------------------------------------------------------------------------
create function public.profiles_guard_role()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  if new.role is distinct from old.role then
    if (select public.is_admin()) then
      return new;
    end if;
    if (select auth.uid()) is null and current_user in ('postgres', 'supabase_admin') then
      return new;
    end if;
    raise exception 'You are not allowed to change a role.' using errcode = '42501';
  end if;
  return new;
end;
$$;

revoke all on function public.profiles_guard_role() from public, anon, authenticated;

create trigger trg_profiles_guard_role
  before update on public.profiles
  for each row execute function public.profiles_guard_role();

-- ---------------------------------------------------------------------------
-- 4. Internal helper: does a confirmed or completed reservation overlap these dates?
--    Both days count (inclusive range). Used by the triggers and the availability
--    function. Not callable from the API.
-- ---------------------------------------------------------------------------
create function public.vehicle_has_blocking_overlap(
  p_vehicle_id uuid,
  p_start date,
  p_end date,
  p_exclude_reservation_id uuid default null
)
returns boolean
language sql
stable
security definer
set search_path = ''
as $$
  select exists (
    select 1
    from public.reservations r
    where r.vehicle_id = p_vehicle_id
      and r.status in ('confirmed', 'completed')
      and (p_exclude_reservation_id is null or r.id <> p_exclude_reservation_id)
      and daterange(r.start_date, r.end_date, '[]') && daterange(p_start, p_end, '[]')
  );
$$;

revoke all on function public.vehicle_has_blocking_overlap(uuid, date, date, uuid)
  from public, anon, authenticated;

-- ---------------------------------------------------------------------------
-- 5. The database-level guarantee: two confirmed/completed reservations can never
--    overlap on the same van. Pending requests are not covered, so they can overlap.
--    (If this ever fires, the error code is 23P01.)
-- ---------------------------------------------------------------------------
alter table public.reservations
  add constraint reservations_no_overlap_excl
  exclude using gist (
    vehicle_id with =,
    daterange(start_date, end_date, '[]') with &&
  )
  where (status in ('confirmed', 'completed'));

-- ---------------------------------------------------------------------------
-- 6. Reservation INSERT rules
--    Whatever the browser sends for customer_id, status, price, total or decision
--    fields is overwritten here. 'Today' is Philippine time.
-- ---------------------------------------------------------------------------
create function public.reservations_before_insert()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_uid   uuid := (select auth.uid());
  v_today date := (now() at time zone 'Asia/Manila')::date;
  v_van   public.vehicles%rowtype;
begin
  if v_uid is null then
    raise exception 'You must be signed in to make a reservation.' using errcode = '28000';
  end if;

  new.customer_id := v_uid;
  new.status      := 'pending';
  new.admin_notes := null;
  new.decided_by  := null;
  new.decided_at  := null;
  new.created_at  := now();
  new.updated_at  := now();

  new.contact_phone := btrim(new.contact_phone);
  if new.contact_phone is null or new.contact_phone = '' then
    raise exception 'Please enter a contact phone number.';
  end if;

  if new.start_date is null or new.end_date is null then
    raise exception 'Please choose a pick-up date and a return date.';
  end if;
  if new.end_date < new.start_date then
    raise exception 'The return date must be on or after the pick-up date.';
  end if;
  if new.start_date < v_today then
    raise exception 'The pick-up date cannot be in the past.';
  end if;
  if new.end_date - new.start_date + 1 > 365 then
    raise exception 'A rental can be at most 365 days.';
  end if;

  select * into v_van from public.vehicles where id = new.vehicle_id;
  if not found or v_van.status <> 'available' then
    raise exception 'That van is not available for booking.';
  end if;
  if public.vehicle_has_blocking_overlap(new.vehicle_id, new.start_date, new.end_date) then
    raise exception 'That van is already booked for some of those dates.';
  end if;

  new.daily_rate_at_booking := v_van.daily_rate;
  new.total_amount := (new.end_date - new.start_date + 1) * v_van.daily_rate;
  return new;
end;
$$;

revoke all on function public.reservations_before_insert() from public, anon, authenticated;

create trigger trg_reservations_before_insert
  before insert on public.reservations
  for each row execute function public.reservations_before_insert();

-- ---------------------------------------------------------------------------
-- 7. Reservation UPDATE rules
--    * Customers can only move their own pending reservation to cancelled.
--    * Allowed status moves: pending -> confirmed | rejected | cancelled,
--      confirmed -> completed | cancelled. Everything else is refused.
--    * Admin decisions fill decided_by / decided_at.
--    * Changing van or dates re-checks availability and recalculates the total.
--      Changing only the dates keeps the original rate; changing the van takes the new
--      van's current rate. Price columns can never be set by hand.
-- ---------------------------------------------------------------------------
create function public.reservations_before_update()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_uid      uuid    := (select auth.uid());
  v_is_admin boolean := (select public.is_admin());
  v_van      public.vehicles%rowtype;
  v_changed  boolean;
  v_rate     numeric(10,2);
begin
  if v_uid is null then
    raise exception 'You must be signed in to change a reservation.' using errcode = '28000';
  end if;

  if new.id is distinct from old.id or new.customer_id is distinct from old.customer_id then
    raise exception 'A reservation cannot be moved to another customer.';
  end if;
  new.created_at     := old.created_at;
  new.customer_notes := old.customer_notes;   -- the customer's own words are never edited

  -- Non-admins: only "cancel my own pending reservation", and nothing else may change.
  if not v_is_admin then
    if not (old.customer_id = v_uid and old.status = 'pending' and new.status = 'cancelled') then
      raise exception 'You are not allowed to change this reservation.';
    end if;
    if (new.vehicle_id, new.start_date, new.end_date, new.contact_phone, new.admin_notes)
       is distinct from
       (old.vehicle_id, old.start_date, old.end_date, old.contact_phone, old.admin_notes) then
      raise exception 'You can only cancel a pending reservation.';
    end if;
  end if;

  -- Status flow
  new.decided_by := old.decided_by;
  new.decided_at := old.decided_at;

  if new.status is distinct from old.status then
    if not (
         (old.status = 'pending'   and new.status in ('confirmed', 'rejected', 'cancelled'))
      or (old.status = 'confirmed' and new.status in ('completed', 'cancelled'))
    ) then
      raise exception 'A % reservation cannot be changed to %.', old.status, new.status;
    end if;

    if new.status = 'rejected'
       and nullif(btrim(coalesce(new.admin_notes, '')), '') is null then
      raise exception 'Please give a reason before rejecting a request.';
    end if;

    if old.status = 'pending' and new.status in ('confirmed', 'rejected') then
      new.decided_by := v_uid;
      new.decided_at := now();
    end if;
  end if;

  -- Van / date changes
  v_changed := (new.vehicle_id, new.start_date, new.end_date)
               is distinct from (old.vehicle_id, old.start_date, old.end_date);

  if v_changed then
    if old.status not in ('pending', 'confirmed') or new.status not in ('pending', 'confirmed') then
      raise exception 'Van and dates can only be changed on pending or confirmed reservations.';
    end if;
    if new.start_date is null or new.end_date is null then
      raise exception 'Please choose a pick-up date and a return date.';
    end if;
    if new.end_date < new.start_date then
      raise exception 'The return date must be on or after the pick-up date.';
    end if;
    if new.end_date - new.start_date + 1 > 365 then
      raise exception 'A rental can be at most 365 days.';
    end if;
  end if;

  -- Re-check the van when it or the dates change, and when a request is approved.
  if v_changed or (old.status = 'pending' and new.status = 'confirmed') then
    select * into v_van from public.vehicles where id = new.vehicle_id;
    if not found then
      raise exception 'That van does not exist.';
    end if;
    if v_van.status <> 'available' then
      raise exception 'That van is not available for booking.';
    end if;
    if public.vehicle_has_blocking_overlap(new.vehicle_id, new.start_date, new.end_date, old.id) then
      raise exception 'That van is already booked for some of those dates.';
    end if;
  end if;

  -- Price is always derived, never accepted from the client.
  v_rate := case when new.vehicle_id is distinct from old.vehicle_id
                 then v_van.daily_rate
                 else old.daily_rate_at_booking end;
  new.daily_rate_at_booking := v_rate;
  new.total_amount := (new.end_date - new.start_date + 1) * v_rate;

  return new;
end;
$$;

revoke all on function public.reservations_before_update() from public, anon, authenticated;

create trigger trg_reservations_before_update
  before update on public.reservations
  for each row execute function public.reservations_before_update();

-- ---------------------------------------------------------------------------
-- 8. get_available_vehicles(): safe for visitors. Returns van columns only, never
--    reservation rows. Leaves out vans that are not 'available' or that have an
--    overlapping confirmed/completed reservation.
-- ---------------------------------------------------------------------------
create function public.get_available_vehicles(p_start date, p_end date)
returns table (
  id             uuid,
  name           text,
  seats          integer,
  transmission   public.transmission_type,
  fuel_type      public.fuel_type,
  description    text,
  image_url      text,
  daily_rate     numeric,
  deposit_amount numeric
)
language plpgsql
stable
security definer
set search_path = ''
as $$
begin
  if p_start is null or p_end is null then
    raise exception 'Please choose a pick-up date and a return date.';
  end if;
  if p_end < p_start then
    raise exception 'The return date must be on or after the pick-up date.';
  end if;

  return query
    select v.id, v.name, v.seats, v.transmission, v.fuel_type,
           v.description, v.image_url, v.daily_rate, v.deposit_amount
    from public.vehicles v
    where v.status = 'available'
      and not public.vehicle_has_blocking_overlap(v.id, p_start, p_end)
    order by v.name;
end;
$$;

revoke all on function public.get_available_vehicles(date, date) from public, anon, authenticated;

-- ---------------------------------------------------------------------------
-- 9. cancel_my_reservation(): a customer cancels their own pending reservation.
-- ---------------------------------------------------------------------------
create function public.cancel_my_reservation(p_id uuid)
returns void
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_uid uuid := (select auth.uid());
begin
  if v_uid is null then
    raise exception 'You must be signed in to cancel a reservation.' using errcode = '28000';
  end if;

  update public.reservations
     set status = 'cancelled'
   where id = p_id
     and customer_id = v_uid
     and status = 'pending';

  if not found then
    raise exception 'This reservation cannot be cancelled. Only your own pending reservations can be cancelled.';
  end if;
end;
$$;

revoke all on function public.cancel_my_reservation(uuid) from public, anon, authenticated;

-- ---------------------------------------------------------------------------
-- 10. reservation_balances: amount paid = deposits + rental payments - refunds,
--     ignoring voided rows. balance_due = total - paid (negative = overpaid).
--     security_invoker = true so it obeys RLS. The is_admin() filter makes non-admins
--     get zero rows (not misleading "unpaid" rows, since RLS hides payments from them).
-- ---------------------------------------------------------------------------
create view public.reservation_balances
with (security_invoker = true)
as
select
  r.id                                                          as reservation_id,
  r.total_amount,
  coalesce(p.amount_paid, 0)::numeric(10,2)                     as amount_paid,
  (r.total_amount - coalesce(p.amount_paid, 0))::numeric(10,2)  as balance_due,
  case
    when coalesce(p.amount_paid, 0) <= 0              then 'unpaid'
    when coalesce(p.amount_paid, 0) < r.total_amount  then 'partial'
    else 'paid'
  end                                                           as payment_state
from public.reservations r
left join (
  select pay.reservation_id,
         sum(case when pay.kind = 'refund' then -pay.amount else pay.amount end) as amount_paid
  from public.payments pay
  where pay.status = 'recorded'
  group by pay.reservation_id
) p on p.reservation_id = r.id
where (select public.is_admin());

revoke all on public.reservation_balances from public, anon, authenticated;
