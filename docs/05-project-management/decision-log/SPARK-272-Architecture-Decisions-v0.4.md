# SPARK-272 availability decisions v0.4 — public CAR integration

## 29 November 2026 — AV-E1 submitted for architecture review

The lead accepted both AV-B corrections at their reported verification level and conditionally accepted AV-C. The lead authorized AV-E1 upon passing the isolated PostgreSQL and retrieval-bound gate. That gate passed. Public current and interval CAR search now use the Operations batch reader. AV-01 through AV-19 continue to apply. The complete [v0.3 continuation](SPARK-272-Architecture-Decisions-v0.3.md) retains the original decisions, corrective history, skipped runs and internal reader baseline. The [SPARK-273 v0.8 reference](SPARK-273-Architecture-Decisions-v0.8.md) supplies the shared guarded behavior.

Branch `feature/SPARK-272-driver-view-parking-information-and-availability` entered with a clean worktree and empty index at `62ad4486befa98df67c45c53d57d41716e1d30a8`. Its local origin tracking reference was `a095d3720598804eb687f83456b97d173c0ffa43`, one commit behind. Earlier corrective and AV-C changes were already in HEAD.

## PostgreSQL closure

The Operations connection was initially unset, and the filter skipped all nine database cases. The lead authorized a fresh temporary container from the local `postgres:16-alpine` image. The test used loopback, temporary storage, a new `spark272_gate` database and the checked-in Operations schema. Only this instance supplied the connection for the tests. The first configured run passed eight cases, including both plate guards and late-payment reacquisition. The isolation fixture confirmed PostgreSQL reported `repeatable read/on`, then its independent writer inserted an empty session status and PostgreSQL rejected it with SQLSTATE 23514. The lead approved setting the test writer's status to `ACTIVE`. All nine then passed, including the concurrent commit and subsequent independent read. The database fixtures checked scope pairing, allocation tails and their owners, physical disagreement, tracking behavior, distinct site policies, subset selection, and guarded predicates.

Additional real-database fixtures covered a six-hour accepted historical duration under a four-hour current policy, protection-start equality and the prior instant, exact historical platform/site identities and effective time, independently valid zero, missing evidence, a wrong-tenant policy reference and a structure-edit hold. Malformed snapshot values survive selection for recovery or material uncertainty. Database execution complements the existing parser and contradiction tests. The focused evaluator regressions preserve the wrong-location horizon and the occupied-allocation/session identity decision at allocation-end equality. The test container was stopped and its automatic removal verified.

## Retrieval limits and measurements

`DiscoveryFactBatchQuery.Rows` zips the requested tenant and site keys and applies a lateral SQL `LIMIT 2049` for each scope before EF materialization. `DiscoveryCapacitySnapshot.Calculate` detects overflow separately for sessions, allocations and reservations before returning a count. A returned allocation contributes its scoped owner to the booking query even when the commercial interval has ended. An overflow in either family makes the affected site's count unknown. Unreadable accepted windows survive the lookahead and remain visible to recovery or evaluation.

In three separate sites, 2,048 relevant rows per tested family yielded 2,048 materialized rows and a known one for the unrelated candidate bay. With 2,055 rows stored per tested family, each query returned 2,049, all three sites became unknown, and a fourth site retained its known one. The guarded admission and settlement query uses its own predicates. The limit is a provisional discovery safeguard. Only complete evidence establishes zero.

A request group accepts up to 100 sites and 2,048 resource candidates in total. At saturation the three main families can return up to 204,900 rows each, or 614,700 combined. A maximum of two historical revision IDs per returned reservation bounds the pre-deduplication recovery input at 409,800 IDs. Scope and primary-key lookup further constrain the single recovery query. These bounds apply to returned fact rows. Database scans, JSON sizes, grouping allocations, and evaluation at temporal boundaries still affect practical cost. The existing limit is suitable as a fail-closed provisional guard. Peak memory and deadline behavior at saturation remain open measurement questions. Cancellation flows through the linked deadline, asynchronous queries, and the per-site and domain evaluation checks.

| Eligible sites | Intercepted current SELECTs | Returned main fact rows | Whole reader, ms |
| ---: | ---: | ---: | ---: |
| 1 | 6 | 0 | 126.3 |
| 10 | 6 | 0 | 18.8 |
| 100 | 6 | 0 | 19.6 |

Each sample had one resource per site and used a single reader call. Command interception counted SELECTs. The reader starts one read-only transaction per nonempty call and commits before calculation. The concurrent fixture independently verified its transaction mode. The times are individual elapsed observations with possible warm-up effects. Separate transaction and calculation timings, like-for-like old-reader timings, loaded interval timings, memory, throughput and p95 were not measured.

By source inspection, 100 eligible sites change from 600 to six current SELECTs and from 800 to eight interval SELECTs. Historical recovery adds one SELECT per batch when needed. These figures exclude transaction control and the HTTP owner calls. Public execution pages the Facility catalogue, requests candidate evidence for each eligible CAR group, performs one Operations read for its fresh complete subset, and obtains Payment prices per result group. In the 101-site HTTP fixture the capacity calls contained 100 and one site respectively. Facility and Operations keep independent observation times. Owner HTTP calls occur outside the Operations transaction.

## Public behavior and retirement

`GET /api/parking-search` validates published site and configuration evidence and supplies named eligible resources and observed occupied IDs to the batch reader. Current maps `GenerallyAvailableCount`. A requested stay maps `BookableCount`, applying the site's prospective buffer, the accepted buffered ends of existing commitments, occupancy projection, and the CAR quota. Facility checks maintenance for the requested half-open stay. An occupied observation remains independent of forecast expiry. The handler validates returned scope, version and timestamps, checks freshness at delivery, and retains nullable counts, known closure and known zero. A continuation re-evaluates observations and can return `SEARCH_CHANGED` after a protection boundary affects ranking.

A controlled public HTTP fixture used real Operations PostgreSQL with synthetic Facility and Payment owner responses. Of 57 eligible CAR slots, a confirmed booking protected one. Current counts were 57 outside and 56 inside its accepted four-hour window. An earlier stay and a zero-buffer stay ending at booking start each returned 57. A one-minute overlap returned 56. Removing accepted evidence yielded null and excluded the site with `availableOnly=true`. The deterministic five-site seed preview at T returned current counts 43, 56, 39, 43, unknown and interval counts 45, 4, 2, 0, 4. The original 57 at MVP-02 is retained as historical evidence. Installed-stack Postman, live chatbot and browser acceptance remain with the user.

The old per-site interface, implementation, result, DI registration, and scalar domain/application entry points have been retired. Test callers and the seed preview now use the shared calculation. Guarded commercial and physical checks retain their purpose-specific entry points. Public response shape, pricing and the historical-location route retain their contracts. The shared calculator remains category-aware. CAR is the supported public inventory. Motorcycle inventory stays unknown. External per-resource output requires its own contract.

## Verification commands

Run the Operations and public HTTP tests with `SMARTPARK_QUOTE_TEST_DB` scoped to an initialized disposable Operations database. For the Facility group, `SMARTPARK_STRUCTURE_TEST_CONNECTION` identifies the same disposable PostgreSQL server with create-database permission. The Facility fixture creates its own database. Commands are listed in group order.

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryCapacityBatchTests.Postgres|FullyQualifiedName~DiscoveryCapacitySnapshotTests|FullyQualifiedName~ReservationPlateGuardTests|FullyQualifiedName~LatePaidClaimReacquiresOriginalSlot"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter FullyQualifiedName~DiscoveryCapacityVerificationTests --logger "console;verbosity=detailed"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryAvailabilityTests|FullyQualifiedName~DiscoveryCapacitySnapshotTests|FullyQualifiedName~DiscoveryCapacityBatchTests.Postgres|FullyQualifiedName~ReservationPlateGuardTests|FullyQualifiedName~LatePaidClaimReacquiresOriginalSlot"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter "FullyQualifiedName~ParkingSearch"
dotnet test tests/Services/SmartParking.UserService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~ParkingSearch"
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoverySlotCandidateTests|FullyQualifiedName~ReservationAvailabilityTests"
dotnet test tests/Services/SmartParking.IoTService.Tests --no-restore --nologo --filter FullyQualifiedName~SearchOwnerValidationTests
./scripts/seed-mvp-data.ps1 -Preview -ReferenceTime '2026-11-28T10:00:00Z'
git diff --check
```

| Group | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Original PostgreSQL gate after fixture correction | 9 | 0 | 0 |
| Extended PostgreSQL retrieval, history and measurement | 3 | 0 | 0 |
| Operations after public cutover, overlaps original gate | 41 | 0 | 0 |
| Public HTTP search, confirmed with no-build rerun | 49 | 0 | 0 |
| Facility candidates and shared evaluator | 21 | 0 | 0 |
| Chatbot owner-response contract | 9 | 0 | 0 |

The affected test projects compiled. Build output included NuGet audit connectivity warnings NU1900, AutoMapper advisories NU1903, and the IoT dependency-pruning warning NU1510. The public regressions cover ranking and tie breaks, Vietnamese keyword, nullable availability, source timestamps, delivery freshness, pagination and digest/expiry handling, cancellation, and the existing five-second deadline. The collection parsed and all 50 Postman scripts passed JavaScript syntax validation. Manual requests remain pending.

## Proposed staging inventory

Status indicates the proposed change after review. The index is empty. Paths are repository-relative.

```text
M  ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md
M  docs/03-design/api/SPARK-272-parking-search.md
M  docs/04-testing/postman/SPARK-272-manual-test-guide.md
M  docs/04-testing/postman/SPARK-272-Parking-Search.postman_collection.json
A  docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.4.md
M  scripts/seed-mvp-data.ps1
D  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/CarCapacityRead.cs
D  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryCapacityReader.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationAvailabilityFacts.cs
M  src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/PersistenceDependencyInjection.cs
D  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityReader.cs
M  tests/Services/SmartParking.FacilityService.Tests/DiscoverySlotCandidateTests.cs
M  tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs
M  tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityBatchTests.cs
M  tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacitySnapshotTests.cs
A  tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityVerificationTests.cs
A  tests/Services/SmartParking.UserService.Tests/ParkingSearchProtectionTests.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestCapacity.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestClock.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestHost.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestOwners.cs
M  tests/Services/SmartParking.UserService.Tests/SmartParking.UserService.Tests.csproj
```

Suggested summary `fix(discovery): use protection-aware batched CAR availability (SPARK-272)`. Suggested body: Verify isolated PostgreSQL snapshot, historical protection and per-site overflow. Route current and interval CAR search through the shared evaluator, retire the scalar reader, and update regression coverage and tester expectations.

## Next checkpoint

AV-D1 can proceed as an independent Facility checkpoint for complete registered motorcycle resource evidence. AV-D2 requires proven pooled stock, membership, occupied units, correlation and release. AV-E2 can be reviewed independently for named CAR resources when the intended consumer, resource identity, per-resource uncertainty and freshness contract are established. The aggregate public search already serves AV-E1. No subsequent checkpoint has started.
