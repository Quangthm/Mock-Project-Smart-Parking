# SPARK-272 availability decisions v0.3 — AV-C preflight

## 29 November 2026 — internal AV-C implementation ready for architecture review

**Status.** Both AV-B corrective gates passed. The internal AV-C batch reader is implemented and registered. PostgreSQL execution, live isolation and performance measurements await a disposable database. The public CAR handler continues to call the overlapping-commitment scalar reader. AV-E1 awaits separate approval.

**Baseline.** Branch `feature/SPARK-272-driver-view-parking-information-and-availability`, HEAD and local upstream `a095d3720598804eb687f83456b97d173c0ffa43`. At entry the active session, the domain evaluator and its discovery tests had unstaged edits, and this continuation was untracked. The index was empty. Both corrective changes and AV-C are in the working tree.

### Policy, facts and scope

One nonempty input batch accepts up to 100 trusted tenant/site pairs and 2,048 candidate resources in total. The reader begins a local read-only repeatable-read transaction, takes the database statement timestamp once, and serially reads site state, holds, applicable current policy, open sessions, effective allocations, reservations, necessary referenced revisions and category quota. Current general reads skip current policy and quota. Future points use occupancy validity anchored to that database timestamp. Whole stays use the prospective window, buffer, projection and category quota. Each stored booking supplies its accepted buffered end once. Current or historical policy selection retains platform/site identity and bounds. A missing required policy yields uncertainty where material.

The scope arrays are zipped in PostgreSQL. Each active allocation owner is selected with its tenant, site and reservation ID. Site state and edit holds are deliberately checked by site ID so a conflicting tenant cannot hide a hold or turn a mismatched site into a normal result. Each calculation receives site-specific grouped facts, the original Facility observation time and configuration version, and separate Operations evaluation time. Open visits include all vehicle categories. Physical disagreement is checked against the observed slot, independent of the forecast. No network call occurs inside the Operations transaction.

The reservation query retains active allocation owners, commercial overlaps, relevant pending holds and upcoming confirmed, allocated or parking entitlements. For upcoming entitlements it compares the distance to the target with the accepted JSONB `Values.RESERVATION_PROTECTION_WINDOW` in minutes. The typed nonnegative integral comparison includes equality. Unreadable, missing or out-of-range values survive selection for recovery or uncertainty. No current-policy lookahead ceiling applies. For legacy evidence, the writer's `Platform` and `Site` references must match exact IDs, versions, owner scope and effective time at booking creation. Superseded history must cover acceptance. Recovered durations are resolved once per validated revision pair within the site snapshot. A missing or contradictory reference leaves protection unknown. The reader performs no backfill or payment-state prediction.

The site-specific technical limit is 2,048 rows per session, allocation and reservation family. The query requests one extra row and returns an unknown result for that site on overflow. This implementation choice bounds materialized work even when many future records have unreadable accepted policies. The limit measures facts and is independent of the Facility inventory ceiling. A busy site can exceed it within otherwise valid inventory limits. The three main families can each return up to 204,900 rows over 100 sites, and the database may examine more rows. Request-local indexes group sites, bookings, sessions, allocations and policy references. The inherited domain evaluator still revisits facts at relevant temporal boundaries.

### Focused verification

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryCapacityBatchTests|FullyQualifiedName~DiscoveryAvailabilityTests|FullyQualifiedName~ReservationAdmissionBranchTests"
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --filter "FullyQualifiedName~ReservationPolicyTests|FullyQualifiedName~ReservationAvailabilityTests|FullyQualifiedName~ReservationGateUseCaseTests"
git diff --check
```

Operations finished with **43 passed, 0 failed, 3 skipped**. Facility finished with **54 passed, 0 failed, 0 skipped**. Both projects compiled. Final counts include overlapping corrective coverage. The passing tests include Npgsql command construction and parameter inspection without connecting, historical resolution, policy-purpose isolation, paired scope validation, physical mismatch, overflow, incomplete evidence and the internal 57-to-56 fixture at protection-start equality. The synthetic protected fixture still offers the 07:00–09:00 stay. The three new database fixtures cover actual SQL selection and allocation tails, per-tenant protection and concurrent physical changes under repeatable read. All three skipped. The three historical guarded database cases are independently outstanding. During development a malformed C# SQL string failed compilation and was corrected. The successful standalone Operations test-project build used `dotnet build tests/Services/SmartParking.OperationService.Tests --no-restore --nologo`. Build warnings include NU1900 audit connectivity, NU1903 AutoMapper advisories and CS9107 persistence constructor warnings.

### Performance and disposable verification

| Successful normal path | Previous public reader | Internal AV-C reader |
|---|---:|---:|
| Current | 6 SELECTs per site | 6 SELECTs per batch |
| Future point | No corresponding public path | 7 SELECTs per batch |
| Whole interval | 8 SELECTs per site | 8 SELECTs per batch |
| Read-only transactions | 1 per site | 1 per nonempty batch |

A batch that needs historical protection also executes one SELECT for all required revision IDs. Counts are derived from source and exclude SET and transaction control. At 100 eligible sites in one batch, current reads go from 600 to 6 SELECTs and interval reads from 800 to 8, before historical recovery. The empty batch executes zero commands. Latency, actual SQL command volume, fact-row volume, memory and cancellation timing on a server remain unmeasured.

On the approved disposable schema with `SMARTPARK_QUOTE_TEST_DB` configured, run:

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryCapacityBatchTests.Postgres|FullyQualifiedName~DiscoveryCapacitySnapshotTests|FullyQualifiedName~ReservationPlateGuardTests|FullyQualifiedName~LatePaidClaimReacquiresOriginalSlot"
```

For a comparable before/after measurement, use identical eligible fixtures with 1, 10 and 100 sites, 10 slots per site, equivalent current and interval purposes, and identical occupancy/commitment facts. Read the old path once per site and the new path once per batch. Count commands and transaction starts using EF interception. Record returned rows per fact family. Time from transaction start to commit, the subsequent per-site calculations, and the complete call separately. Record process allocations and repeat with the linked request deadline and a canceled token. Repeat with recoverable historical references and report that additional query separately. The published 1,000-site ceiling covers multiple batches.

### File and Git handoff

Both AV-B fixes use `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs` and `tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs`. The first narrows forecast witnesses. The second validates active occupied-session identity and extends guarded and reporting assertions to allocation end. The records are this v0.3 continuation and `ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md`.

AV-C file inventory for proposed staging after review:

- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationAvailabilityFacts.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationPolicyResolver.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Persistence/PersistenceDependencyInjection.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationPolicyRepository.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Persistence/SmartParking.OperationService.Persistence.csproj`
- Add `src/Services/OperationService/SmartParking.OperationService.Application/Discovery/DiscoveryCapacityResult.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Application/Discovery/DiscoveryCapacityScope.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryCapacityBatchReader.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AcceptedProtectionEvidence.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityPolicies.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacitySnapshot.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryFactBatchQuery.cs`
- Add `tests/Services/SmartParking.OperationService.Tests/DiscoveryBatchCommandObserver.cs`
- Add `tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityBatchTests.cs`

The application contract carries normalized owner scope and observations. The mapper accepts recovered windows. Persistence implements the batched queries, policy resolution and per-site calculation. The project file gives the existing test assembly access to internal query and snapshot types. The tests supply provider and domain checks plus optional real-server fixtures. There are no deletions. The index remains empty. Suggested commit summary: `fix(availability): correct allocation witnesses and batch discovery facts (SPARK-272)`. Suggested body: preserve guarded session integrity at both horizons, supply accepted-policy evidence in bounded local snapshots and keep public activation for AV-E1.

**AV-E1 handoff.** Map validated CAR candidates and per-resource owner evidence in ParkingSearchHandler, retain Facility freshness and physical reconciliation, and invoke the batch reader once per candidate batch. Preserve known zero and unknown through availableOnly, availability sort, cursor consistency and chatbot consumers. Verify MVP-02 via public HTTP and remove ReadCarsAsync, CountAvailableCars and CountAvailable after confirming their remaining callers. Guarded writer reads keep their own fresh transactions. Facility motorcycle inventory and pooled accounting remain separate checkpoints.


## 29 November 2026 — second corrective gate passed

The booking's original claim previously controlled whether the engine checked replacement corroboration. An active OCCUPIED allocation and its owner's single physically located visit on the allocated bay now undergo an independent session identity check in ReservationAvailability.ObserveAt. A different explicit session ID preserves the issued allocation and actual location, marks the affected bay uncertain and suppresses a definitive claim. Matching, absent, reserved and expired evidence retain their existing paths. The mapper already supplies the two identities. Neither guarded precedence nor actual scan workflows required edits.

DiscoveryAvailabilityTests exercises 11:59, 12:00, 12:30, 12:59 and 13:00. Both the projected result and shared guard preserve the matching assignment through 12:59 and require reconciliation for the mismatch. Both release the allocation's effect at 13:00 while retaining actual occupancy. The original rolling-horizon regression remains covered.

The two build-and-test commands in the first corrective record (Operations DiscoveryAvailabilityTests and Facility ReservationAvailabilityTests plus ReservationGateUseCaseTests) passed 32 and 49 cases respectively, zero failures or skips. A preceding Operations run passed 31 and failed one assertion because its hand-built guarded fixture omitted the persisted target. The final fixture supplies the same target and claim as the mapper. Build output included NU1900, NU1903 and existing CS9107 warnings. The three PostgreSQL cases still await an approved disposable database. The focused corrective gate is clear for internal AV-C work.


## 29 November 2026 — corrective gate failed, AV-C held for review

HEAD and the local origin tracking ref both pointed to `a095d3720598804eb687f83456b97d173c0ffa43` at the start of this slice. The active session and this untracked continuation already contained preflight work. The index was empty.

The corrective edit in `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs` narrows the observations used to resolve guarded conflicts at and after forecast expiry. It retains observations linked to a booking with an active owned allocation or carrying an active reservation-linked allocation. Actual physical reporting continues to read the full observation set. The guarded admission and late-payment consumers share this evaluator. Current scan and lease workflows received no edits.

The new wrong-location regression in `tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs` passes. At 11:59 both A and B still require reconciliation. At noon the original AV-B code required reconciliation for both. The correction yields SLOT_TIME_CONFLICT on A and allows B. B still reports actual occupancy, with projected occupancy and effective allocation both false. A fresh noon evaluation again reconciles B and its four-hour projection expires at 16:00.

A second regression test in the same file blocks continuation. The booking ends at noon and its OCCUPIED assignment on B lasts until 13:00. With a matching open session and scan on B, the allocation remains effective at noon and 12:30, independent of projected occupancy. Changing only the allocation's parking-session ID leaves the actual observation intact but incorrectly leaves RequiresReconciliation false at both targets. When the commercial claim ends, the original-slot comparison no longer requires replacement corroboration. The remaining checks do not detect a session-ID contradiction on the same bay. Review is requested for how the evaluator should fence the affected resource when this positive identity conflict exists. The valid finite tail is the passing control.

Focused commands from the repository root were:

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter FullyQualifiedName~DiscoveryAvailabilityTests
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --filter "FullyQualifiedName~ReservationAvailabilityTests|FullyQualifiedName~ReservationGateUseCaseTests"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter FullyQualifiedName~OccupiedAllocationTailMustAgreeWithItsOpenSessionIdentity
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter FullyQualifiedName~DiscoveryAvailabilityTests
```

Both affected projects compiled. Operations initially passed 27 tests. After adding the two identity cases the final Operations group had 27 passes and two failures. Facility had 49 passes. The groups had zero skips. Three PostgreSQL-dependent plate-guard and late-reacquisition checks from the earlier checkpoint still await disposable-database verification. AV-C retrieval, performance measurement and public cutover did not start.

## 28 November 2026 — original preflight record

28 November 2026. The lead accepted AV-B at its reported verification level subject to preflight and authorized AV-C only. [v0.2](SPARK-272-Architecture-Decisions-v0.2.md) retains AV-01–19 and the historical record. Its earlier checkpoint status is superseded here.

Initial branch feature/SPARK-272-driver-view-parking-information-and-availability, HEAD a095d3720598804eb687f83456b97d173c0ffa43, one ahead of the origin tracking ref at 6745319901b637eb938e06d3b58973c22748fb60. Initial index and worktree clean. AV-B reported 94 passes and three disposable PostgreSQL skips. Public protection and live database performance remain unverified.

## Preflight finding

At 08:00 a PARKING booking claims A until 14:00. Its linked open visit is observed on B without an allocation. With four-hour projection, evaluate admission for noon–13:00. An in-memory probe of the existing local domain assembly returned OCCUPANCY_RECONCILIATION_REQUIRED for both proposed locations. The parent source drops this unallocated visit from the admission observation set at noon, yielding SLOT_TIME_CONFLICT on A and allowing B with the other test constraints clear. AV-B retains all reservation-linked visits after the horizon in ObserveAt, including this one with no effective allocation. This changes guarded admission and can affect late paid reacquisition.

Proposed narrow correction: retain actual observations for independent reporting and allocation corroboration. In guarded conflict evaluation after the horizon, carry forward only witnesses relevant to an active reservation-linked allocation. Preserve actual-time scan checks and pre-horizon reconciliation. Add regression coverage for both bays before and at the horizon and keep the genuine replacement/tail regression.

AV-C is held at its conditional preflight. No retrieval or production changes have been made in this checkpoint. Its authorized direction remains exact tenant/site batches, a local read-only repeatable-read snapshot, accepted protection lookahead and historical revision recovery, and purpose-specific policies. The source baseline remains six current/eight interval SELECTs per eligible site. There is no after measurement. Public CAR cutover and retirement of the scalar CountAvailableCars/CountAvailable adapter remain AV-E1; the three database tests and public MVP-02 acceptance remain outstanding.
