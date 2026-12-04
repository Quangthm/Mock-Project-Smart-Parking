# SPARK-272 AV-E1a | Walk-in headroom and gate enforcement review

> **Supersession · 2 December 2026.** AV-21 withdrew the mandatory headroom gate proposal below. Signed current W and projected CAR Wp are implemented at their accepted evidence levels. Count one R per affected effective occupied bay, correlate independent unrepresented admissions in U, and preserve physical guards. Approved gate behavior is advisory warning and explicit acknowledgement or authorized override. Actual gate and writer replacement remains separately gated under AV-24. See [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) §§7, 18–19.

**Historical checkpoint.** The following verification and gate proposal record AV-20 at the time of delivery. [AV-21](../decision-log/SPARK-272-Architecture-Decisions-v0.7.md) supersedes the clamp, blanket unlocated uncertainty and mandatory gate proposal. MVP admission is advisory.

**Disposition at AV-E1a.** Current advisory CAR search uses AV-20 for supported named inventory. The gate writer still needs separately reviewed enforcement. The [v0.6 decision record](../decision-log/SPARK-272-Architecture-Decisions-v0.6.md) contains the lead approvals and historical baseline. This handoff records implementation evidence. AV-D1 remains at its Facility dependency, AV-D2 remains deferred and AV-E2 has not started.

**Git baseline.** Branch `feature/SPARK-272-driver-view-parking-information-and-availability`, HEAD `416f243a73a8df9aaba68f17c1348abd0934a6e0`, one ahead of local upstream `origin/feature/SPARK-272-driver-view-parking-information-and-availability` at `11c5882d9485c82e3175875acc643c34126ea140`. The index and tracked worktree were clean. The supplied v0.6 was already untracked. A separate untracked SPARK-244 PR105 Facility/3D handoff appeared during verification. Both belong outside the proposed staging list below.

## Calculation and callers

The domain entry point `ReservationAvailability.Calculate` retains G, the count of generally available eligible resource identities, and `BookableCount`, the quota-limited number compatible across the whole effective stay. The additional nullable `WalkInAdmissibleCount` is evaluated only for a current CAR point. `SlotAvailabilityAtInstant.Project` and `ResourceAvailability` still describe the actual bay. No extra bay gets a protection overlay.

`ReservationAvailabilityFacts.BuildInputs` supplies distinct booking, session, allocation and physical IDs, accepted historical protection durations and active claim identities. `CapacityDemand` resolves lifecycle and protection at the exact boundary. `CapacityVisit` and `CapacityAllocation` carry the link and finite assignment witnesses. `ReservationAvailability.ObserveAt` already indexes visits by owner and actual slot, checks allocation identity, resolves corroborated replacements and identifies inconsistent locations. AV-E1a observes each applicable entitlement **at that resolution point**, before overlay precedence collapses those facts. A qualifying independently occupied ordinary CAR bay establishes one additional unit. A matching linked claimant on a corroborated replacement fulfills its own entitlement. An earlier claimant can occupy the same bay as a different later protected entitlement and trigger the deduction, including under a RESERVED overlay. A paid receipt, matching plate or matching account is unnecessary and insufficient for this correlation. Confirmation, including zero deposit, supplies entitlement status. A quote or ordinary pending hold supplies no confirmed advance protection.

`WalkInProtectionHeadroom` uses request-local sets and the existing current observations. For complete supported evidence W = max(0, G − R). R is the established additional deduction. The internal result carries G and W; computing both together avoids another database or evaluator pass. A fixed backup is excluded from G and supplies no offset. A known zero upper bound survives uncertainty that cannot change it. Otherwise material missing location, policy, eligibility or identity yields null. Scope mismatch, stale evidence and overflow retain the pre-existing handling.

`DiscoveryFactBatchQuery` already returns open sessions of all categories, live allocations and relevant reservation owners, and the accepted policy evidence. `DiscoveryCapacityBatchReader` uses the existing paired-scope read-only repeatable-read transaction. `DiscoveryCapacitySnapshot` reconciles Facility occupied IDs with actual located sessions for the supplied eligible set. `DiscoveryCapacityResult` carries the shared calculation and both source times. These readers required no changes. Only `ParkingSearchHandler` and `Get-LedgerAvailability` in the seed preview consumed G as the current public value. Both now select W. The public handler feeds the same field into display, freshness, filtering, ranking and continuation digest. Requested stays still select `BookableCount`. Test doubles return the three results explicitly. Internal distinct-resource tests continue to assert G.

## Controlled outcomes

| Evidence at evaluation | Distinct G | Extra R | Public current W |
| --- | ---: | ---: | ---: |
| Five eligible bays, unrelated occupant on S1 before 06:15 | 4 | 0 | 4 |
| Same facts at 06:15 and 07:00 with four-hour protection active | 4 | 1 | 3 |
| Empty protected S1, including after verified departure | 4 | 0 | 4 |
| Entitlement cancelled, vehicle remains on S1 | 4 | 0 | 4 |
| Neither occupant nor protection | 5 | 0 | 5 |
| S5 is fixed backup and unrelated occupant on protected S1 | 3 | 1 | 2 |
| Add a sixth fixed-backup bay to the original fixture | 4 | 1 | 3 |
| 57 eligible bays, one protected, empty → unrelated occupant → departed | 56 throughout | 0 → 1 → 0 | 56 → 55 → 56 |

The fixed-time domain/mapping fixture verifies G, W, actual occupation, advance protection and overlay without recoloring S2–S5. A separate actual public HTTP run uses a temporary Operations PostgreSQL database with synthetic Facility/Payment owners. Its outside-protection baseline is 57. The earlier and zero-buffer adjacent stays each return 57; a one-minute overlap returns 56. A missing accepted policy returns null. Existing price, distance, keyword, source freshness, deadline and cursor coverage is retained. The five-site offline seed at T returned current 43, 56, 39, unknown, unknown and interval 45, 4, 2, 0, 4. MVP-04 has an admitted unlocated vehicle. The earlier 43 distinct bays alone cannot certify its ordinary headroom. This is an offline result; installed data and manual Postman, chatbot and frontend remain separate acceptance.

## Open decisions and conservative behavior

- At 07:00, let two non-overlapping future CAR bookings on S1 have active protection and one unrelated vehicle occupy S1. With G=4 the possible results include 3 with one deduction per affected bay and 2 with one per entitlement. W stays unknown where the answer differs. The lower bound of one proven conflict still permits a known zero when all ordinary capacity is exhausted. Recommend deciding the per-bay rule explicitly.
- When the *protected bay itself* is fixed backup, under maintenance or omitted from eligible evidence, the recovery policy and sometimes its physical state are unavailable. A known distinct count alone cannot resolve that extra demand. Recommend an owner-backed recovery rule for excluded resources. Backup elsewhere never offsets an established ordinary-bay deduction.
- A CAR occupant or motorcycle occupant can block the same compatible physical ID. A motorcycle entitlement affecting a shared bay does not establish which category must supply spare stock. Material cross-category competition remains unknown. Disjoint motorcycle-only claims cannot consume an eligible CAR bay by inference.
- Active commercial commitment outside the advance window retains its existing resource, allocation and quota effects. AV-20 supplies no additional deduction solely for a RESERVED overlay. A future-target headroom contract remains open.
- An open unlocated visit lacks an observed bay; the present consumer cannot always prove whether it overlaps a protected resource or consumes other ordinary capacity. Exact positive headroom stays unknown while that evidence is material. Independently established zero remains zero. No unlocated visit creates a named reservation claim. The guarded admission accounting rule for unlocated and shared-category demand still needs review.

## Actual gate path and proposed enforcement

The controller `ParkingSessionsController.CheckInWalkIn` maps `POST /api/parking-sessions/walk-in/check-in` to `CheckInWalkInCommandHandler`. Supplying a slot at entry is a development-only option. The handler calls `IOperatorIdentityClient.RequireSiteAsync`, opens its Operations unit of work and takes vehicle then site PostgreSQL transaction advisory locks. It rejects an already active plate, validates category, creates the ACTIVE session, publishes its audit, saves and commits. Ordinary entry without a supplied slot has no Facility capacity read and no AV-20 check. It may admit a vehicle with no observed bay. Concurrent different plates are serialized at the site, but serialization alone does not impose a capacity decision.

Reservation-linked entry in `CheckInReservationCommandHandler` additionally locks and reloads the reservation, verifies plate and lifecycle, and creates a session linked by reservation ID. A later scan in `ScanParkingSessionCommandHandler` locks/re-reads the session and calls `GateSlotOccupancy.ClaimAsync`. Its `ReadPhysicalAsync` / `EvaluatePhysical` guard checks competing current claims and observed visits. `ParkingGateSlotClient` requests a separate Facility lease. `OperatorGateSlotRepository.ClaimAvailableAsync` checks physical site availability, compatible type, physical/reservation state, tenant and site, selects with a row lock and records occupancy. A scan can corroborate an active reservation allocation and records the observed location. The existing physical check has no site-wide protection headroom. Departure records actual exit and releases active allocations through `GateDeparture`; the walk-in writer commits locally before requesting release of the scanned Facility slot. A pending or contradictory cross-owner observation cannot establish a new available unit. Forecast expiry never records departure.

**Proposed writer boundary, subject to separate approval.**

1. At ordinary check-in, after identity, vehicle/site locks and duplicate-plate checks, but before session/audit insertion or any slot-claim side effect, invoke a guarded Operations accommodation evaluation using the current writer transaction. Read Operations facts after lock acquisition in the existing read-committed unit of work. A previously displayed W or a separate read-only discovery transaction cannot authorize entry. Preserve all current permission, identity, commercial and physical safeguards. Do not apply the discovery sentinel as a business limit in a writer.
2. Facility must confirm complete current category and eligibility evidence for an operational gate site, with a version/freshness guarantee or fence covering admission. Public discovery requires a published configuration and its independent snapshot can drift. Establish whether an existing maintenance/structure guard and owner lease cover that interval, especially for an unpublished site and entry without a slot. If necessary, agree the smallest site/category capacity evidence or validation contract that needs no invented slot assignment. An Operations advisory lock cannot serialize independent Facility writes.
3. Under the lock, include every already-admitted session once by ID. A verified scan moves it from unlocated to located in that accounting. Deduplicate linked entitlements and effective assignments, and keep other-category use of shared bays visible. For fully known compatible, nonoverlapping ordinary stock, account for each independent unlocated ordinary entrant against that stock once. When admission, entitlement, physical location or shared-category accommodation can overlap, require an agreed correlation rule or a fail-closed result. A guessed named bay, a repeated subtraction after scan, or blocking all future reservations on an unlocated visit would violate existing semantics.
4. Only commit a new active session and audit after the guarded result proves actual accommodation and positive ordinary headroom. Recheck freshness/version immediately before commit under the agreed fencing protocol. Distinguish proven exhaustion from unavailable evidence. Reconcile retry, rollback and remote lease compensation with Facility. Preserve reserved entry under its own safe-accommodation rules. Actual scan recording, including an observed wrong location, remains a different operation. No enforcement claim is made for this checkpoint.

**Gate acceptance gate.** Race two different plates for the last compatible ordinary unit; exactly one authorized session may commit. Race an entrant against protected entitlement activation, an effective reassignment, maintenance/publication change and verified departure. Exercise duplicate-plate retry, denied Operator/site, stale/missing owner evidence, unknown location followed by scan and retry, active linked arrival, rollback before/after remote claim and delayed release. Assert no phantom slot, duplicate session/audit or reservation restriction. Verify the site guard against admission, settlement and scan writers on a real isolated database; verify owner fencing in a separate integration run.

## Verification and Git handoff

The authorized local PostgreSQL 16 container used loopback, temporary storage, the checked-in Operations schema and a fresh database. Only the Operations and public HTTP groups used that database. The extended public fixture paired real Operations facts with synthetic Facility observations of the same slot and a synthetic Payment owner. The container was removed and its absence verified. No broker, installed stack or manual acceptance was exercised.

| Final focused group | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Operations domain/mapping, batch, guarded admission, plate and late reacquisition | 58 | 0 | 0 |
| Public HTTP search, including the extended PostgreSQL fixture | 49 | 0 | 0 |
| Facility-hosted shared evaluator and gate use-case regressions | 49 | 0 | 0 |
| Chatbot owner-response contract | 9 | 0 | 0 |

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryAvailabilityTests|FullyQualifiedName~DiscoveryCapacityBatchTests|FullyQualifiedName~ReservationAdmissionBranchTests|FullyQualifiedName~ReservationPlateGuardTests|FullyQualifiedName~LatePaidClaimReacquiresOriginalSlot"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter FullyQualifiedName~ParkingSearch
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --filter "FullyQualifiedName~ReservationAvailabilityTests|FullyQualifiedName~ReservationGateUseCaseTests"
dotnet test tests/Services/SmartParking.IoTService.Tests --no-restore --nologo --filter FullyQualifiedName~SearchOwnerValidationTests
./scripts/seed-mvp-data.ps1 -Preview -ReferenceTime '2026-11-28T10:00:00Z'
git diff --check
git diff --cached --name-only
git status --short --branch --untracked-files=all
```

The test commands built the affected projects. During development, one C# local name collided with an existing pattern variable. Two new fixture arrangements subsequently exposed mismatches between the intended scenarios and their synthetic facts: a second booking still carried the first bay as its active claim, and an independent-occupant subcase retained PARKING status after removal of its claimant. The corrected fixtures distinguish the unresolved PARKING case from a confirmed unfulfilled entitlement. The table gives final results; interim runs are not additional coverage. Build output included existing NuGet audit-connectivity and package advisories, including NU1900, NU1902 and NU1903. The edited Postman collection parsed and all 50 JavaScript scripts passed syntax validation. Manual requests remain pending.

Source inspection found zero added SQL statements, transactions or owner calls. The extra calculation uses current normalized evidence, small request-local sets, and cancellation checks in the existing evaluator loops. The historical sparse measurement was six current SELECTs per batch at 1, 10 and 100 sites. AV-E1a collected no new benchmark, elapsed-query, allocation or peak-memory measurements. Loaded performance remains open.

Proposed staging inventory follows. New files are the gate review and `WalkInProtectionHeadroom.cs`. All other listed paths are modifications. No file deletion or Git write was required.

```text
ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md
docs/01-requirements/business-rules/02-facility-capacity.md
docs/01-requirements/srs/modules/02-facility-capacity.md
docs/01-requirements/srs/modules/03-discovery-visualization.md
docs/01-requirements/srs/modules/04-reservations-allocation.md
docs/01-requirements/srs/modules/05-sessions-operations.md
docs/03-design/api/SPARK-272-parking-search.md
docs/04-testing/postman/SPARK-272-Parking-Search.postman_collection.json
docs/04-testing/postman/SPARK-272-manual-test-guide.md
docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md
docs/05-project-management/handoffs/SPARK-272-chatbot-search.md
docs/05-project-management/handoffs/SPARK-276-discovery-frontend.md
scripts/seed-mvp-data.ps1
src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/AvailabilityCalculation.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs
tests/Services/SmartParking.UserService.Tests/ParkingSearchEnhancementTests.cs
tests/Services/SmartParking.UserService.Tests/ParkingSearchProtectionTests.cs
tests/Services/SmartParking.UserService.Tests/SearchTestCapacity.cs
tests/Services/SmartParking.UserService.Tests/SearchTestOwners.cs
```

Suggested commit summary `fix(discovery): report walk-in protection headroom [SPARK-272]`. Suggested description: Correlate actual occupants with accepted protected entitlements in the existing current CAR calculation. Publish the resulting headroom, keep interval compatibility independent, and record verification and the guarded gate dependency.

**AV-E2 recommendation.** Proceed to design review for named CAR resource output. Specify that row state describes individual bays and the current aggregate describes walk-in headroom. A consumer must render each independently and preserve unknown, source observation times and protected-but-occupied combinations. No arbitrary second slot is colored. The separate gate writer decision and the motorcycle inventory dependency do not prevent that CAR design review.
