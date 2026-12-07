# Van Rental

A web-based van rental system. Customers browse vans, check rates and availability, submit reservations and track their status. Administrators manage vehicles, customers, reservations, payment records and rental reports.

Blazor WebAssembly (.NET 10) + Tailwind CSS v4 + Supabase (Postgres, Auth, Storage). There is no custom API server: the database's Row Level Security rules are the real security.

## Status

| Part | State |
|---|---|
| Database (schema, rules, security, sample data) | Done |
| App foundation (sign-in, roles, errors, helpers, tests) | Done |
| Customer portal: catalog, availability, reservation form, My bookings | Done, awaiting first run |
| Admin dashboard: shell and counts, vehicles, reservation review | Done, awaiting first run |
| Admin: payments, customers, reports | Done, awaiting first run |
| Rental reports, deployment, final polish | After that |

The code was written without being compiled, against Supabase C# SDK version 8 (System.Text.Json). The first `dotnet build` may report errors in the places that call the Supabase SDK. See "If the build fails" below.

## Setup (Windows)

1. Install the .NET 10 SDK and check `dotnet --version` prints 10.x.
2. Create a Supabase project, then run the files in `database\` in the SQL editor, in the order listed below.
3. Download the Tailwind CLI (no Node.js needed):
   `powershell -ExecutionPolicy Bypass -File tools\get-tailwind.ps1`
4. Open `src\VanRental.Web\wwwroot\appsettings.Development.json` and paste your **publishable** key (starts with `sb_publishable_`) and check the project URL.
   - The file is ignored by Git, so your own values never reach the repository.
   - Only the project URL and the publishable key ever belong in these files. Never put the secret key, a `service_role` key or the database password in them.
5. For a published (Release) build, copy that file to `appsettings.Production.json` in the same folder.

Supabase free projects pause when idle. If the app cannot load data, restore the project from the Supabase dashboard.

## Run

```powershell
dotnet build
dotnet test
dotnet watch --project src\VanRental.Web --launch-profile http
```

The app opens at http://localhost:5190.

## If the build fails

Send the first few errors, with the file name and line. The most likely places are calls into the Supabase SDK:
`client.From<T>()`, `Filter(...)`, `Set(...).Update()`, `Delete()`, `Insert(...)`, `Rpc(...)`, `client.Auth.SignIn / SignUp / SignOut / RefreshSession`, `client.Auth.CurrentUser`, `SupabaseOptions.SessionHandler`, and the `Supabase.Gotrue` session-persistence interface. Also possible: `AddCascadingAuthenticationState()` and the router's `NotFoundPage` parameter.

## Check a published build (Release, trimmed)

```powershell
dotnet publish src\VanRental.Web -c Release -o artifacts\publish-test
dotnet tool install --global dotnet-serve
dotnet serve --directory artifacts\publish-test\wwwroot --port 5080 --fallback-file index.html
```

## Pages

| Address | Who | What |
|---|---|---|
| `/` | Everyone | Home |
| `/vans` | Everyone | Van catalog with filters and name search |
| `/availability` | Everyone | Pick dates, see free vans and the total cost |
| `/signin`, `/signup` | Visitors | Sign in, create an account |
| `/reserve/{van id}` | Signed in | Reservation form with price breakdown |
| `/bookings`, `/bookings/{id}` | Signed in | My bookings, booking detail, cancel while pending |
| `/account` | Signed in | My profile |
| `/admin` | Admins | Dashboard with live counts |
| `/admin/vehicles`, `/admin/vehicles/new`, `/admin/vehicles/{id}` | Admins | Vehicle list, add and edit van, archive or delete |
| `/admin/reservations`, `/admin/reservations/{id}` | Admins | Reservation queue, review, approve, reject, complete, cancel |
| `/admin/reservations/{id}/payments` | Admins | Record payments, void a mistake, see amount paid and balance due |
| `/admin/payments` | Admins | Every payment, with filters and a net total |
| `/admin/customers`, `/admin/customers/{id}` | Admins | Customer list and search, contact details, rental history |
| `/admin/reports` | Admins | Van utilization, rentals, revenue and outstanding balances for a period |

## Database

SQL files in `database\` are run in the Supabase SQL editor, in this order:

| Order | File | Purpose |
|---|---|---|
| 1 | `001_enums_and_tables.sql` | Enums, tables, constraints, indexes, RLS switched on |
| 2 | `002_functions_and_triggers.sql` | Business rules, sign-up trigger, availability and cancel functions, balances view |
| 3 | `003_grants_and_policies.sql` | Grants, policies, the `vehicle-images` Storage bucket |
| 4 | `004_rls_tests.sql` | Role-by-role security tests (rolls itself back; the error text is the report) |
| 5 | `005_seed.sql` | Sample vans, reservations and payments (needs 3 accounts created in the dashboard first) |
| - | `000_reset.sql` | Optional: removes everything 001 to 003 created, so you can start over |

Before `005_seed.sql`, create these accounts in the dashboard (**Authentication, Users, Add user**, with **Auto Confirm User** on): `admin.vanrental@example.com`, `maria.santos@example.com`, `juan.delacruz@example.com`. Choose your own passwords.

## Layout

- `src\VanRental.Web`: the app (`Pages`, `Layout`, `Components`, `Models`, `Services`, `Helpers`)
- `tests\VanRental.Tests`: unit tests for the pure helpers (pricing, dates, availability, status flow, payments, catalog filters, bookings, error messages)
- `tools`: the Tailwind CLI downloader (the binary itself is not committed)
- `database`: SQL migrations, tests and seed data

## Rules to keep

- Pages call services; only services call Supabase. Every Supabase call goes through `IDbCall`.
- Every filter value and RPC parameter goes through `DbFormat` (dates, enums, money).
- Date, price and status rules live once in `Helpers` and mirror the database triggers, with the same sentences.
- Page guards (`AuthorizeView`, `[Authorize]`) are convenience only. Security is enforced by the database.
- Out of scope: GPS tracking, online payment gateways, notifications, reviews, chat, driver assignment, multi-branch, PDF invoices.
