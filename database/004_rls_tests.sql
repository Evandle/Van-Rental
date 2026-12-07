-- 004_rls_tests.sql
-- What this does:
--   Acts as anon, customer A, customer B and an admin (SET LOCAL ROLE + request.jwt.claims,
--   back to postgres between checks) and checks every cell of the Step 4 access matrix,
--   plus the extra proofs: B cannot see A's reservations, nobody can self-promote to admin,
--   a customer cannot confirm a reservation or choose a price, overlapping confirmations
--   fail, anon cannot read payments, availability results contain no customer data.
-- It always ends with an error whose text is the report, and rolls everything back.
-- Safe to run any time; re-run it after every schema change.
-- Set v_verbose to true to list every check instead of only the failures.

do $test$
declare
  v_verbose boolean := false;

  v_today  date := (now() at time zone 'Asia/Manila')::date;
  v_a      uuid := gen_random_uuid();
  v_b      uuid := gen_random_uuid();
  v_admin  uuid := gen_random_uuid();
  v_v1 uuid; v_v2 uuid; v_arch uuid; v_spare uuid; v_maint uuid;
  v_rA1 uuid; v_rAarch uuid; v_rB1 uuid; v_rB2 uuid; v_p1 uuid;
  v_storage_ok  boolean := true;
  v_storage_err text;

  v_f1 date; v_f2 date;                       -- dates for new requests
  v_ids_p text; v_ids_v text; v_ids_r text;   -- quoted id lists
  v_s_prof text; v_s_veh text; v_s_res text; v_s_pay text; v_s_bal text; v_s_obj text;
  v_ins_prof text; v_ins_veh text; v_ins_res text; v_ins_res_v2 text;

  rec record;
  v_role text; v_uid uuid; v_claims text;
  v_res text; v_n bigint; v_txt text; v_ok boolean;

  v_total integer := 0; v_fail integer := 0; v_skipped integer := 0;
  v_cur_area text; v_cur_tot integer := 0; v_cur_pass integer := 0;
  v_summary text := '';
  v_lines   text := '';
  v_head    text;
begin
  begin   -- everything in this block is rolled back at the end
    ---------------------------------------------------------------- setup (as postgres)
    perform set_config('request.jwt.claims', '', true);

    insert into auth.users (id, aud, role, email, raw_user_meta_data) values
      (v_a,     'authenticated', 'authenticated', 'rls.a@example.test',     '{"full_name":"RLS Customer A","phone":"0917 000 0001"}'::jsonb),
      (v_b,     'authenticated', 'authenticated', 'rls.b@example.test',     '{"full_name":"RLS Customer B","phone":"0917 000 0002"}'::jsonb),
      (v_admin, 'authenticated', 'authenticated', 'rls.admin@example.test', '{"full_name":"RLS Admin"}'::jsonb);
    update public.profiles set role = 'admin' where id = v_admin;

    insert into public.vehicles (name, plate_number, seats, transmission, fuel_type, daily_rate, deposit_amount, status)
      values ('RLS van 1', 'RLS-001', 10, 'manual', 'diesel', 1000, 500, 'available') returning id into v_v1;
    insert into public.vehicles (name, plate_number, seats, transmission, fuel_type, daily_rate, deposit_amount, status)
      values ('RLS van 2', 'RLS-002', 12, 'automatic', 'diesel', 1500, 800, 'available') returning id into v_v2;
    insert into public.vehicles (name, plate_number, seats, transmission, fuel_type, daily_rate, deposit_amount, status)
      values ('RLS van archived', 'RLS-003', 8, 'manual', 'gasoline', 900, 400, 'available') returning id into v_arch;
    insert into public.vehicles (name, plate_number, seats, transmission, fuel_type, daily_rate, deposit_amount, status)
      values ('RLS van spare', 'RLS-004', 8, 'manual', 'gasoline', 900, 400, 'available') returning id into v_spare;
    insert into public.vehicles (name, plate_number, seats, transmission, fuel_type, daily_rate, deposit_amount, status)
      values ('RLS van maintenance', 'RLS-005', 8, 'manual', 'gasoline', 900, 400, 'maintenance') returning id into v_maint;

    perform set_config('request.jwt.claims', json_build_object('sub', v_a, 'role', 'authenticated')::text, true);
    insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
      values (v_v1,   v_today + 10, v_today + 12, '0917 000 0001') returning id into v_rA1;
    insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
      values (v_arch, v_today + 20, v_today + 21, '0917 000 0001') returning id into v_rAarch;

    perform set_config('request.jwt.claims', json_build_object('sub', v_b, 'role', 'authenticated')::text, true);
    insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
      values (v_v2, v_today + 10, v_today + 11, '0917 000 0002') returning id into v_rB1;
    insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
      values (v_v1, v_today + 11, v_today + 13, '0917 000 0002') returning id into v_rB2;  -- overlaps A's pending request

    perform set_config('request.jwt.claims', json_build_object('sub', v_admin, 'role', 'authenticated')::text, true);
    insert into public.payments (reservation_id, amount, kind, method, recorded_by)
      values (v_rA1, 500, 'deposit', 'cash', v_admin) returning id into v_p1;

    perform set_config('request.jwt.claims', '', true);
    update public.vehicles set status = 'archived' where id = v_arch;

    -- one storage object for the storage checks (skipped if this setup fails)
    begin
      insert into storage.objects (bucket_id, name) values ('vehicle-images', 'rls-test/existing.png');
    exception when others then
      v_storage_ok  := false;
      v_storage_err := sqlstate || ' ' || sqlerrm;
    end;

    v_f1 := v_today + 60;
    v_f2 := v_today + 62;
    v_ids_p := format('%L, %L, %L', v_a, v_b, v_admin);
    v_ids_v := format('%L, %L, %L', v_v1, v_v2, v_arch);
    v_ids_r := format('%L, %L, %L, %L', v_rA1, v_rAarch, v_rB1, v_rB2);

    v_s_prof := format('select 1 from public.profiles where id in (%s)', v_ids_p);
    v_s_veh  := format('select 1 from public.vehicles where id in (%s)', v_ids_v);
    v_s_res  := format('select 1 from public.reservations where id in (%s)', v_ids_r);
    v_s_pay  := format('select 1 from public.payments where reservation_id = %L', v_rA1);
    v_s_bal  := format('select 1 from public.reservation_balances where reservation_id in (%s)', v_ids_r);
    v_s_obj  := $q$select 1 from storage.objects where bucket_id = 'vehicle-images'$q$;

    v_ins_prof := $q$insert into public.profiles (id, email) values (gen_random_uuid(), 'x@example.test')$q$;
    v_ins_veh  := $q$insert into public.vehicles (name, plate_number, seats, transmission, fuel_type, daily_rate)
                     values ('RLS new van', 'RLS-NEW-1', 8, 'manual', 'diesel', 1200)$q$;
    v_ins_res    := format($q$insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
                              values (%L, %L, %L, '0917 111 2222')$q$, v_v1, v_f1, v_f2);
    v_ins_res_v2 := format($q$insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
                              values (%L, %L, %L, '0917 111 2222')$q$, v_v2, v_f1, v_f2);

    ---------------------------------------------------------------- the checks
    -- columns: who, area, label, kind, sql, expect
    --   kind  count = number of rows the SELECT returns | dml = rows affected (undone afterwards)
    --         value = the single value returned (undone)  | step = like dml but KEPT
    --   expect  a row count / value, or an error: SQLSTATE followed by %. Alternatives: a@@b
    for rec in
      select row_number() over () as n, t.*
      from (values
        -- ================= profiles =================
        ('anon',       'profiles', 'SELECT: denied',                 'count', v_s_prof, '42501%'),
        ('customer_a', 'profiles', 'SELECT: only own row',           'count', v_s_prof, '1'),
        ('customer_b', 'profiles', 'SELECT: only own row',           'count', v_s_prof, '1'),
        ('admin',      'profiles', 'SELECT: all rows',               'count', v_s_prof, '3'),
        ('anon',       'profiles', 'UPDATE: denied',                 'dml',
           format($q$update public.profiles set full_name = 'x' where id = %L$q$, v_a), '42501%'),
        ('customer_a', 'profiles', 'UPDATE: own name allowed',       'dml',
           format($q$update public.profiles set full_name = 'A renamed' where id = %L$q$, v_a), '1'),
        ('customer_a', 'profiles', 'UPDATE: a different user, nothing changes', 'dml',
           format($q$update public.profiles set full_name = 'hacked' where id = %L$q$, v_b), '0'),
        ('customer_a', 'profiles', 'UPDATE: own role refused (no self-promotion)', 'dml',
           format($q$update public.profiles set role = 'admin' where id = %L$q$, v_a), '42501%'),
        ('customer_a', 'profiles', 'UPDATE: own email refused',      'dml',
           format($q$update public.profiles set email = 'z@example.test' where id = %L$q$, v_a), '42501%'),
        ('admin',      'profiles', 'UPDATE: another user phone allowed', 'dml',
           format($q$update public.profiles set phone = '0999 999 9999' where id = %L$q$, v_b), '1'),
        ('admin',      'profiles', 'UPDATE: role through the API refused', 'dml',
           format($q$update public.profiles set role = 'admin' where id = %L$q$, v_b), '42501%'),
        ('customer_a', 'profiles', 'INSERT: denied',                 'dml', v_ins_prof, '42501%'),
        ('admin',      'profiles', 'INSERT: denied',                 'dml', v_ins_prof, '42501%'),
        ('customer_a', 'profiles', 'DELETE: denied',                 'dml',
           format($q$delete from public.profiles where id = %L$q$, v_a), '42501%'),
        ('admin',      'profiles', 'DELETE: denied',                 'dml',
           format($q$delete from public.profiles where id = %L$q$, v_b), '42501%'),

        -- ================= vehicles =================
        ('anon',       'vehicles', 'SELECT: non-archived only',      'count', v_s_veh, '2'),
        ('customer_a', 'vehicles', 'SELECT: non-archived + archived van they booked', 'count', v_s_veh, '3'),
        ('customer_b', 'vehicles', 'SELECT: non-archived only',      'count', v_s_veh, '2'),
        ('admin',      'vehicles', 'SELECT: all',                    'count', v_s_veh, '3'),
        ('anon',       'vehicles', 'INSERT: denied',                 'dml', v_ins_veh, '42501%'),
        ('customer_a', 'vehicles', 'INSERT: denied',                 'dml', v_ins_veh, '42501%'),
        ('admin',      'vehicles', 'INSERT: allowed',                'dml', v_ins_veh, '1'),
        ('anon',       'vehicles', 'UPDATE: denied',                 'dml',
           format($q$update public.vehicles set daily_rate = 1111 where id = %L$q$, v_v1), '42501%'),
        ('customer_a', 'vehicles', 'UPDATE: nothing changes',        'dml',
           format($q$update public.vehicles set daily_rate = 1111 where id = %L$q$, v_v1), '0'),
        ('admin',      'vehicles', 'UPDATE: allowed',                'dml',
           format($q$update public.vehicles set daily_rate = 1111 where id = %L$q$, v_v1), '1'),
        ('anon',       'vehicles', 'DELETE: denied',                 'dml',
           format($q$delete from public.vehicles where id = %L$q$, v_spare), '42501%'),
        ('customer_a', 'vehicles', 'DELETE: nothing changes',        'dml',
           format($q$delete from public.vehicles where id = %L$q$, v_spare), '0'),
        ('admin',      'vehicles', 'DELETE: van without reservations allowed', 'dml',
           format($q$delete from public.vehicles where id = %L$q$, v_spare), '1'),
        ('admin',      'vehicles', 'DELETE: van with reservations refused (archive instead)', 'dml',
           format($q$delete from public.vehicles where id = %L$q$, v_v1), '23503%'),

        -- ================= reservations =================
        ('anon',       'reservations', 'SELECT: denied',             'count', v_s_res, '42501%'),
        ('customer_a', 'reservations', 'SELECT: only own rows',      'count', v_s_res, '2'),
        ('customer_b', 'reservations', 'SELECT: only own rows',      'count', v_s_res, '2'),
        ('admin',      'reservations', 'SELECT: all rows',           'count', v_s_res, '4'),
        ('customer_b', 'reservations', 'SELECT: cannot see customer A by id', 'count',
           format('select 1 from public.reservations where id = %L', v_rA1), '0'),
        ('customer_a', 'reservations', 'SELECT: cannot see customer B by id', 'count',
           format('select 1 from public.reservations where id = %L', v_rB1), '0'),
        ('anon',       'reservations', 'INSERT: denied',             'dml', v_ins_res, '42501%'),
        ('customer_a', 'reservations', 'INSERT: valid request allowed', 'dml', v_ins_res, '1'),
        ('customer_a', 'reservations', 'INSERT: spoofed customer, status, price and decision are overwritten', 'value',
           format($q$with ins as (
                       insert into public.reservations
                         (customer_id, vehicle_id, start_date, end_date, contact_phone,
                          status, daily_rate_at_booking, total_amount, decided_by, decided_at, admin_notes)
                       values (%L, %L, %L, %L, '0917 111 2222', 'confirmed', 1, 1, %L, now(), 'sneaky')
                       returning customer_id, status, daily_rate_at_booking, total_amount, decided_by, admin_notes)
                     select customer_id::text || '|' || status::text || '|' || daily_rate_at_booking::text || '|'
                            || total_amount::text || '|' || coalesce(decided_by::text, 'null') || '|'
                            || coalesce(admin_notes, 'null')
                     from ins$q$, v_b, v_v1, v_f1, v_f2, v_b),
           format('%s|pending|1000.00|3000.00|null|null', v_a)),
        ('customer_a', 'reservations', 'INSERT: past start date refused', 'dml',
           format($q$insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
                     values (%L, %L, %L, '0917')$q$, v_v1, v_today - 1, v_today + 1), 'P0001%past%'),
        ('customer_a', 'reservations', 'INSERT: van in maintenance refused', 'dml',
           format($q$insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
                     values (%L, %L, %L, '0917')$q$, v_maint, v_f1, v_f2), 'P0001%not available%'),
        ('customer_a', 'reservations', 'INSERT: archived van refused', 'dml',
           format($q$insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
                     values (%L, %L, %L, '0917')$q$, v_arch, v_f1, v_f2), 'P0001%not available%'),
        ('customer_a', 'reservations', 'UPDATE: own row directly, nothing changes', 'dml',
           format($q$update public.reservations set contact_phone = '0000' where id = %L$q$, v_rA1), '0'),
        ('customer_a', 'reservations', 'UPDATE: cannot set own status directly', 'dml',
           format($q$update public.reservations set status = 'cancelled' where id = %L$q$, v_rA1), '0'),
        ('customer_b', 'reservations', 'UPDATE: another customer, nothing changes', 'dml',
           format($q$update public.reservations set status = 'cancelled' where id = %L$q$, v_rA1), '0'),
        ('admin',      'reservations', 'UPDATE: allowed (admin note)', 'dml',
           format($q$update public.reservations set admin_notes = 'checked' where id = %L$q$, v_rA1), '1'),
        ('admin',      'reservations', 'UPDATE: admin can cancel a pending request', 'dml',
           format($q$update public.reservations set status = 'cancelled' where id = %L$q$, v_rA1), '1'),
        ('admin',      'reservations', 'INSERT: allowed (becomes the admin''s own pending request)', 'dml', v_ins_res_v2, '1'),
        ('anon',       'reservations', 'DELETE: denied',             'dml',
           format($q$delete from public.reservations where id = %L$q$, v_rA1), '42501%'),
        ('customer_a', 'reservations', 'DELETE: denied',             'dml',
           format($q$delete from public.reservations where id = %L$q$, v_rA1), '42501%'),
        ('admin',      'reservations', 'DELETE: denied',             'dml',
           format($q$delete from public.reservations where id = %L$q$, v_rA1), '42501%'),
        ('anon',       'reservations', 'cancel_my_reservation: denied', 'dml',
           format($q$select public.cancel_my_reservation(%L)$q$, v_rA1), '42501%'),
        ('customer_b', 'reservations', 'cancel_my_reservation: cannot cancel someone else''s', 'dml',
           format($q$select public.cancel_my_reservation(%L)$q$, v_rA1), 'P0001%cannot be cancelled%'),
        ('customer_a', 'reservations', 'cancel_my_reservation: own pending allowed', 'dml',
           format($q$select public.cancel_my_reservation(%L)$q$, v_rA1), '1'),
        ('admin',      'reservations', 'cancel_my_reservation: only the owner''s own pending', 'dml',
           format($q$select public.cancel_my_reservation(%L)$q$, v_rA1), 'P0001%cannot be cancelled%'),

        -- ================= payments =================
        ('anon',       'payments', 'SELECT: denied',                 'count', v_s_pay, '42501%'),
        ('customer_a', 'payments', 'SELECT: sees nothing (even own booking)', 'count', v_s_pay, '0'),
        ('customer_b', 'payments', 'SELECT: sees nothing',           'count', v_s_pay, '0'),
        ('admin',      'payments', 'SELECT: allowed',                'count', v_s_pay, '1'),
        ('anon',       'payments', 'INSERT: denied',                 'dml',
           format($q$insert into public.payments (reservation_id, amount, kind, method, recorded_by)
                     values (%L, 100, 'deposit', 'cash', %L)$q$, v_rA1, v_a), '42501%'),
        ('customer_a', 'payments', 'INSERT: refused',                'dml',
           format($q$insert into public.payments (reservation_id, amount, kind, method, recorded_by)
                     values (%L, 100, 'deposit', 'cash', %L)$q$, v_rA1, v_a), '42501%'),
        ('admin',      'payments', 'INSERT: allowed (recorded by self)', 'dml',
           format($q$insert into public.payments (reservation_id, amount, kind, method, recorded_by)
                     values (%L, 100, 'deposit', 'cash', %L)$q$, v_rA1, v_admin), '1'),
        ('admin',      'payments', 'INSERT: recorded_by someone else refused', 'dml',
           format($q$insert into public.payments (reservation_id, amount, kind, method, recorded_by)
                     values (%L, 100, 'deposit', 'cash', %L)$q$, v_rA1, v_a), '42501%'),
        ('anon',       'payments', 'UPDATE: denied',                 'dml',
           format($q$update public.payments set status = 'voided' where id = %L$q$, v_p1), '42501%'),
        ('customer_a', 'payments', 'UPDATE: nothing changes',        'dml',
           format($q$update public.payments set status = 'voided' where id = %L$q$, v_p1), '0'),
        ('admin',      'payments', 'UPDATE: void allowed',           'dml',
           format($q$update public.payments set status = 'voided' where id = %L$q$, v_p1), '1'),
        ('admin',      'payments', 'UPDATE: changing the amount refused', 'dml',
           format($q$update public.payments set amount = 1 where id = %L$q$, v_p1), '42501%'),
        ('anon',       'payments', 'DELETE: denied',                 'dml',
           format($q$delete from public.payments where id = %L$q$, v_p1), '42501%'),
        ('customer_a', 'payments', 'DELETE: denied',                 'dml',
           format($q$delete from public.payments where id = %L$q$, v_p1), '42501%'),
        ('admin',      'payments', 'DELETE: denied (void instead)',  'dml',
           format($q$delete from public.payments where id = %L$q$, v_p1), '42501%'),

        -- ================= reservation_balances =================
        ('anon',       'balances', 'SELECT: denied',                 'count', v_s_bal, '42501%'),
        ('customer_a', 'balances', 'SELECT: returns 0 rows',         'count', v_s_bal, '0'),
        ('customer_b', 'balances', 'SELECT: returns 0 rows',         'count', v_s_bal, '0'),
        ('admin',      'balances', 'SELECT: all rows',               'count', v_s_bal, '4'),
        ('admin',      'balances', 'paid, balance and state for the deposit-only booking', 'value',
           format($q$select amount_paid::text || '|' || balance_due::text || '|' || payment_state
                     from public.reservation_balances where reservation_id = %L$q$, v_rA1),
           '500.00|2500.00|partial'),

        -- ================= functions =================
        ('anon',       'functions', 'is_admin(): denied',            'dml', 'select public.is_admin()', '42501%'),
        ('customer_a', 'functions', 'is_admin(): false for a customer', 'value', 'select public.is_admin()::text', 'false'),
        ('admin',      'functions', 'is_admin(): true for an admin', 'value', 'select public.is_admin()::text', 'true'),
        ('anon',       'functions', 'internal overlap helper: denied', 'dml',
           format($q$select public.vehicle_has_blocking_overlap(%L, %L, %L)$q$, v_v1, v_f1, v_f2), '42501%'),
        ('customer_a', 'functions', 'internal overlap helper: denied', 'dml',
           format($q$select public.vehicle_has_blocking_overlap(%L, %L, %L)$q$, v_v1, v_f1, v_f2), '42501%'),
        ('admin',      'functions', 'internal overlap helper: denied', 'dml',
           format($q$select public.vehicle_has_blocking_overlap(%L, %L, %L)$q$, v_v1, v_f1, v_f2), '42501%'),

        -- ================= confirmation rules (these steps are KEPT, in order) =================
        ('admin',      'confirmation', 'admin approves customer A''s request', 'step',
           format($q$update public.reservations set status = 'confirmed' where id = %L$q$, v_rA1), '1'),
        ('admin',      'confirmation', 'second overlapping confirmation refused', 'dml',
           format($q$update public.reservations set status = 'confirmed' where id = %L$q$, v_rB2), 'P0001%already booked%'),
        ('customer_b', 'confirmation', 'new request over a confirmed booking refused', 'dml',
           format($q$insert into public.reservations (vehicle_id, start_date, end_date, contact_phone)
                     values (%L, %L, %L, '0917')$q$, v_v1, v_today + 11, v_today + 12), 'P0001%already booked%'),

        -- ================= availability =================
        ('anon',       'availability', 'booked van is left out',     'count',
           format('select 1 from public.get_available_vehicles(%L, %L) where id = %L', v_today + 10, v_today + 12, v_v1), '0'),
        ('customer_a', 'availability', 'booked van is left out (signed in)', 'count',
           format('select 1 from public.get_available_vehicles(%L, %L) where id = %L', v_today + 10, v_today + 12, v_v1), '0'),
        ('anon',       'availability', 'free van is listed',         'count',
           format('select 1 from public.get_available_vehicles(%L, %L) where id = %L', v_today + 30, v_today + 31, v_v1), '1'),
        ('anon',       'availability', 'van in maintenance is left out', 'count',
           format('select 1 from public.get_available_vehicles(%L, %L) where id = %L', v_today + 30, v_today + 31, v_maint), '0'),
        ('anon',       'availability', 'a pending request does not block', 'count',
           format('select 1 from public.get_available_vehicles(%L, %L) where id = %L', v_today + 10, v_today + 11, v_v2), '1'),
        ('anon',       'availability', 'return before pick-up refused', 'dml',
           format('select * from public.get_available_vehicles(%L, %L)', v_today + 31, v_today + 30), 'P0001%on or after%'),
        ('anon',       'availability', 'result has van columns only, no customer data', 'value',
           format($q$select string_agg(k, ',' order by k collate "C")
                     from (select distinct jsonb_object_keys(to_jsonb(f)) as k
                           from public.get_available_vehicles(%L, %L) f) s$q$, v_today + 30, v_today + 31),
           'daily_rate,deposit_amount,description,fuel_type,id,image_url,name,seats,transmission'),

        -- ================= the exclusion constraint itself (triggers off, as owner) =================
        ('owner',      'constraint', 'triggers switched off for this test', 'step',
           'alter table public.reservations disable trigger user', '0'),
        ('owner',      'constraint', 'two overlapping confirmed rows: refused', 'dml',
           format($q$insert into public.reservations
                       (customer_id, vehicle_id, start_date, end_date, daily_rate_at_booking, total_amount, status, contact_phone)
                     values (%L, %L, %L, %L, 1500, 4500, 'confirmed', '0917'),
                            (%L, %L, %L, %L, 1500, 4500, 'confirmed', '0917')$q$,
                  v_a, v_v2, v_today + 80, v_today + 82, v_b, v_v2, v_today + 82, v_today + 84), '23P01%'),
        ('owner',      'constraint', 'back-to-back confirmed rows: accepted', 'dml',
           format($q$insert into public.reservations
                       (customer_id, vehicle_id, start_date, end_date, daily_rate_at_booking, total_amount, status, contact_phone)
                     values (%L, %L, %L, %L, 1500, 4500, 'confirmed', '0917'),
                            (%L, %L, %L, %L, 1500, 4500, 'confirmed', '0917')$q$,
                  v_a, v_v2, v_today + 80, v_today + 82, v_b, v_v2, v_today + 83, v_today + 85), '2'),
        ('owner',      'constraint', 'triggers switched back on',    'step',
           'alter table public.reservations enable trigger user', '0'),

        -- ================= storage (bucket vehicle-images) =================
        ('anon',       'storage', 'SELECT objects: nothing visible', 'count', v_s_obj, '0@@42501%'),
        ('customer_a', 'storage', 'SELECT objects: nothing visible', 'count', v_s_obj, '0@@42501%'),
        ('admin',      'storage', 'SELECT objects: admin sees the test object', 'count',
           v_s_obj || $q$ and name = 'rls-test/existing.png'$q$, '1'),
        ('anon',       'storage', 'INSERT object: denied',           'dml',
           $q$insert into storage.objects (bucket_id, name) values ('vehicle-images', 'rls-test/anon.png')$q$, '42501%'),
        ('customer_a', 'storage', 'INSERT object: denied',           'dml',
           $q$insert into storage.objects (bucket_id, name) values ('vehicle-images', 'rls-test/a.png')$q$, '42501%'),
        ('admin',      'storage', 'INSERT object: allowed',          'dml',
           $q$insert into storage.objects (bucket_id, name) values ('vehicle-images', 'rls-test/admin.png')$q$, '1'),
        ('customer_a', 'storage', 'UPDATE object: nothing changes',  'dml',
           $q$update storage.objects set name = 'rls-test/x.png'
              where bucket_id = 'vehicle-images' and name = 'rls-test/existing.png'$q$, '0@@42501%'),
        ('admin',      'storage', 'UPDATE object: allowed',          'dml',
           $q$update storage.objects set name = 'rls-test/x.png'
              where bucket_id = 'vehicle-images' and name = 'rls-test/existing.png'$q$, '1')
      ) as t(who, area, label, kind, sql, expect)
      order by n
    loop
      -- close the previous area's tally when the area changes
      if v_cur_area is distinct from rec.area then
        if v_cur_area is not null then
          v_summary := v_summary || format(E'\n  %-14s %s of %s passed', v_cur_area, v_cur_pass, v_cur_tot);
        end if;
        v_cur_area := rec.area; v_cur_tot := 0; v_cur_pass := 0;
      end if;

      if rec.area = 'storage' and not v_storage_ok then
        v_skipped := v_skipped + 1;
        continue;
      end if;

      v_total   := v_total + 1;
      v_cur_tot := v_cur_tot + 1;

      v_role := case rec.who when 'anon' then 'anon' when 'owner' then null else 'authenticated' end;
      v_uid  := case rec.who when 'customer_a' then v_a when 'customer_b' then v_b when 'admin' then v_admin end;
      v_claims := case rec.who
                    when 'anon'  then '{"role":"anon"}'
                    when 'owner' then ''
                    else json_build_object('sub', v_uid, 'role', 'authenticated')::text
                  end;

      reset role;
      perform set_config('request.jwt.claims', v_claims, true);
      if v_role is not null then
        execute format('set local role %I', v_role);
      end if;

      v_res := null;
      begin
        begin
          if rec.kind = 'count' then
            execute 'select count(*) from (' || rec.sql || ') s' into v_n;
            v_res := v_n::text;
          elsif rec.kind = 'value' then
            execute rec.sql into v_txt;
            v_res := coalesce(v_txt, 'null');
          else
            execute rec.sql;
            get diagnostics v_n = row_count;
            v_res := v_n::text;
          end if;
          if rec.kind <> 'step' then
            raise exception 'undo this check' using errcode = 'R0002';
          end if;
        exception when sqlstate 'R0002' then
          null;   -- the check's changes are undone; its result is already in v_res
        end;
      exception when others then
        v_res := sqlstate || ' ' || sqlerrm;
      end;
      reset role;

      v_ok := v_res like any (string_to_array(rec.expect, '@@'));
      if v_ok then
        v_cur_pass := v_cur_pass + 1;
      else
        v_fail := v_fail + 1;
      end if;
      if v_verbose or not v_ok then
        v_lines := v_lines || format(E'\n%s [%s] %s: %s -- expected %s, got %s',
                     case when v_ok then 'PASS' else 'FAIL' end,
                     rec.area, rec.who, rec.label, rec.expect, left(v_res, 150));
      end if;
    end loop;

    if v_cur_area is not null then
      v_summary := v_summary || format(E'\n  %-14s %s of %s passed', v_cur_area, v_cur_pass, v_cur_tot);
    end if;
    if v_skipped > 0 then
      v_lines := v_lines || format(E'\nSKIPPED %s storage checks: setup failed with %s', v_skipped, v_storage_err);
    end if;

    raise exception 'roll everything back' using errcode = 'R0001';
  exception when sqlstate 'R0001' then
    null;   -- expected: the counters below survive the rollback
  end;

  v_head := case
              when v_fail > 0    then format('FAILED: %s of %s checks failed', v_fail, v_total)
              when v_skipped > 0 then format('NO FAILURES in %s checks, but %s were skipped', v_total, v_skipped)
              else format('ALL %s CHECKS PASSED', v_total)
            end;

  raise exception E'%\n\nBy area:%\n%\n\n(This error is expected: everything was rolled back.)', v_head, v_summary, v_lines;
end
$test$;
