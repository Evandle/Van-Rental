-- 005_seed.sql
-- What this does:
--   Gives the three dashboard-created accounts their names (and makes the admin account an
--   admin), then adds 8 vans, 13 reservations across every status, and 14 payments that
--   show paid, partial, unpaid, voided and refunded cases. All dates are relative to today
--   (Asia/Manila). Runs as a single block: it either completes or changes nothing.
-- Needs the three accounts from Step 6 Part A. Refuses to run if sample data already exists.

do $seed$
declare
  c_admin_email text := 'admin.vanrental@example.com';
  c_maria_email text := 'maria.santos@example.com';
  c_juan_email  text := 'juan.delacruz@example.com';

  v_today date := (now() at time zone 'Asia/Manila')::date;
  v_admin uuid;
  v_maria uuid;
  v_juan  uuid;
  v_n     bigint;
begin
  perform set_config('request.jwt.claims', '', true);   -- act as the owner, not as a signed-in user

  -- 1. Find the accounts (created in the dashboard) ---------------------------------------
  select id into v_admin from public.profiles where lower(email) = lower(c_admin_email);
  select id into v_maria from public.profiles where lower(email) = lower(c_maria_email);
  select id into v_juan  from public.profiles where lower(email) = lower(c_juan_email);

  if v_admin is null then
    raise exception 'Account % not found. Create it first: Authentication > Users > Add user.', c_admin_email;
  end if;
  if v_maria is null then
    raise exception 'Account % not found. Create it first: Authentication > Users > Add user.', c_maria_email;
  end if;
  if v_juan is null then
    raise exception 'Account % not found. Create it first: Authentication > Users > Add user.', c_juan_email;
  end if;

  if exists (select 1 from public.vehicles)
     or exists (select 1 from public.reservations)
     or exists (select 1 from public.payments) then
    raise exception 'Sample data is already in place. Delete payments, reservations and vehicles first if you want to start over.';
  end if;

  -- 2. Profile details (the role change is allowed here: owner, no signed-in user) -------
  update public.profiles
     set role = 'admin', full_name = 'Van Rental Admin', phone = '0917 555 0100'
   where id = v_admin;
  update public.profiles
     set full_name = 'Maria Santos', phone = '0917 555 0111', address = '12 Mabini St., Quezon City'
   where id = v_maria;
  update public.profiles
     set full_name = 'Juan Dela Cruz', phone = '0918 555 0122', address = '45 Rizal Ave., Davao City'
   where id = v_juan;

  -- 3. Vans: different sizes and rates; one in maintenance, one archived --------------------
  insert into public.vehicles
    (name, plate_number, seats, transmission, fuel_type, description, image_url, daily_rate, deposit_amount, status)
  values
    ('Suzuki APV GLX', 'NCB 4821', 8, 'manual', 'gasoline',
     'Compact 8-seater for small groups and family trips. Air-conditioned with space for luggage.',
     'https://placehold.co/800x500/png?text=Suzuki+APV+GLX', 2200, 3000, 'available'),
    ('Hyundai Starex Gold', 'VAC 2093', 9, 'automatic', 'diesel',
     'Comfortable 9-seat automatic with reclining seats. A smooth ride for city and provincial trips.',
     'https://placehold.co/800x500/png?text=Hyundai+Starex+Gold', 3200, 4000, 'available'),
    ('Hyundai Staria', 'DEA 7716', 9, 'automatic', 'diesel',
     'Modern 9-seater with captain-style seats and rear air vents. Currently in the workshop.',
     'https://placehold.co/800x500/png?text=Hyundai+Staria', 6500, 8000, 'maintenance'),
    ('Toyota Alphard', 'NGT 3350', 7, 'automatic', 'gasoline',
     'Premium 7-seater with leather captain seats, ideal for VIP transfers and special occasions.',
     'https://placehold.co/800x500/png?text=Toyota+Alphard', 8500, 10000, 'available'),
    ('Toyota HiAce GL Grandia', 'CAX 9184', 12, 'automatic', 'diesel',
     'Spacious 12-seater with a high roof and rear air-conditioning, popular for tours.',
     'https://placehold.co/800x500/png?text=Toyota+HiAce+Grandia', 5000, 6000, 'available'),
    ('Nissan NV350 Urvan Premium', 'NDK 6402', 15, 'manual', 'diesel',
     '15-seat van with a wide aisle and strong air-conditioning for group travel.',
     'https://placehold.co/800x500/png?text=Nissan+NV350+Urvan', 4000, 5000, 'available'),
    ('Toyota HiAce Commuter Deluxe', 'AAQ 1578', 15, 'manual', 'diesel',
     '15-seat commuter van, reliable for long drives and airport transfers.',
     'https://placehold.co/800x500/png?text=Toyota+HiAce+Commuter', 4500, 5000, 'available'),
    ('Mitsubishi L300 FB Exceed', 'ABL 8839', 16, 'manual', 'diesel',
     '16-seat utility van, retired from the fleet.',
     'https://placehold.co/800x500/png?text=Mitsubishi+L300+FB', 3500, 4000, 'archived');
  get diagnostics v_n = row_count;
  if v_n <> 8 then raise exception 'Expected to insert 8 vans, inserted %', v_n; end if;

  -- 4. Reservations -------------------------------------------------------------------------
  -- Triggers are off only so past dates and ready-made statuses can be inserted. Every column
  -- the triggers normally fill (rate, total, decision) is filled here by the same formulas.
  -- The no-overlap constraint is NOT a trigger, so it still protects the data.
  alter table public.reservations disable trigger user;

  insert into public.reservations
    (customer_id, vehicle_id, start_date, end_date, daily_rate_at_booking, total_amount, status,
     contact_phone, customer_notes, admin_notes, decided_by, decided_at, created_at, updated_at)
  select
    case r.who when 'maria' then v_maria else v_juan end,
    v.id,
    v_today + r.s,
    v_today + r.e,
    v.daily_rate,
    ((r.e - r.s + 1) * v.daily_rate)::numeric(10,2),
    r.status::public.reservation_status,
    case r.who when 'maria' then '0917 555 0111' else '0918 555 0122' end,
    r.cust_note,
    r.admin_note,
    case when r.decided then v_admin end,
    case when r.decided then ((v_today + r.created)::timestamp + interval '12 hours') at time zone 'Asia/Manila' end,
    ((v_today + r.created)::timestamp + interval '9 hours') at time zone 'Asia/Manila',
    coalesce(
      case when r.decided then ((v_today + r.created)::timestamp + interval '12 hours') at time zone 'Asia/Manila' end,
      ((v_today + r.created)::timestamp + interval '9 hours') at time zone 'Asia/Manila')
  from (values
    -- who,    van plate,  start, end, status,      created, decided, customer note,                          admin note
    ('maria', 'NDK 6402',  -45,  -42, 'completed',  -50,     true,  'Company outing, 14 passengers.',          null),
    ('juan',  'ABL 8839',  -30,  -28, 'completed',  -34,     true,  'Family reunion trip.',                    null),
    ('maria', 'NCB 4821',  -20,  -18, 'completed',  -24,     true,  'Weekend getaway with friends.',           null),
    ('juan',  'CAX 9184',  -12,  -10, 'completed',  -16,     true,  'School field trip.',                      null),
    ('maria', 'VAC 2093',   -1,    2, 'confirmed',   -6,     true,  'Airport pick-up and island tour.',        null),
    ('juan',  'AAQ 1578',    5,    9, 'confirmed',   -4,     true,  'Wedding guests transport.',               null),
    ('maria', 'NGT 3350',   14,   16, 'confirmed',   -3,     true,  'Visiting relatives, need a premium van.', null),
    ('juan',  'CAX 9184',   20,   22, 'cancelled',   -5,     true,  'Church retreat.',
        'Cancelled at the customer''s request. Deposit refunded.'),
    ('maria', 'NDK 6402',   10,   11, 'cancelled',   -2,     false, 'Day trip with colleagues.',               null),
    ('juan',  'NGT 3350',   14,   15, 'rejected',    -2,     true,  'Birthday celebration.',
        'Van already booked by another customer for these dates.'),
    ('maria', 'NCB 4821',   25,   28, 'pending',     -1,     false, 'Family holiday, 7 passengers.',           null),
    ('juan',  'NCB 4821',   26,   29, 'pending',     -1,     false, 'Company team building.',                  null),
    ('juan',  'VAC 2093',    7,    8, 'pending',      0,     false, 'Need a child seat if possible.',          null)
  ) as r(who, plate, s, e, status, created, decided, cust_note, admin_note)
  join public.vehicles v on v.plate_number = r.plate;
  get diagnostics v_n = row_count;
  if v_n <> 13 then raise exception 'Expected to insert 13 reservations, inserted %', v_n; end if;

  alter table public.reservations enable trigger user;

  -- 5. Payments: paid, partial, unpaid, voided and refunded cases ----------------------------
  insert into public.payments
    (reservation_id, amount, kind, method, reference_no, paid_at, notes, status, recorded_by)
  select
    res.id,
    p.amount,
    p.kind::public.payment_kind,
    p.method::public.payment_method,
    p.ref,
    v_today + p.d,
    p.note,
    p.pstatus::public.payment_status,
    v_admin
  from (values
    -- who,    van plate,  start, amount, kind,            method,          reference,        paid (days from today), note,                                  status
    ('maria', 'NDK 6402',  -45,  5000,  'deposit',        'cash',          null,             -46, 'Deposit received.',                        'recorded'),
    ('maria', 'NDK 6402',  -45, 11000,  'rental_payment', 'bank_transfer', 'BPI-402917',     -42, 'Settled on return.',                       'recorded'),
    ('juan',  'ABL 8839',  -30,  4000,  'deposit',        'e_wallet',      'GCASH-77310045', -31, null,                                       'recorded'),
    ('juan',  'ABL 8839',  -30,  6500,  'rental_payment', 'cash',          null,             -28, null,                                       'recorded'),
    ('maria', 'NCB 4821',  -20,  3000,  'deposit',        'cash',          null,             -21, null,                                       'recorded'),
    ('maria', 'NCB 4821',  -20,  2000,  'rental_payment', 'cash',          null,             -18, 'Partial payment on return.',               'recorded'),
    ('juan',  'CAX 9184',  -12,  6000,  'deposit',        'bank_transfer', 'BDO-118820',     -14, null,                                       'recorded'),
    ('juan',  'CAX 9184',  -12,  9000,  'rental_payment', 'bank_transfer', 'BDO-119544',     -10, null,                                       'recorded'),
    ('juan',  'CAX 9184',  -12,  9000,  'rental_payment', 'bank_transfer', 'BDO-119544',     -10, 'Duplicate entry.',                         'voided'),
    ('maria', 'VAC 2093',   -1,  4000,  'deposit',        'e_wallet',      'GCASH-77418802',  -2, null,                                       'recorded'),
    ('maria', 'VAC 2093',   -1,  4000,  'rental_payment', 'cash',          null,              -1, 'First installment.',                       'recorded'),
    ('maria', 'NGT 3350',   14, 10000,  'deposit',        'bank_transfer', 'BPI-405512',      -2, 'Deposit to hold the van.',                 'recorded'),
    ('juan',  'CAX 9184',   20,  6000,  'deposit',        'cash',          null,              -4, null,                                       'recorded'),
    ('juan',  'CAX 9184',   20,  6000,  'refund',         'cash',          null,              -1, 'Booking cancelled; deposit refunded.',     'recorded')
  ) as p(who, plate, s, amount, kind, method, ref, d, note, pstatus)
  join public.vehicles v on v.plate_number = p.plate
  join public.reservations res
    on res.vehicle_id = v.id
   and res.start_date = v_today + p.s
   and res.customer_id = case p.who when 'maria' then v_maria else v_juan end;
  get diagnostics v_n = row_count;
  if v_n <> 14 then raise exception 'Expected to insert 14 payments, inserted %', v_n; end if;
end
$seed$;
