-- 001_enums_and_tables.sql
-- What this does:
--   Creates the enum types and the four tables (profiles, vehicles, reservations, payments)
--   with keys, check constraints, indexes and an updated_at trigger, then turns on Row Level
--   Security on each table. Grants and policies come in 003, so until then the API roles
--   cannot read or write anything.
-- Run once, in the Supabase SQL editor, before 002.

-- ---------------------------------------------------------------------------
-- 1. Enums (fixed value lists)
-- ---------------------------------------------------------------------------
create type public.user_role          as enum ('customer', 'admin');
create type public.vehicle_status     as enum ('available', 'maintenance', 'archived');
create type public.transmission_type  as enum ('manual', 'automatic');
create type public.fuel_type          as enum ('gasoline', 'diesel', 'hybrid', 'electric');
create type public.reservation_status as enum ('pending', 'confirmed', 'completed', 'cancelled', 'rejected');
create type public.payment_kind       as enum ('deposit', 'rental_payment', 'refund');
create type public.payment_method     as enum ('cash', 'bank_transfer', 'e_wallet', 'other');
create type public.payment_status     as enum ('recorded', 'voided');

-- ---------------------------------------------------------------------------
-- 2. updated_at helper (used by a trigger on every table below)
-- ---------------------------------------------------------------------------
create function public.set_updated_at()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  new.updated_at := pg_catalog.now();
  return new;
end;
$$;

-- Nobody needs to call this directly; Postgres only checks EXECUTE when a trigger is created.
revoke all on function public.set_updated_at() from public, anon, authenticated;

-- ---------------------------------------------------------------------------
-- 3. profiles (one row per auth user; created by a trigger in 002)
-- ---------------------------------------------------------------------------
create table public.profiles (
  id          uuid primary key references auth.users (id) on delete cascade,
  full_name   text not null default '',
  email       text not null,
  phone       text,
  address     text,
  role        public.user_role not null default 'customer',
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now(),
  constraint profiles_full_name_length check (char_length(full_name) <= 120),
  constraint profiles_email_length     check (char_length(email) <= 254),
  constraint profiles_phone_length     check (phone is null or char_length(phone) <= 30),
  constraint profiles_address_length   check (address is null or char_length(address) <= 300)
);

-- ---------------------------------------------------------------------------
-- 4. vehicles
-- ---------------------------------------------------------------------------
create table public.vehicles (
  id              uuid primary key default gen_random_uuid(),
  name            text not null,
  plate_number    text not null,
  seats           integer not null,
  transmission    public.transmission_type not null,
  fuel_type       public.fuel_type not null,
  description     text,
  image_url       text,
  daily_rate      numeric(10,2) not null,
  deposit_amount  numeric(10,2) not null default 0,
  status          public.vehicle_status not null default 'available',
  created_at      timestamptz not null default now(),
  updated_at      timestamptz not null default now(),
  constraint vehicles_name_length          check (char_length(btrim(name)) between 1 and 100),
  constraint vehicles_plate_length         check (char_length(btrim(plate_number)) between 1 and 20),
  constraint vehicles_seats_range          check (seats > 0 and seats <= 30),
  constraint vehicles_daily_rate_positive  check (daily_rate > 0),
  constraint vehicles_deposit_not_negative check (deposit_amount >= 0),
  constraint vehicles_description_length   check (description is null or char_length(description) <= 2000),
  constraint vehicles_image_url_length     check (image_url is null or char_length(image_url) <= 500)
);

-- Plate numbers are unique, ignoring upper/lower case and spaces at the ends.
create unique index vehicles_plate_number_uidx
  on public.vehicles (upper(btrim(plate_number)));

-- ---------------------------------------------------------------------------
-- 5. reservations
--    The status default is pending; the real rules (price, status, dates) are
--    enforced by triggers in 002. The exclusion constraint is also added in 002.
-- ---------------------------------------------------------------------------
create table public.reservations (
  id                     uuid primary key default gen_random_uuid(),
  customer_id            uuid not null references public.profiles (id) on delete restrict,
  vehicle_id             uuid not null references public.vehicles (id) on delete restrict,
  start_date             date not null,
  end_date               date not null,
  rental_days            integer generated always as (end_date - start_date + 1) stored,
  daily_rate_at_booking  numeric(10,2) not null,
  total_amount           numeric(10,2) not null,
  status                 public.reservation_status not null default 'pending',
  contact_phone          text not null,
  customer_notes         text,
  admin_notes            text,
  decided_by             uuid references public.profiles (id) on delete restrict,
  decided_at             timestamptz,
  created_at             timestamptz not null default now(),
  updated_at             timestamptz not null default now(),
  constraint reservations_dates_order        check (end_date >= start_date),
  constraint reservations_rate_positive      check (daily_rate_at_booking > 0),
  constraint reservations_total_positive     check (total_amount > 0),
  constraint reservations_total_matches_days check (total_amount = rental_days * daily_rate_at_booking),
  constraint reservations_contact_phone_len  check (char_length(btrim(contact_phone)) between 1 and 30),
  constraint reservations_customer_notes_len check (customer_notes is null or char_length(customer_notes) <= 1000),
  constraint reservations_admin_notes_len    check (admin_notes is null or char_length(admin_notes) <= 1000),
  constraint reservations_decided_pair       check ((decided_by is null) = (decided_at is null))
);

-- ---------------------------------------------------------------------------
-- 6. payments (manual records; voided, never deleted)
-- ---------------------------------------------------------------------------
create table public.payments (
  id              uuid primary key default gen_random_uuid(),
  reservation_id  uuid not null references public.reservations (id) on delete restrict,
  amount          numeric(10,2) not null,
  kind            public.payment_kind not null,
  method          public.payment_method not null,
  reference_no    text,
  paid_at         date not null default ((now() at time zone 'Asia/Manila')::date),
  notes           text,
  status          public.payment_status not null default 'recorded',
  recorded_by     uuid not null references public.profiles (id) on delete restrict,
  created_at      timestamptz not null default now(),
  updated_at      timestamptz not null default now(),
  constraint payments_amount_positive  check (amount > 0),
  constraint payments_reference_length check (reference_no is null or char_length(reference_no) <= 100),
  constraint payments_notes_length     check (notes is null or char_length(notes) <= 1000)
);

-- ---------------------------------------------------------------------------
-- 7. Indexes: every foreign key and every column a policy or filter will use
-- ---------------------------------------------------------------------------
create index profiles_role_idx             on public.profiles (role);
create index profiles_email_idx            on public.profiles (email);

create index vehicles_status_idx           on public.vehicles (status);
create index vehicles_seats_idx            on public.vehicles (seats);
create index vehicles_transmission_idx     on public.vehicles (transmission);
create index vehicles_daily_rate_idx       on public.vehicles (daily_rate);

create index reservations_customer_id_idx     on public.reservations (customer_id);
create index reservations_vehicle_id_idx      on public.reservations (vehicle_id);
create index reservations_decided_by_idx      on public.reservations (decided_by);
create index reservations_status_created_idx  on public.reservations (status, created_at);
create index reservations_dates_idx           on public.reservations (start_date, end_date);

create index payments_reservation_id_idx   on public.payments (reservation_id);
create index payments_recorded_by_idx      on public.payments (recorded_by);
create index payments_status_idx           on public.payments (status);
create index payments_paid_at_idx          on public.payments (paid_at);

-- ---------------------------------------------------------------------------
-- 8. updated_at triggers
-- ---------------------------------------------------------------------------
create trigger trg_profiles_set_updated_at
  before update on public.profiles
  for each row execute function public.set_updated_at();

create trigger trg_vehicles_set_updated_at
  before update on public.vehicles
  for each row execute function public.set_updated_at();

create trigger trg_reservations_set_updated_at
  before update on public.reservations
  for each row execute function public.set_updated_at();

create trigger trg_payments_set_updated_at
  before update on public.payments
  for each row execute function public.set_updated_at();

-- ---------------------------------------------------------------------------
-- 9. Row Level Security on every table (the SQL editor does not do this for you)
-- ---------------------------------------------------------------------------
alter table public.profiles     enable row level security;
alter table public.vehicles     enable row level security;
alter table public.reservations enable row level security;
alter table public.payments     enable row level security;
