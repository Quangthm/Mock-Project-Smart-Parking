# Session review — independent MVP seed, Checkpoint A

**3 December 2026 · SPARK-272 configuration cutover.** The normal application runner consumes the existing seed. The pricing-binding export procedure below is historical.

## 3 December 2026 · SEED-A08 execution readiness

Local HEAD, upstream and the published branch matched `fb322e82d0ebcbc84c9cb6276d255d682a3bab4e` on `feature/SPARK-272-operations-local-parking-simulation`. The develop parent was `47f32f381a2f7fa8616e5715695b412b52e802d7`. The index and worktree started clean.

- SEED-F14 removes granular values from the User account and Operator grant fixture payloads. New Owner reviews use an active User with an active `ADMIN` or `PLATFORM_ADMIN` Account and no applicable lock, administrative disablement or deletion. Replay preserves the reviewer and approval requester independently. Operator ownership, assignment and creator evidence and Driver admission rows keep their existing representations.
- SEED-F15 runs the existing read-only User Access schema verifier on the pinned User container before accepting a populated schema or starting prerequisites. The migration remains a separate, manually reviewed operator step. Aligned pre-media and empty canonical paths retain their existing behavior.
- PowerShell syntax, diff whitespace, the simulated pinned preflight branches and fixed-time offline Preview passed. A same-process comparison with HEAD at `T=2026-12-03T02:00:00Z` matched identities, reservation and admission fingerprints, quotes, accepted snapshots, orders, transactions and invoices. A temporary in-memory PostgreSQL harness ran the canonical User schema/verifier and generated User SQL, adapting the database/role names to the harness. It rejected obsolete permission columns, a missing SPARK-237 column and all tested reviewer restrictions. Check, apply, verify and replay preserved 18 fixture accounts, 16 vehicles, 10 grants, 131 access decisions and both Owner reviews, including distinct stored requester and reviewer IDs.
- Previous evidence remains at its recorded scope: 28 Platform Policy tests, one Payment tariff test, policy resolution and pinned routing, 80 AV-24 cases plus two timeout/cancellation cases, and 108 controlled discovery retirement cases. These cases were not rerun for SEED-A08.
- `desktop-linux` reported all eight `smartpark-schema` containers stopped. Current database schema, reviewer, anchors and policy state could not be reread. The prior observation was a pre-SPARK-237 User schema, no MVP anchors or platform revisions, and the DEMO-HQ 15-minute hold conflict. The local PowerShell, .NET, four ledger assemblies and restored BCrypt dependency were available. No installed data, infrastructure or credentials changed. The Lead must verify the resumed target, perform any required backed-up manual migration and policy recovery, then run and verify the seed before manual publication.

## 3 December 2026 · Platform Policy reconciliation

The Technical Lead approved SEED-A01–A06 and F06–F09 for the six-file package. Implementation baseline is `c1f141404a0791963f33ffb6814104c0c5e6c96a`, first parent `54cb4c3e89112d3f4ade3d36d35c28bc4fb461b9`, develop parent `a260544ba1e4e5a8dc977106912cde3984fd0326`. The worktree already contained independent configuration cutover changes, including the guide, session and seed output. Those edits remain.

- SEED-A02/F09 replaces exact-default selection in PowerShell and Operations SQL. Ledger generation uses the current resolver, effective times and bounds, and validates the existing scenario catalogue. The Operations phase checks the observed revision evidence under lock. Preview uses catalogue values without Docker.
- SEED-A03/04 and F07 add pinned prerequisite calls for supported schema gaps, plus the official initial policy proposal and commit. The seed validates the ledger and checks fixture phases before committing synthetic policy validity. The initial effective start covers the default 51h20m schedule. The official row uses actual creation/update timestamps and a fixture note. Prerequisite commits are reported separately.
- SEED-A05/F06 permits existing demo structure when policy and workflow evidence is compatible. The inspected DEMO-HQ site policy has a 15-minute payment hold and conflicts with the official five-minute initial platform policy because no hold override bound applies. The null site late-enable choice is a second issue for DEMO-HQ booking. Preserve that site revision and seek separate policy-owner approval of a compatible platform publication or use an eligible Admin-ready disposable target.
- F08 preserves installed Platform and Site revision dates on replay and Reset. An uncovered reset reference stops during preflight. Existing fixture IDs, service transaction order, credentials, quote/snapshot shapes and fingerprint algorithms remain in use.

Verification used fixed `T=2026-12-03T02:00:00Z`. PowerShell syntax and offline Preview passed, including a Docker stub that rejects all invocations. Controlled ledger cases covered the official defaults, 51h20m exact floor, a six-minute hold and two-minute buffer, invalid/missing fields, equal and bounded overrides, narrow fixture horizon, short history, contiguous finite revisions, a scheduled successor and immutable site start. Controlled target and initialization tests covered pinned routing, wrong-project rejection, existing history reuse, and rejection with anchors, inactive platform history or dependent Payment evidence. Existing Platform Policy tests passed 28 cases using built assemblies. The rebuilt Payment compatibility test passed one case. Earlier AV-24 and timeout/cancellation evidence was retained.

No database or application execution was authorized for this package. `smartpark-schema` was unchanged. First apply, migration and initial-policy transaction behavior, persisted replay and Reset remain live verification gates. Use `pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -IsolatedProject smartpark-schema` only after the Lead resolves or revalidates the target-specific policy blocker. Independent architecture review and manual publication are pending.

## Session information and objective

2026-11-28, SPARK-272 feature checkout, HEAD `59742a8714f1aa3cd6b4aacc592e4f151c1b5159`. Initially clean. The user approved implementing A and offline verification. Database writes require a separately identified and authorized isolated target.

## Work completed and files

`scripts/seed-mvp-data.ps1` generates UUIDv5 identities, reads the three built-in GLB inventories, checks the local Compose context, labels, volumes, port exposure, database identity and service schemas, and orchestrates local transactions. The three service files in `scripts/database/seeds/mvp/` are `01-user.sql`, `02-facility.sql` and `03-operations.sql`. The last initializes only the site activity projection. The existing synchronization handler adjusts capacity pools already present. The fixture needs no initial pool or synchronization receipts.

## Decisions and evidence

- Two tenant Owners, ten site-scoped Operators, six Drivers, sixteen registered CARs, five sites, nine floors and child zones, 256 registered bays, and twenty marked backups. Initial ownership applications are limited to 01 and 04. **Explicit isolated development exception** permits publication rows for 02, 03 and 05 without additional applications or provision receipts. Additional-lot publication remains unsupported through normal onboarding.
- Owner setup stores the application's Pascal-case DTO. The Facility onboarding receipt holds the serialized service body with its camel-case nested lot. Review requires an existing active development Admin. The application records policy acceptance in the setup. A pre-existing applicable Owner onboarding terms revision can be linked. The seed does not bootstrap privileged users, terms, media, authentication sessions or external payments.
- The existing-vehicle list, binding resolver and SPARK-273 canonical plate check read Account, plate, vehicle type, deletion and binding state. They accept nullable media. New vehicle registration has separate upload requirements. Login honors deployed bot/MFA settings.
- Normal execution recovers UTC T from the validated first tenant and checks both service anchors. An explicit isolated reset can rebaseline timestamps in place. Complete service phases commit atomically. Missing rows inside a committed phase are ambiguous. A missing publication stops replay; a scoped reset can restore it. A time-changing reset interrupted between anchors requires the explicit target time on retry. No fixture parent deletion, truncation, auth-session invalidation or provider cleanup is implemented.
- Reset is conservative. It checks attached services, active database clients and dependent references in the local service databases. Keep host clients, workers and other writers quiescent throughout. Auth sessions, audit records or later business references can block reset. Human review is required for ambiguous dependencies. Credential mismatches and progressed operational state are preserved and reported.

## Verification and limitations

- PowerShell AST parse and offline preview passed. Independent Python GLB decoding and UUIDv5 comparison matched raw bay codes, per-floor groupings, classifications, all 256 slot IDs, the handoff bay and backup counts. Account, Operator assignment and plate uniqueness checks passed. Rounded distances from 10.775, 106.700 are 1239, 3195, 7194, 13905 and 30061 metres. Geographic membership at 5/10/20/50 km is 2/3/4/5.
- Exercised the restored BCrypt.Net-Next 4.2.0 implementation using an ephemeral password, fresh salts and cost 12. All 18 generated hashes verified. SQL and PL/pgSQL parser checks passed for the assembled service transactions. This does not execute generated dynamic SQL or establish installed-schema compatibility.
- Docker returned no running containers. Database insertion, repeat/reset, negative dependency tests, login, service reads and visual acceptance remain unexecuted. Earlier 121 tests and 32 Postman requests were not rerun. No staging or Git history changes.

## Handoff

Use PowerShell 7.6 or newer (Core) running on .NET 10 or newer. Both modes require the local `net10.0` builds of the Payment and Operations Domain and Application projects. The script checks the runtime and loads these assemblies before prompting or inspecting the target.

Verify the runtime from the repository root.

```powershell
pwsh -NoProfile -Command '$PSVersionTable.PSVersion; [Environment]::Version'
```

Run an offline preview for identifiers and backup selections.

```powershell
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview
```

For authorized execution, use Docker Compose, the restored UserService BCrypt dependency and an active authorized development Admin. Set up the existing service schemas through the normal project workflow. Supply the isolated Compose project name and a fixture password at the prompts. Reset additionally checks Payment, Notification and IoT databases for dependencies.

```powershell
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1
```

In the Owner's rehearsal browser, edit the existing lot setup, choose the matching built-in type/model and retain the public profile fields. Reopen Structure and verify the model and overlays. The form can issue a profile edit; changes to publication-sensitive fields invalidate the grant. Confirm catalogue membership afterward. Recover initial sites through normal publication or use an authorized fixture reset. Additional sites need the approved fixture reset. For Operator verification, sign in as a dedicated Operator, open the assigned site's operational layout and inspect floor and slot bindings. Custom browser model state can override the built-in choice.

## Checkpoint B — approved implementation and offline verification

Baseline HEAD `ac28af9e20a73fd545720e9c9db97231bfb671da`. The approved four files extend the same seed entry point. The generated manifest has five CAR tariffs and TARIFF revisions, five site policies, four active CAR quotas, five monthly plans and plan revisions, five financial terms and financial revisions, and five SUBSCRIPTION audit revisions. The three synthetic CASH chains each have an order, transaction, invoice and checkout coverage row. Revenue is 600,000 VND at 01, 900,000 at 03 and 750,000 at 04, for 2,250,000 VND total. The other two sites have zero fixture purchase revenue. CASH uses local settlement fields and internal transaction references. These rows support the existing coverage, revenue and invoice reads. The Driver purchase-to-entitlement workflow remains a separate dependency.

Payment and Operations each use their first deterministic revision as a commercial phase anchor. Preflight checks every required database before the first apply. The runner applies User, Facility, Payment and Operations in that order. It verifies the committed Payment chains before enabling Operations coverage and verifies all four phases at the end. Each database has its own transaction. A partial run reports its confirmed phases. Ordinary replay checks the existing expected rows and stops on missing or progressed established rows. The reset preflight checks the original commercial rows and scans for nonfixture references to the manifest UUIDs and plates before changing User's anchor. Reset changes fixture timestamps in place and preserves revisions with outside dependencies by refusing the reset. A stale commercial anchor requires explicit reset at the committed User T. Keep the isolated target quiescent through verification. The scan covers persisted UUID and plate references. References held only outside the checked databases require separate operational review.

The tariff, pass and financial revisions begin at T minus 90 days. The site policy start is limited to the contiguous compatible installed platform window. The script reports the supported window through T and leaves the platform history in place. The actual window is runtime-unverified. T is a dataset reference. Applications use their own clock for current coverage. Coverage starts at T minus one day and expires one calendar month later in Asia/Ho_Chi_Minh. The synthetic payment settles one minute before coverage starts, within the configured development default of a 15-minute monthly hold. The fixture does not supply an alternate production rule for that hold.

### Payment discovery setup

Run `pwsh -NoProfile -File scripts/seed-mvp-data.ps1 -Preview` to obtain all five bindings directly from the manifest. Supply `DiscoveryPricing:SiteTenants:<site-id>` through the local Payment API's development configuration provider or `DiscoveryPricing__SiteTenants__<site-id>` in the Payment API process environment. For a host launch, set the values before restarting the Payment API. For a container launch, supply them in the local service environment and recreate the Payment API container under that configuration. `payment-db` in the schema integration Compose file is PostgreSQL and does not consume these settings.

The Operations discovery client uses its existing HTTPS Payment origin and `Discovery:PaymentServiceKey`. Payment must accept that key in its current or previous `DiscoveryPricing:Operations` credential slot with a valid expiry. Preserve the existing Facility authorization configuration. At Payment's internal discovery endpoint, a valid caller with a missing site binding gets HTTP 403 `SERVICE_SCOPE_DENIED`. A bound site without applicable tariff data returns an item with `not_configured`. The public Operations endpoint can present upstream authorization failures as dependency errors. Each new site requires an explicit Payment mapping under this contract, which limits production scalability.

### Verification and handoff

PowerShell preview and AST checks passed. Offline PostgreSQL SQL and PL/pgSQL parsing covered 24 assembled User, Facility, Payment and Operations scripts across check, apply and verify modes with and without reset. All 173 expected Operations and Payment table columns matched the source DDL. Independent UUIDv5 checks matched all 56 B record IDs. The existing production readers with EF InMemory returned five hourly tariffs, seven interval prices with matching reviewed and checkout calculations, five monthly offers and correct coverage at S, T and E, including wrong-plate and wrong-site controls. Site existence, Payment offer transport and discovery authentication were supplied or bypassed as harness seams. SQL constraint enforcement and database state transitions remain unverified.

Docker reported zero running containers. All A and B database acceptance, live login and read checks, and persisted replay and reset tests require a separately authorized isolated target. A's accepted GLB, credential and earlier regression evidence was reused. The seed creates no capacity pools, reservation quotes, bookings, sessions, allocations or yearly entitlements.

Checkpoint C remains pending review. It owns 50 future bookings, 75 historical reservations and 100 historical sessions and their approved financial and operational history. Ten sequential rounds with one booking per site per round can fit within the default seven-day window and the four commercial quotas. Actual scheduling also needs the isolated policy history and existing commitments. A short policy history is a C blocker if it cannot accommodate all required lifecycles. A positive booking buffer requires separately authorized isolated policy configuration. Checkpoint D owns the final Postman guide and runtime acceptance evidence.

## Checkpoint C — approved fixture implementation

Baseline commit `82abf9776569e735766f5f2ed9be005606377031`. The C approval permits Strategy A only, deterministic synthetic reviewed payOS collections, synthetic terminal cancellation and no-show states, and the historical allocation replacement. Preview assumes a compatible 90-day history. Runtime reads the installed compatible platform rows, derives the supported lower bound for the B site policies, resolves the actual revision for each workflow and stops before C writes if the schedule is infeasible. The generated schedule needs about 51 hours and 20 minutes of contiguous history. The fixed schedule can fit that short a window when it does not cross a revision change during an individual workflow. The installed window remains unverified.

The seed uses net10.0 assemblies built from the local Payment and Operations Domain and Application projects. Use the runtime and commands above. Preview takes an optional offset-qualified T and prints the reference, execution time, assumed history, deterministic record identifiers and discovery mappings. The application clock continues to determine what a live read considers current.

### Lifecycle and financial evidence

The approved fixture consists of 131 reservations and creation requests, 131 User decisions, 131 reviewed quotes, 131 reservation orders, and 113 sessions. Fifteen historical bookings and twenty completed visits are assigned to each of Drivers 01–05. Driver 06 remains empty and retains the handoff bay `1e3b8e2e-a9ac-527f-b58b-bf6fcf26d498`. User decisions and request fingerprints use the .NET serializer. Payment evidence and accepted operational policies use the production record types. The Operations request and reservation share an ID. Durable historical state is persisted without saga work, messages, job rows or processed-event evidence.

The 109 positive reviewed collections are synthetic development states. Their reserved numeric order codes and `mvp-c-synthetic-link-` and `mvp-c-synthetic-collection-` references do not correspond to provider records. Their provider-shaped timestamps represent the synthetic transfer and verification sequence. The single pending attempt is stored before a provider link is bound. The 20 historical unpaid orders have elapsed expiries and no checkout transaction. Use local repositories or authorized local invoice and collection reads for C verification. The Payment Development status route can dispatch a provider lookup for a reviewed PENDING or UNKNOWN transaction with a link and QR code. These fixtures supply neither for the pending attempt. Do not use synthetic IDs with real provider status, cancellation, refund or checkout calls.

At the fixed preview reference `2026-11-28T10:00:00Z`, the generated collected reservation amount is 1,833,000 VND. The 52 paid walk-in chains total 869,000 VND. There are 161 successful transactions, one pending attempt and 53 invoices, including one zero-value reservation receipt with no collection. The 42 uncovered linked visits use observed physical departure and retain reviewed prepayment evidence. Six visits use B monthly coverage at checkout without a checkout order. Three of those six retain their existing reservation prepayment. The current Operations checkout client omits the deposit when calling Payment. The fixture therefore makes no claim of final financial reconciliation for the 42 physical departures or the historical overstay.

The pending-payment fixture starts one minute before T and is effective for four more minutes at T. Availability drops the claim at the deadline. The persisted state needs the real expiry transition to become EXPIRED. The seed publishes no expiry work. A normal workflow booking is needed to demonstrate automatic expiry.

### Occupancy, protection and replay

There are 46 released allocations for historical linked visits and five active-status allocation rows for current reservation visits. The historical replacement retains both allocation rows. The MVP-04 overstay uses actual occupancy past booking end without extending its allocation beyond the accepted interval. The MVP-05 mismatch keeps the expected reservation allocation and the conflicting actual scan. Twelve Facility rows record the actual scans and the unlocated visit has no slot. Genuine gate release can see these occupied states without fabricated delivery receipts.

The MVP-02 protection booking starts at T+2h, outside allocation lead time and inside the four-hour protection window. The bay stays AVAILABLE, with no allocation or reservation marker. The current evaluator allows the bay for current use, resulting in 57 versus the policy expectation of 56. A stay crossing into the booking interval fails availability. This is an outstanding SPARK-272 protection-window discrepancy. The branch's Operator layout also derives eligibility from physical state and reservation markers. Exact-boundary behavior remains a manual acceptance item.

Stage order is User and Facility foundation, Payment and Operations commercial state, then User C, Payment C, Operations C and Facility occupancy. The seed checks all phases before apply and verifies each committed C phase before proceeding. Established C rows are compared exactly during normal replay. Reset compares the old timeline and scans the approved database scope for later references before changing anchors. Each phase has a local transaction. Facility occupancy is independently checked against the recorded scans. Ambiguous occupancy following partial initialization or real release causes a stop. Only explicit recovery after reconciling unchanged scans, bay state and dependency evidence may reoccupy those bays.

Docker reported zero running containers. PostgreSQL first apply, A/B upgrade, replay, reset, partial commits, reference protection, and service reads remain unexecuted. Manual acceptance and the final Postman guide remain in D.

### Offline verification

The fixed preview and a 52-hour compressed preview both produced the full ledger with the same deterministic identities. The PowerShell AST check passed. PostgreSQL parsing passed for 48 assembled variants and their SQL and PL/pgSQL function bodies. The expected C records use 165 columns checked against source DDL. Independent checks reproduced all 131 User and reservation intent fingerprints and 109 settlement fingerprints, verified the quote chains and timing, and checked local financial totals. The production calculator, reviewed-proof reader and shared availability evaluator ran against the offline ledger.

For MVP-01 through MVP-05 the offline current results are 43 / 57 / 39 / 43 / unknown. At T+5h for a one-hour stay they are 45 / 4 / 2 / 0 / 4. The moved protection fixture explains the MVP-02 interval value. The pending-payment bay is unavailable immediately before expiry and available at expiry in the offline calculation with the expired hold removed from the repository input. The installed-time PostgreSQL query and durable expiry transition remain separate acceptance checks. Latest confirmed fixture locations are MVP-01 for Driver 01 and MVP-02 for Driver 02. Driver 06 has no qualifying row.

## Checkpoint D — offline Postman and manual rehearsal handoff

Baseline `3c4b728c22d0166d01f7cfc357514703064a6698` on `feature/SPARK-272-driver-view-parking-information-and-availability`. C was already committed. The existing [SPARK-272 manual guide](../../../docs/04-testing/postman/SPARK-272-manual-test-guide.md) now uses the five exact seed coordinates and addresses, derived geographic cases, the C scenario IDs, and the accepted Payment discovery bindings. The [API contract](../../../docs/03-design/api/SPARK-272-parking-search.md) links to the guide.

The existing v2.1 collection retains all 32 request objects and adds 17 named requests in four MVP folders. These cover health, password sign-in, vehicles, geography, interval availability, reservation history and detail, current location, assigned Operator sessions and layout, monthly offers and coverage, and local order, invoice and revenue reads. The example environment keeps passwords, challenge tokens, bearer tokens and cursors blank. The handoff documents fresh booking and real expiry as separately authorized manual steps.

Node JSON, structure, variable, identity and JavaScript syntax checks passed. A separate spherical distance calculation reproduced all 14 geography cases from the seed preview. The Postman CLI migrated a temporary v3 copy and linted 49 requests with zero errors and warnings. Docker reported zero running containers. No live request, database mutation, provider operation or browser rehearsal was executed. PostgreSQL and live acceptance remain pending. The known protection count discrepancy, intentional location mismatch and checkout prepayment omission remain in the tester handoff.

## Production follow-up catalogue — 2026-11-28

The [implementation register](../../../docs/05-project-management/decision-log/deferred-and-implementation-register.md#mvp-seed-production-follow-ups--28-november-2026) records the nine outstanding A–D issues, their evidence, proposed priorities and acceptance criteria. The fixture preconditions and manual acceptance steps remain in the [SPARK-272 rehearsal guide](../../../docs/04-testing/postman/SPARK-272-manual-test-guide.md).
