# SmartParking — MVP Seed Dataset & Demo Guide

## 1. Purpose and scope

The MVP seed creates a repeatable local dataset for developer setup, integration rehearsal and the final presentation. It derives stable UUIDs, registers real bay codes from the built-in GLBs and generates commercial and lifecycle history with the existing pricing and policy code.

| Service | Seeded records |
| --- | --- |
| User | Owners, Operators, Drivers, CARs, site assignments, onboarding and access-decision evidence |
| Facility | Tenants, five published sites, floor/zone and bay inventory, fixed backups and legacy occupied markers matching the open scans |
| Operations | Site state, policies, CAR quotas, monthly coverage, reservation requests, reservations, sessions and allocations |
| Payment | Hourly tariff revisions, monthly pricing and cash purchases, reviewed reservation quotes and orders, parking fees and invoices |

Prepare an authorized local Docker database project and an active development Admin. Owner review requires an active `ADMIN` or `PLATFORM_ADMIN` Account and an active User without an effective lock or administrative restriction. The seed checks the installed schemas and policy history. It initializes supported missing prerequisites and the first platform revision when the target is eligible. The data includes neither login sessions nor live provider transactions or delivery jobs. New reservations, arrival, Scan, departure and realtime observations require normal application actions.

The SPARK-237 compatibility baseline is `fb322e82d0ebcbc84c9cb6276d255d682a3bab4e` on `feature/SPARK-272-operations-local-parking-simulation`, with develop parent `47f32f381a2f7fa8616e5715695b412b52e802d7`. Verify the APIs, frontend and Postman assertions against the revision actually deployed. [Seed script](../../scripts/seed-mvp-data.ps1) · [Seed SQL](../../scripts/database/seeds/mvp/) · [Seed evidence](../../ai/tasks/active/SESSION-20261128-mvp-seed.md) · [Search rehearsal](postman/SPARK-272-manual-test-guide.md)

## 2. Prepare the environment

1. From the repository root, check the branch and revision. Use the reviewed revision or an approved descendant containing the runtime correction. Install or update PowerShell 7 side by side with Windows PowerShell. On Windows with WinGet, choose the appropriate command below, then open a new terminal and run `pwsh -NoProfile`. Use PowerShell **7.6 or newer, Core edition**, hosted on **.NET 10 or newer**. Install the .NET 10 SDK separately for builds if missing. The host SDK does not change the runtime used by an older PowerShell process.
2. Restore the solution, including the UserService BCrypt dependency. Build the two Application projects. The builds also produce their referenced Domain assemblies. The script looks for all four DLLs in `bin/Debug/net10.0` then `bin/Release/net10.0`. Use matching outputs from the same checkout.
3. Prepare Docker Desktop in Linux-container mode and Compose v2. The environment owner must provision an explicitly authorized, disposable project using `compose.schema-integration.yml`, the current workflow schemas, local PostgreSQL 16 roles and a pre-existing active Platform Admin. Enable no environment overrides that redirect the seed target. The general setup script defaults to its fixed local project. Use the repo's schema and local setup procedures to prepare the approved project and volumes rather than assuming default runner targets match it.
4. Confirm the development Admin reviewer is already provisioned through the normal UserService development bootstrap. Disconnect all APIs, workers and other database clients through final verification. The seed needs no extra environment keys.

```powershell
git branch --show-current
git rev-parse HEAD

# Run only the applicable installation command, then open a new terminal.
winget install --id Microsoft.PowerShell --exact
winget upgrade --id Microsoft.PowerShell --exact

pwsh -NoProfile -Command '$PSVersionTable.PSVersion; [Environment]::Version'
dotnet --list-sdks
dotnet restore .\SmartParking.slnx
dotnet build .\src\Services\OperationService\SmartParking.OperationService.Application\SmartParking.OperationService.Application.csproj --no-restore
dotnet build .\src\Services\PaymentService\SmartParking.PaymentService.Application\SmartParking.PaymentService.Application.csproj --no-restore

docker info --format '{{.OSType}}'
docker compose version
docker context show
$project = Read-Host 'Enter the authorized isolated Compose project'
docker compose --project-name $project -f compose.schema-integration.yml ps
```

Confirm one running `user-db`, `facility-db`, `operations-db` and `payment-db`. Reset also needs `notification-db` and `iot-db`. The seed validates local Docker context, Compose labels, named volumes owned by the project, loopback port bindings, database/role/version identity and absence of other database clients. Obtain target authorization before normal execution. [Local setup](../../LOCAL-SETUP.md) · [Reservation environment preparation](postman/SPARK-273-manual-test-guide.md#1-prepare-the-local-stack)

For a specifically authorized new disposable project, prepare its private `.env` and unused loopback ports using Local Setup. This command provisions the database project. The Compose mounts initialize normal new volumes.

```powershell
docker compose --project-name $project --env-file .env -f compose.schema-integration.yml up -d --wait
```

The seed skips ready schemas. For an eligible missing prerequisite, it calls the existing workflow runner with the same root, root `.env`, Compose project, local Docker context and verified database container ID. The prerequisite order is User, Facility, Payment and Operations. A completely absent Facility discovery overlay can be applied from its existing SQL. Partial or unsupported schemas require a reviewed migration.

For a populated User database, the seed runs `scripts/database/test/verify-user-access-schema.sql` on the pinned User container during preflight, before any prerequisite writes. If the verifier reports obsolete permission arrays or missing SPARK-237 structures, back up UserDb, review the existing manual SPARK-237 migration, and rerun the verifier after an authorized migration. The migration removes the legacy arrays irreversibly. Other verifier failures require review of the named prerequisites. Keep all clients disconnected throughout. [Manual migration and verifier commands](test-plans/SPARK-237-branch-verification-test-guide.md#21-migration-database-userdb--bắt-buộc-cho-db-đã-tạo-trước-đó)

The seed validates the fixture before applying the official initial platform revision on an eligible target. The **51h20m** default lookback is synthetic fixture preparation. Only the first effective start is historical. The creation and update timestamps use the database clock, and the row carries a fixture note. The seed can also reuse installed revisions, including a finite current revision and a scheduled successor, when the full ledger and five site-policy choices fit the effective values and bounds.

Existing demo structures can coexist with the MVP fixture. An intersecting site policy must be compatible with the initial platform revision. The inspected DEMO-HQ revision has a **15-minute hold** against the official **five-minute hold** with no approved hold override bound. That specific revision blocks automatic initialization. Have the policy owner approve and perform a separate reconciliation of the hold override (or use an eligible disposable target). The site’s null late-tolerance choice separately blocks reservation acceptance for DEMO-HQ. The MVP seed preserves those rows.

## 3. Run and verify the seed

| Argument | Use |
| --- | --- |
| `-Preview` | Offline inventory and ledger validation with assumed compatible history. Prints identities, scenario labels, amounts, availability. |
| `-ReferenceTime` | Optional ISO date/time with explicit UTC offset or `Z`. Normalizes to UTC. Preview uses it for comparisons. First apply can set the fixture reference. Changing an established reference requires explicit reset. |
| `-IsolatedProject` | Exact authorized Compose project name. Omit to use the prompt. |
| `-FixturePassword` | Optional `SecureString`. Omit for the masked prompt. Use 8–15 characters with an uppercase letter, lowercase letter, digit and special character. Replay requires the original fixture password. |
| `-Reset` | Explicitly rebaseline the existing fixture in place after dependency and timeline checks. Use only on the specifically authorized disposable project. |

```powershell
# Offline preflight and reproducible reference sample
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview -ReferenceTime '2026-11-28T10:00:00Z'

# First apply or ordinary replay, prompting for target and password
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1

# Same operation with an explicitly selected project
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -IsolatedProject $project

# Only for an explicitly authorized reset on the verified disposable target
$newT = [DateTimeOffset]::UtcNow.ToString('o')
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -IsolatedProject $project -Reset -ReferenceTime $newT
```

For a first run, use a reference close to rehearsal so short-lived starting conditions are visible. Enter the password through the masked prompt. Keep it out of commands, shared notes and exported environments. Confirm the script reports verification for all completed service phases and records the applied T. The service phases commit separately. On failure, save the reported phase, committed prefix and T, and keep writers disconnected pending reconciliation.

Ordinary replay checks established rows and preserves their timeline, password hashes and publication versions. Missing, changed or progressed records can stop it. Reset can rewrite matched fixture timestamps if existing Platform and Site policy windows already cover the new timeline. Policy dates and publication evidence are immutable. Later references and ambiguous occupancy can also block Reset. Reconcile a partially committed changed-time reset against the committed User T and other phase anchors before retrying.

After verification, start the User, Facility, Operations and Payment APIs and frontend **against the seeded databases**. The Docker app runner expects `smartpark-schema_default`. For a differently named isolated project, configure the host runners with that project's actual loopback DB ports and private development settings, or use an environment-owner-approved app deployment wired to it. Confirm target identity and the matching broker settings before startup.

```powershell
# Run each API command in its own PowerShell terminal at the repository root.
.\scripts\run-schema-service.ps1 -Service User
.\scripts\run-schema-service.ps1 -Service Facility
.\scripts\run-schema-service.ps1 -Service Operation
.\scripts\run-schema-service.ps1 -Service Payment

# In a separate terminal, after setting the documented frontend API origins.
Set-Location .\FE
npm ci
npm run dev
```

Verify `/health` at default host ports 5035, 5045, 5055 and 5065, then sign in through the frontend. Health proves reachability. Check role scope and fixture reads separately. [Local setup and frontend launch](../../LOCAL-SETUP.md) · [Postman MVP checks 33–49](postman/SPARK-272-manual-test-guide.md)

## 4. Understand the fixture clock

T is the UTC dataset anchor. The script captures execution time separately. Replay keeps T. A successful authorized reset can choose a new T. Applications still evaluate current facts against their actual clocks.

| Example | Fixture time |
| --- | --- |
| Historical completed, cancelled, expired and no-show reservations | Fifteen rounds distributed across installed compatible history. Preview assumes a 90-day history. |
| Early arrival at MVP-01 | Booking starts T−35m. Entry is T−39m and observed scan T−31m. |
| Overstay at MVP-04 | Booking and allocation end T−5m. Its scanned session remains open. |
| Pending payment at MVP-01 | Admitted T−1m. In the preview policy its hold expires at T+4m and the stay begins T+3h. |
| Protection booking at MVP-02 | Preview starts T+2h for one hour. Protection starts T−2h under the four-hour window. Installed lead and protection values can move this fixture. |
| Standard future rounds | Start T+5h through T+23h in two-hour steps. Most last one hour. Driver 01's T+23h zero case is 15 minutes. |
| Monthly coverage | Starts T−1 day and ends one local calendar month after the start in Asia/Ho_Chi_Minh. |
| Commercial revisions | Tariff, monthly plan and financial history begins T−90 days. The seeded site policy begins within the compatible installed platform history. |

Within minutes the pending-hold example may be stale. Within hours the protection and early future cases move out of their intended windows. After T+24h, all the scheduled future cases have ended. Use historical views for elapsed fixtures, create a fresh booking to demonstrate expiry, or arrange a fresh isolated dataset for the presentation.

## 5. Dataset catalogue

### Accounts and vehicles

All 18 fixture users and Accounts are active and email-verified. The seed uses an existing active development Platform Admin as onboarding reviewer. Its identity is environment-specific. The fixture supplies no Admin login or bypass for bot challenges, MFA or current role and site checks.

| Role | Seeded login | Scope or registered plates |
| --- | --- | --- |
| Owner | owner01@mvpseed.example.test | MVP-01, MVP-02, MVP-03 |
| Owner | owner02@mvpseed.example.test | MVP-04, MVP-05 |
| Operator | operator01@mvpseed.example.test, operator02@mvpseed.example.test | MVP-01 |
| Operator | operator03@mvpseed.example.test, operator04@mvpseed.example.test | MVP-02 |
| Operator | operator05@mvpseed.example.test, operator06@mvpseed.example.test | MVP-03 |
| Operator | operator07@mvpseed.example.test, operator08@mvpseed.example.test | MVP-04 |
| Operator | operator09@mvpseed.example.test, operator10@mvpseed.example.test | MVP-05 |
| Driver 01 | driver01@mvpseed.example.test | 51M-910.11, 51M-910.12, 51M-910.13 |
| Driver 02 | driver02@mvpseed.example.test | 51M-910.21, 51M-910.22, 51M-910.23 |
| Driver 03 | driver03@mvpseed.example.test | 51M-910.31, 51M-910.32, 51M-910.33 |
| Driver 04 | driver04@mvpseed.example.test | 51M-910.41, 51M-910.42, 51M-910.43 |
| Driver 05 | driver05@mvpseed.example.test | 51M-910.51, 51M-910.52, 51M-910.53 |
| Driver 06 | driver06@mvpseed.example.test | 51M-910.61. Empty baseline history. |

Plate order in each row is vehicle 1, 2, 3. API fixtures commonly use normalized plates such as `51M91052`. Cancellation evidence and the pending case belong to the lifecycle ledger. Use normal runtime policy checks for current access restrictions.

### Facilities, pricing and site policy

All five sites are CAR fixtures. Each floor has a child zone. The address format is **Cổng mô phỏng NN, khu thử nghiệm MVPSEED, TP.HCM**, using the site suffix. The source creates 9 floors, 9 child zones, 256 named bays, 236 non-backup bays and 20 fixed backups. Non-backup includes any special GLB-defined bay types. The fixture publishes the five sites, with onboarding evidence for MVP-01 and MVP-04. The other three use the isolated fixture publication exception. No maintenance window is seeded. Installed maintenance intersecting the fixture can block the run.

| Site and name | Coordinates | Owner / Operators | Layout and bays | Non-backup / backup |
| --- | --- | --- | --- | --- |
| MVP-01 MVPSEED Bến Đỗ Ven Kênh | 10.785, 106.705 | 01 / 01–02 | Outdoor, OutdoorParking 48 | 46 / 2 |
| MVP-02 MVPSEED Nhà Xe Nhiều Tầng | 10.748, 106.690 | 01 / 03–04 | Multi-storey, Floor_G 20, Floor_L1 18, Floor_L2 26 | 60 / 4 |
| MVP-03 MVPSEED Hầm Đỗ Phía Bắc | 10.838, 106.715 | 01 / 05–06 | Basement, Floor_B1 24 and Floor_B2 24 | 42 / 6 |
| MVP-04 MVPSEED Sân Đỗ Phía Nam | 10.660, 106.750 | 02 / 07–08 | Outdoor, OutdoorParking 48 | 45 / 3 |
| MVP-05 MVPSEED Hầm Đỗ Đông Bắc | 10.995, 106.860 | 02 / 09–10 | Basement, Floor_B1 24 and Floor_B2 24 | 43 / 5 |

The GLBs are `outdoor_parking_lot.glb`, `indoor_parking_lot.glb` and `underground_parking_lot.glb`. Use those built-in models to match the registered codes. Custom browser model state can mask the association. Confirm publication afterward if an Owner edits a publication-sensitive field.

| Site | VND/hour | Grace | Active CAR quota | Site late arrival override | Monthly VND |
| --- | ---: | ---: | ---: | --- | ---: |
| MVP-01 | 10,000 | 15m | No fixture quota | 15m | 600,000 |
| MVP-02 | 15,000 | 0m | 4 | Inherited | 750,000 |
| MVP-03 | 20,000 | 0m | 3 | 20m | 900,000 |
| MVP-04 | 15,000 | 0m | 1 | 30m | 750,000 |
| MVP-05 | 25,000 | 0m | 5 | Inherited | 1,000,000 |

Tariffs are all-day in Asia/Ho_Chi_Minh, rounded half up to the thousand VND. The lifecycle generator uses the production calculator to record reviewed admission amounts. Positive cases require settlement. The 15-minute MVP-01 booking fits grace and has a zero receipt. Always read the actual reviewed quote before submitting a fresh reservation.

The seed owns site policies and quotas shown above. Preview assumes inherited values of 15m–24h reservation duration, seven-day advance horizon, 5m payment hold, 4h protection, 60m allocation lead, zero inter-booking buffer and a 4h occupancy forecast validity. Its cancellation settings are two rapid cancellations within 15m, 180m restriction and five cancellations per day. Preview also assumes a 15m Facility-failure refund lead parameter. A policy parameter is separate from a seeded refund or proof of a live transition. Installed history and permitted overrides determine the actual policy snapshot. Active physical occupation persists beyond a forecast horizon or allocation end until departure.

### Monthly passes

Each site has one monthly CAR plan at the price above. Coverage is site- and vehicle-specific, day and night, with no excluded zones in the fixture. Offers are when space is available with no guaranteed bay. Three CASH purchases create entitlements for Driver 01 / vehicle 1 at MVP-01, Driver 03 / vehicle 1 at MVP-03 and Driver 04 / vehicle 1 at MVP-04. Check inside the window with the assigned Operator. Use a different registered plate at that site or the same plate at a different authorized site for a noncoverage control. Six completed historical sessions use coverage, one linked and one walk-in for each covered Driver. No yearly entitlement is present. Driver purchase-to-entitlement remains separate from seeded local coverage and offer reads.

### Reservations and allocations

| State | Count | How to find the records |
| --- | ---: | --- |
| COMPLETED | 45 | Nine per Driver 01–05. Includes one historical replacement and one historical overstay. |
| CANCELLED | 10 | Two per Driver 01–05. Voluntary, with cancellation evidence. |
| EXPIRED | 10 | Two per Driver 01–05. Unpaid holds with elapsed deadlines. |
| NO_SHOW | 10 | Two per Driver 01–05. Positive reviewed collection and terminal no-show state. |
| CONFIRMED | 50 | Ten per Driver 01–05. Includes 48 ordinary future bookings, one protection booking and one zero-deposit booking. |
| PARKING | 5 | One open linked session per Driver 01–05 at the matching site number. |
| PENDING_PAYMENT | 1 | Driver 04 vehicle 3, MVP-01, T+3h to T+4h. |
| **Total** | **131** | Driver 06 has none. |

Use the following complete grouping to navigate the repeated rows. Preview prints each request/reservation ID, quote, order, normalized plate, requested slot, effective slot when applicable, start, deadline and label. Pair it with request 40 for the installed detail. This keeps the guide usable across reference times and compatible installed policy windows.

| Ledger group | Driver / vehicle | Site and timing | Requested and effective bay / payment |
| --- | --- | --- | --- |
| History rounds 0–14 | Drivers 01–05, vehicle 1 | With driver number d, round i rotates through site `1 + ((d−1+i) mod 5)`. No-shows rotate across 01, 03 and 04. Covered completed round 8 for Drivers 01, 03, 04 stays at the matching site at T−7h. Each stay lasts one hour. | Requested bay is zero-based index d+4 in the site's sorted eligible ledger stock. Historical replacement for Driver 02 round 0 retains both allocation rows. Completed and no-show orders have positive reviewed collection. Cancelled and expired orders are unpaid. |
| Future rounds 0–9 | Drivers 01–05, vehicle `1 + ((r+d) mod 3)` | Site `1 + ((d+r) mod 5)`. Start T+5h+2r hours except protection. One hour except the zero case. | Requested bay index 4. No physical scan or allocation seeded for these future rows. Positive reviewed orders are paid except the explicitly zero case, which has a settled zero receipt. |
| Active linked | Drivers 01–05, vehicle 1 | Matching site number, T−35m to T+25m except MVP-04 ends T−5m. | Requested and allocated bay index 0, paid reservation orders. MVP-05 scanned into bay index 3 while its expected allocation remains reserved. |
| Pending hold | Driver 04, vehicle 3 | MVP-01, T+3h to T+4h | Requested bay index 3, unpaid. The seed schedules no expiry job. |

Ledger stock is the per-site list of standard, non-backup bays sorted by code, excluding the dedicated MVP-01 handoff bay. The historical replacement targets index 11. To locate a historical round by time, let H be the printed history start plus 20 minutes and S the floor of the minutes between H and T−9h divided by 14. The round starts at H+i×S minutes. No-shows use `[01,03,04][(d+i) mod 3]`, with an extra 80 minutes for Drivers 04 and 05. The covered round 8 uses T−7h as listed above. Use the printed UUIDs to compare individual rows.

There are **51 allocations**, comprising 46 released historical rows and five current-status rows (four OCCUPIED and one RESERVED). Current-status includes the overstay's elapsed allocation interval. The ledger records a historical replacement. Live recovery and reallocation remain outside the demonstrated scope. Use Driver 06 and `CarParkingSpace_013` at MVP-01 (UUID `1e3b8e2e-a9ac-527f-b58b-bf6fcf26d498`) for a fresh quote after verifying actual eligibility.

### Parking sessions

The **113 sessions** comprise 100 completed and 13 open. There are 45 completed linked visits, 55 completed walk-ins, five open linked visits and eight open walk-ins. Twelve open sessions have a scanned bay. Six completed visits use monthly coverage, 52 completed walk-ins have CASH checkout orders, and 42 uncovered completed linked visits retain observed departure and Reviewed reservation prepayment evidence without a separate fixture checkout order.

| Open session | Site | Plate | Starting evidence |
| --- | --- | --- | --- |
| Early arrival | MVP-01 | 51M-910.11 | Linked, scanned, entered four minutes early |
| Linked visit | MVP-02 | 51M-910.21 | Linked, scanned |
| Linked visit | MVP-03 | 51M-910.31 | Linked, scanned |
| Active overstay | MVP-04 | 51M-910.41 | Linked, occupied after booking/allocation end |
| Incorrect slot | MVP-05 | 51M-910.51 | Linked, actual bay differs from allocation |
| Walk-ins | MVP-01 | 51M-910.32, 51M-910.33 | Scanned |
| Walk-ins | MVP-02 | 51M-910.12, 51M-910.13 | Scanned |
| Walk-ins | MVP-03 | 51M-910.22, 51M-910.23 | Scanned |
| Walk-in | MVP-04 | 51M-910.42 | Scanned |
| Unlocated walk-in | MVP-04 | 51M-910.52 | Session `c02cdb33-d6a9-5b61-8e40-42b3f58f9a1f`, null slot, scan and exit |

Account-attributed Driver history differs from plate-only walk-ins. The existing Scan button targets the oldest eligible unlocated CAR at the assigned site. Operations selects its physical bay from proven eligible, empty ordinary stock, including empty protected or allocated bays. A repeat for the same located session returns its committed result. The current Operator layout uses Operations occupation facts. Legacy Facility markers are part of the seed's historical contract and can still matter to seed replay checks after live actions.

### Financial records

| Ledger | Records and fixed-preview amounts |
| --- | --- |
| Reservation | 131 reviewed quotes and orders. 109 positive synthetic reviewed collections totaling **1,833,000 VND** at the fixed preview, one settled zero receipt and 21 unpaid orders including the current pending one. The pending one has a single attempt with no provider link. |
| Parking checkout | 52 CASH fees and invoices totaling **869,000 VND** at the fixed preview. |
| Monthly passes | Three additional CASH orders, successful transactions and invoices totaling **2,250,000 VND**. |
| Combined | **186 orders, 165 transactions** (164 successful and one pending), **56 invoices**. Checkpoint C alone has 183 orders, 162 transactions and 53 invoices. |

Read synthetic provider-shaped records locally. They have no corresponding payOS transaction. Preserve their evidence and use a fresh authorized test checkout if showing PayOS. No fixture refund, penalty collection or provider cleanup is established. The known covered and observed departure cases also leave gaps in full financial reconciliation, including the departure path's omitted prepayment input documented in the seed evidence.

### Discovery, history and reporting

Operations forwards a bounded batch of site/tenant pairs to Payment with its signed `discovery:prices:read` permission. CAR search uses fresh Facility candidate evidence. For other sites Operations reads active local structure state. A site with no usable attribution causes a dependency error. A scoped site without a tariff returns `not_configured`.

| Site | Site ID | Tenant ID |
| --- | --- | --- |
| MVP-01 | `382476ad-8670-5fd0-9f8a-0c56327886a3` | `382476ad-8670-5fd0-9f8a-0c56327886a3` |
| MVP-02 | `fa46a0d8-acdf-51ae-a828-912566f02ca6` | `382476ad-8670-5fd0-9f8a-0c56327886a3` |
| MVP-03 | `946dac07-2749-5149-a24a-36cb71ce8f38` | `382476ad-8670-5fd0-9f8a-0c56327886a3` |
| MVP-04 | `0d8ba3b2-b297-5ee8-b26e-ea4f31636aa8` | `0d8ba3b2-b297-5ee8-b26e-ea4f31636aa8` |
| MVP-05 | `8ed1e2ae-92c9-5efa-8232-c00a3389176c` | `0d8ba3b2-b297-5ee8-b26e-ea4f31636aa8` |

At 10.775, 106.700 with keyword `MVPSEED`, the five distances round to 1,239 / 3,195 / 7,194 / 13,905 / 30,061 m. Radii 5/10/20/50 km include 2/3/4/5 sites. Under the corrected offline evidence at T, MVP-02 headroom is 56 and MVP-04 has 43 generally available bays and signed headroom 42 after the unlocated admission. MVP-05 can show unknown because of contradictory evidence. At T+5h for a one-hour stay the recorded interval results across sites are 45 / 4 / 2 / 0 / 4. Compare only with matching policy, clock, contract and fixture state. Public search is advisory. Actual named-bay eligibility is checked at admission.

Driver 01 and Driver 02 have latest confirmed locations at MVP-01 and MVP-02. Driver 06 starts empty. The existing Owner monthly revenue read is supported by the three purchase chains. The expected amounts by site are 600,000 / 0 / 900,000 / 750,000 / 0 VND. Driver invoice history is Account-scoped. The records support specific reads and do not establish that every dashboard aggregate is ready. [Search and reporting checks](postman/SPARK-272-manual-test-guide.md)

## 6. Demonstration scenarios

The account shorthand below maps to the exact email in the account table. **Seeded** means the starting rows are generated. **Controlled** means the noted behavior has earlier offline or controlled evidence. **Pending** means the installed MVP environment still needs rehearsal. Inspect timestamps and scope before using a case.

| ID and objective | Actor, site and starting state | Actions and evidence | Dependency and verification |
| --- | --- | --- | --- |
| DEMO-01 · Sign in and verify scope | Owner 01, Operator 03, Driver 06. Active Accounts and MVP-02 assignment. | Sign in normally (request 34). Check Owner 01 sees sites 01–03, Operator 03 can list sessions at 02, and Operator 03 is rejected at 04 (42). Driver 06 lists one CAR (35). | User auth configuration and assigned roles. Seeded, installed login/scope pending. |
| DEMO-02 · Compare distance and current headroom | Guest or Driver 06, all five sites, 51M-910.61 when selecting a vehicle. | Search the comparison origin with 5/10/20/50 km (36). Compare distance, freshness and current counts. | Published sites and compatible release contract. Offline geography and controlled availability evidence, installed search pending. |
| DEMO-03 · Compare future availability | Driver 06, MVP-01–05, before installed T+5h. | Set the T+5h to T+6h interval (37). Compare the known MVP-04 zero under quota with unknown current MVP-05. Record timestamps and interval. | Unchanged fixture, correct clock and buyer-facing discovery contract. Controlled baseline, installed pending. |
| DEMO-04 · Create and confirm a positive reservation | Driver 06, 51M-910.61, MVP-01 handoff bay. Fresh eligible one-hour interval. | Select the real bay, review the positive quote, accept, and use the authorized SPARK-273 test settlement. Inspect hold, order and separate confirmed reservation. | Admission, broker/outbox, Facility and Payment trust, approved test settlement. Separate controlled reservation integration exists. This installed fixture journey is pending and consumes the clean Driver 06 baseline. |
| DEMO-05 · Show zero deposit and receipt | Driver 01, MVP-01, 51M-910.12, seeded zero case `c8d237c8-171f-5cfb-9648-5bee151bbe8d`. | Read booking, order and invoice (40, 46, 47). Compare confirmed state, no payment deadline, zero amount and no provider collection. | Seeded and offline verified, installed reads pending. For fresh zero admission use a different eligible 15-minute interval whose quote confirms zero. |
| DEMO-06 · Distinguish protection from occupation | Driver 01 vehicle 2 and Operator 03, MVP-02. Existing protection booking, unallocated and physically empty. | Read the named booking and assigned layout, then compare headroom inside the window with the controlled 56/55 observations. For a live occupied-protected case, inspect actual and entitled bays separately only if a normal Scan happens to place an unrelated CAR on the exact protected bay in a disposable copy. | Correct fixture T and current analyzer. Empty starting state is seeded. Unrelated occupation on this bay is controlled evidence, not a deterministic live step. |
| DEMO-07 · Inspect mismatched actual location and allocation | Driver 05 and Operator 09, MVP-05, 51M-910.51. Deliberate mismatch. | Compare reservation `e2591a65-2448-5d15-9942-158e77bf7cfc` (40) with the session and layout (41–43). Expected allocation ends in `3721eb`, actual bay ends in `3a3c5`. Preserve the original rows. | Seeded mismatch and offline unknown result. Installed location and visualization pending. No live reallocation demonstrated. |
| DEMO-08 · Inspect early arrival and existing arrivals | Driver 01 and Operator 01, MVP-01, 51M-910.11 already parked. | Compare entry to expected start in 40/42. For a fresh linked arrival, use DEMO-04, wait for the approved arrival window, then find the reservation in Operator Check-In by plate and confirm arrival. Expect an open linked session with no new location until Scan. | Existing early-arrival row is seeded. Fresh arrival depends on live rules and timing. Installed gate flow pending. |
| DEMO-09 · Locate an unlocated CAR and refresh 3D | Operator 07, MVP-04, 51M-910.52 open and unlocated. | List sessions, open Lot Status, select **Scan now** and inspect the committed slot and session. Verify via request 42 and same-reference bodyless `POST /api/parking-sessions/{referenceId}/scan?siteId={siteId}` as needed. Check the occupied bay in 3D and watch an already open assigned view update via SignalR. | Ensure this is the oldest eligible target. Signed Facility discovery, structural freshness, Operations snapshot, compatible FE and refresh relay. Handler/UI controlled; live concurrency, broker and browser refresh pending. |
| DEMO-10 · Walk-in and cash departure | Operator 07, MVP-04, 51M-910.53 if free and its seeded unpaid booking has no active claim involving this visit, or another approved locally unused plate. | Check the current plate state, use Operator Check-In as CAR walk-in, confirm it is unlocated, Scan, then use normal Check-Out and CASH. Inspect the committed session, Payment invoice, exit timestamp and cleared occupied bay. | Complete DEMO-09 first at MVP-04 so the earlier unlocated session does not take the Scan. Cash checkout controlled, integrated run pending. Changes the fixture. |
| DEMO-11 · PayOS departure | Operator 05, MVP-03, existing unpaid-at-departure walk-in 51M-910.22. | Open checkout for that plate/session, prepare a fresh PayOS test order and complete only the approved test settlement path. Compare order/session correlation, exit and layout refresh. | Provider test channel, configured settlement and callback or documented development status verification. Installed pending. Never send seeded synthetic references to payOS. |
| DEMO-12 · Verify monthly-covered checkout | Operator 05 and Driver 03, MVP-03, 51M-910.31 and active entitlement. | Inspect the offer and coverage (44/45). Compare with 51M-910.32 if using an authorized plate control. Use existing Check-Out for the linked covered visit and verify disposition and zero departure amount while retaining reservation prepayment evidence. | Stay inside the entitlement window. Six completed historical cases are available as read-only evidence. Installed covered departure pending. Changes the open session. |
| DEMO-13 · Show physical overstay | Operator 08 and Driver 04, MVP-04, 51M-910.41. | Compare elapsed booking/allocation at T−5m with the still-open session and occupied bay in 40/42/43. Preserve it when presenting baseline headroom. | Seeded facts and controlled availability. No additional fine, live overstay transition or automatic clearance qualified. |
| DEMO-14 · Show history and Owner reporting | Driver 01 and Owner 01, MVP-01. Completed history and monthly purchase present. | Read Driver reservation and invoice history (39/48), Owner structure and operator roster, tariff and policy screens, and monthly revenue (49). Expect 600,000 VND monthly collected at MVP-01. Use Operator session history for plate-only walk-ins. | Scoped authorizations and supporting dashboards/reads. Seeded with offline read evidence. Full dashboards and financial reconciliation remain pending. |
| DEMO-15 · Show hold expiry safely | Driver 04, MVP-01, 51M-910.43. | Read the seeded deadline and local order (40/46). Compare before and after if the clock permits. Use a fresh unpaid booking to demonstrate automatic expiry, then check release and status through SPARK-273. | Seed has no expiry work. Seeded pending row and controlled availability cutoff are separate from installed durable transition. |

For the mismatch, the full expected bay is `fe32a437-aaa2-5496-a4ea-8617923721eb`, the actual bay is `5c9de5c3-a8a0-5afd-ac95-7a677e3ba3c5`, and the session is `c18186bd-5c54-554f-8133-c30618daa88c`. For overstay, use reservation `05970774-83e5-5f87-9199-2b2b32f8eeb9` and session `3b997793-3418-59ca-8cc7-d9c3bce5a3c8`. Capture IDs, actual observation time, role, site and trace ID where available. Keep credential and provider details private.

## 7. Recommended walkthroughs

| Walkthrough | Sequence and visible result | Fixture impact |
| --- | --- | --- |
| Driver journey | Start Driver 06 with empty history. Run DEMO-02/03, then DEMO-04 to review and settle a positive reservation at MVP-01. At the accepted arrival window use Operator 01 for linked Check-In (DEMO-08), then Scan the new visit and inspect its actual bay. Use normal checkout and return to Driver history. Check the reservation order and the departure order as separate records. | Consumes the empty history and handoff assumptions. Run the empty-history read first. Current checkout's prepayment handling limits claims about final net settlement. |
| Operator journey | Start Operator 07 with the unlocated MVP-04 seed. Run DEMO-09 and show one committed occupied bay. Then demonstrate CAR identification, walk-in check-in, Scan and cash departure using a distinct vehicle in DEMO-10. Observe the slot clear on the already open assigned view. | Run baseline availability and DEMO-13 first. Scanning 51M-910.52 changes headroom evidence from the unlocated baseline. Leave the overstay open. |
| Protection and incorrect parking | Start Driver 01 and Operator 03 with the empty protected bay at MVP-02. Show entitlement and current availability in DEMO-06. Then switch to Driver 05 and Operator 09 for the reproducible actual-versus-allocated mismatch at MVP-05 in DEMO-07. Present the occupied-protected result from controlled evidence unless independently observed in the disposable rehearsal. | Read-only baseline. Leave the intentional mismatch in place. The two sites illustrate separate cases. |
| Monthly pass | Start Driver 03 and Operator 05 at MVP-03. Show the existing entitlement, wrong-plate coverage control and a historical covered visit, then verify coverage and perform the covered checkout in DEMO-12. | Closes only 51M-910.31. DEMO-11 uses a different plate. Take search and layout baselines before either checkout. |
| Owner journey | Start Owner 01. Review assigned sites, the matching GLBs, roster, tariffs and policy differences. Show historical booking or parking records using the applicable role, then verify the existing Owner monthly revenue read. | Read-only with the published models selected. Avoid saving structure edits during baseline rehearsal. |

## 8. Troubleshooting

| Symptom | Likely cause | Safe correction |
| --- | --- | --- |
| Version or edition requirement error | Windows PowerShell 5.1 launched the script, or an older `pwsh` is first on PATH. | Open the PowerShell 7 terminal or use `pwsh -NoProfile -File`. Run the runtime probe in section 2. |
| .NET requirement error | The selected PowerShell host runs on a runtime older than .NET 10. | Use the approved PowerShell 7.6 Core or newer installation and check the runtime inside that process. |
| Build prerequisite message | A Payment or Operations `net10.0` DLL is missing. | Build the named project and check its Debug/Release output. Use matching local assemblies. |
| BCrypt restore/assembly error | UserService restored assets are missing, stale or the package directory is unavailable. | Run the approved solution restore and compare the User project package version with its assets. |
| Missing container, wrong image, port or volume | Wrong Docker context, project or Compose topology. | Run `docker context show` and `docker compose --project-name $project -f compose.schema-integration.yml ps --all user-db`. Substitute the reported service to check the exact target. |
| Schema or role mismatch | Wrong DB target, PostgreSQL version or incomplete schema. | Review the named service and marker, then use the workflow migration procedure with the environment owner. Preserve existing volumes. |
| User schema verifier fails | Missing SPARK-237 structures, obsolete permission columns, or incompatible canonical User schema. | Review the verifier details and follow the manual SPARK-237 procedure above when applicable. The seed stops before prerequisite writes. |
| Active client detected | An API, worker, GUI or another operator still connects. | Disconnect the writer or client and recheck before retrying. |
| Initial platform policy blocked | An intersecting site revision conflicts, or dependent business evidence already exists. | Record the site/revision and field. Preserve existing policies and use a separately reviewed recovery or an eligible disposable target. |
| History, revision boundary or scenario rejected | A gap, invalid revision or valid effective value prevents the represented workflow. | Record the reported earliest start, available/required coverage and scenario. Choose a covered reference or use an eligible disposable target. |
| Prerequisite failure | A supported schema step or initial policy attempt stopped. | Record the acknowledged prerequisite commits and inspect the resulting schema or platform row before retrying. |
| Mixed timeline, immutable row or occupancy conflict | Interrupted commit prefix or fixture changed by live activity. | Preserve the reported T, phase, IDs and commit prefix. Reconcile anchors and Operations scan versus Facility markers before an authorized recovery. |
| Fixture password mismatch | The original fixture credential differs from the supplied value. | Retrieve the original through the team's secure channel. The script preserves established credentials. |
| Missing price or upstream error | Inspect scope, service authentication and effective revision. | Verify the publication, Operations structure state, signed permission and effective Payment tariff. |
| Login challenge, 401, 403 or scoped 404 | Missing session, required MFA/bot challenge, wrong role or site, or another Driver's record. | Complete normal login with the correct seeded identity. Verify assignment, role and resource ownership before retrying. |
| Scan 504 or dependency error | Facility structural read timed out, origin/trust is wrong, publication evidence is missing or expired. | Check compatible Facility and Operations deployments, publication and discovery scope, HTTPS trust and clock/freshness settings. Verify the session remains unlocated before retrying. The reviewed Scan budget is five seconds. |
| Stale frontend, wrong bay or missing 3D overlay | Wrong API origin, old frontend, lost SignalR connection, stale structure snapshot or wrong GLB. | Compare API session and layout reads first. Verify the frontend build/configuration, reconnect the assigned view and check the built-in model and exact registered bay code. |

## 9. Quick reference

- **Run:** use the runtime probe and build commands in section 2, then `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview`. Normal execution is `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1` after isolated-target authorization.
- **People and sites:** section 5 lists all logins, plates and assignments. For a clean booking start with Driver 06 at MVP-01. For immediate Scan use Operator 07 at MVP-04. For mismatch use Driver 05 and Operator 09 at MVP-05. For covered checkout use Driver 03 and Operator 05 at MVP-03.
- **Presentation order:** read-only sign-in/scope, discovery, history, Owner and protection first. Run the mutating driver and operator journeys after capturing those baselines.
- **Configuration:** use the same isolated DBs for all service reads, trusted service origins and Operations signing keys, matching User JWT settings and approved reservation broker configuration. Use provider test settlement only where authorized.
- **Acceptance still open:** first persistence and installed schema checks, progressed replay/reset recovery, provider checkout, background expiry, live SignalR and browser/3D rehearsal. Keep seeded, controlled and installed evidence separate.

[Local setup](../../LOCAL-SETUP.md) · [Search collection](postman/SPARK-272-Parking-Search.postman_collection.json) · [Search environment](postman/SPARK-272-Local.postman_environment.example.json) · [Reservation manual checks](postman/SPARK-273-manual-test-guide.md) · [Reservation collection](postman/SPARK-273-Reservation-Flow.postman_collection.json) · [Reservation environment](postman/SPARK-273-Local.postman_environment.example.json) · [Public search API](../03-design/api/SPARK-272-parking-search.md)
