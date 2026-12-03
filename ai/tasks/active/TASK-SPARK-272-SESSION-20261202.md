# Session Review — 2026-12-02

## NS-D01 through NS-D07 · 3 December 2026 · final source handoff for PR #139

**Ready for Technical Lead source acceptance.** Branch `feature/SPARK-272-operations-local-parking-simulation`, HEAD `92f9ce8ffc1ff95d9b998e4d6ceb6c00598edad4`, 48 ahead of its local origin tracking ref. The index matches HEAD. There is no pending Git integration operation. The continuation recovered 38 tracked modifications and two new files. Recording this handoff brings the inventory to 39 tracked modifications and two added files, with zero deletions. The implementation is in the working tree. The two new files must accompany the tracked edits when the lead stages the package.

### Source behavior and authority

| Decision | Implemented behavior |
| --- | --- |
| NS-D01 | The six Owner policy paths (catalogue, read draft, save draft, publish, revisions and revision snapshot) use current UserService Owner tenant scope and Facility service-key-authenticated `POST /internal/sites/validate`. Each request names the site and up to 100 authorized tenants. Exactly one active site/tenant match across batches is required. An empty scoped response yields the same 404 for an absent, inactive or out-of-scope site. Contradictory or unavailable Facility evidence fails closed. Draft and revision attribution conflicts reject access. First configuration requires zero Operations structural, pool or policy rows for that site. |
| NS-D02 | Site appeal listings are scoped to current authorized tenants with attributed appeals, with active-site validation for an empty listing. Start, escalate and decide bind the specific appeal. Historical fine reads bind the session and validate every fine against it. A contradictory row returns a conflict. New Owner-issued fines still require current active-site authority. The Operator branch uses current site assignment and retains the existing appeal-review permission. Financial transitions, locks, Payment calls and recovery rules keep their existing implementations. |
| NS-D03 | Every bounded search batch obtains signed Facility candidate evidence for its exact ordered sites and publication versions before sending site/tenant pairs to Payment. Closed CAR and MOTORCYCLE candidates have authoritative pricing scope even without local site-state rows. Only eligible open CAR cohorts enter the capacity calculation. Closure remains known zero, unsupported motorcycle availability remains unknown absent closure, and missing or stale attribution fails before pricing. Facility freshness, capacity count quality, filters, ranking, v3 cursor and SITE tariff precedence retain their existing roles. |
| Revised NS-D04 | The authorized Facility create operation verifies current Owner identity, tenant scope and active tenant. In Development the creation audit's `after_state` has `developmentAdditionalSite: true` alongside the server-generated site snapshot. The site insert, actor-attributed audit and applicable outbox work share one transaction. A failing audit insert rolls back the site. Initial onboarding and ordinary edits do not write this marker. Publication is a later explicit action. |

UserService requires current Owner scope, the same user's approved initial application, review identity, review time, lot setup and tenant membership. For an additional site its Development directory adapter sends the requested site, approved tenant, Owner user ID and review time to Facility. Facility requires Development, an active undeleted site and tenant, a site distinct from its tenant's initial site, the tenant's real onboarding receipt, and no initial receipt on the additional site. It matches the audit actor, creation timestamp at or after review, empty pre-edit and operation fields, exact snapshot site and tenant IDs, and the server marker. The recognized lot type comes from the current Facility profile. Ambiguous matches yield no grant. The initial-site path still checks the original application/site identity and Facility receipt.

Facility repeats the additional-site evidence check in the publication transaction with site and tenant locked. It matches the current name, address and coordinates and requires an undeleted, matching-tenant slot and spatial unit supporting each advertised category. The existing write updates publication revision and catalogue generation, and applicable profile changes invalidate publication. The audit has a persistent site foreign key. Source inspection found creation and edit inserts and no application retention job or update/delete writer for the creation row. Missing evidence fails closed. There is no retroactive approval for unmarked sites. UserService maps the reviewed `RESOURCE_NOT_FOUND`/404 pair to fixed public text.

The Add Parking Site form already supports the site name, address, lot type, model and entrance, followed by structure and registered slot configuration. Policy and tariff configuration remain explicit. The MVP seed supplied Operations site-state and initial policy records for its prepared sites, masking the first-policy defect. Public pricing attribution was a separate local dependency. Reservation eligibility consumes real site policies and reservation evidence and can fail downstream when the Owner cannot create the first policy.

### Verification ledger

The following are executions against different source states, including overlapping cases. Earlier source tests do not qualify the installed stack. The eight retained TRX files are local, ignored evidence under `.cache/ns-d01-d07/`.

| Source stage | Evidence |
| --- | --- |
| Earlier integrated investigation | Reported passes: 45 Driver/Assistant frontend, 15 Operations, 16 Payment and 66 UserService-project cases. |
| First correction session | 25 focused search/UserService cases passed in the test-host output, zero failures and skips. No corresponding TRX was recovered. The filter is recorded below. |
| First Operations qualification | Initial build failed on the appeal-list mapper method group. An explicit projection corrected it. A subsequent 48-case execution produced 47 passes and one historical-finance fixture failure. The corrected eight-case selection includes that case. |
| Disposable Facility PostgreSQL | `AuthorizedDevelopmentCreationCanPublishOnlyAfterExplicitScopedReviewAndRealStructure` passed. It covers an audit-write rollback, pre-publication absence, active/foreign scope, Development and Production, unmarked or wrong-actor evidence, missing resources, profile mismatch, initial and additional publication, revision/generation change, profile invalidation and inactive/deleted sites. |
| Disposable Operations PostgreSQL | `PublicCarCountUsesAcceptedProtectionAndKeepsEarlierStaysBookable` passed with real Operations persistence and controlled Facility and Payment replies. It checks current and interval CAR, lower bounds, filtering, partial coverage and stale attribution without local site-state fixtures. Attempt one failed during setup because Npgsql received psql commands (42601). Attempt two failed because the platform-policy fixture omitted mandatory values (23514). Neither reached a search assertion. |
| Policy and historical finance | Eight passed, including six negative Facility responses, first policy with no local ownership rows, and historical financial access. One overlapping final execution exercised the fine-list handler with owned and contradictory rows. |
| Owner rejection and publication evidence | Five negative cases passed. A final three-case overlapping execution covered the exact directory call and both pending/rejected application denials. |

First 25-case console selection, relative to the repository root:

```powershell
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --filter 'FullyQualifiedName~ClosedSiteUsesFacilityTenant|FullyQualifiedName~MotorcycleReturnsCatalogue|FullyQualifiedName~InvalidOrUnavailableCapacity|FullyQualifiedName~EligibleSitesUseOneCapacityReadPerFacilityBatch|FullyQualifiedName~IntervalClosureUsesOriginalStay|FullyQualifiedName~CapacityEvidenceFlowsThroughActualSearchDi|FullyQualifiedName~PublicationEvidenceTests|DisplayName~RESOURCE_NOT_FOUND|FullyQualifiedName~DeliveryWithdrawsExpired' -v quiet -p:WarningLevel=0
```

The PostgreSQL executions used a cached PostgreSQL 16 image, an ephemeral database directory and a random loopback port. Both test commands used `dotnet test tests/Services/<project> --no-restore --filter <filter> --results-directory .cache/ns-d01-d07 --logger 'trx;LogFileName=<artifact>'`. The Facility selection was project `SmartParking.FacilityService.Tests`, filter `FullyQualifiedName~AdditionalSitePublicationTests`. The search selection was project `SmartParking.UserService.Tests`, filter `FullyQualifiedName~PublicCarCountUsesAcceptedProtection`. The prior interrupted invocation had no recoverable final console result. The subsequent retained artifacts establish the outcomes below. The cleanup check found zero remaining qualification containers.

| TRX artifact | Total | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| [facility.trx](../../../.cache/ns-d01-d07/facility.trx) | 1 | 1 | 0 | 0 |
| [historical-fines.trx](../../../.cache/ns-d01-d07/historical-fines.trx) | 1 | 1 | 0 | 0 |
| [operations.trx](../../../.cache/ns-d01-d07/operations.trx) | 8 | 8 | 0 | 0 |
| [owner-authorization.trx](../../../.cache/ns-d01-d07/owner-authorization.trx) | 5 | 5 | 0 | 0 |
| [postgres-search-final.trx](../../../.cache/ns-d01-d07/postgres-search-final.trx) | 1 | 1 | 0 | 0 |
| [postgres-search-repaired.trx](../../../.cache/ns-d01-d07/postgres-search-repaired.trx) | 1 | 0 | 1 | 0 |
| [postgres-search.trx](../../../.cache/ns-d01-d07/postgres-search.trx) | 1 | 0 | 1 | 0 |
| [publication-evidence-final.trx](../../../.cache/ns-d01-d07/publication-evidence-final.trx) | 3 | 3 | 0 | 0 |

### Changed-file inventory

Paths are relative to the repository root. Shared financial authorization required changing its consumers. Discovery removed a reader method and updated its fakes. The additional-site path spans both publication authorities because Facility repeats the approval check at commit time.

**Facility production**

- Modified `src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Interfaces/Persistence/SiteValidation.cs`
- Modified `src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Interfaces/Persistence/ValidatedSite.cs`
- Modified `src/Services/FacilityService/SmartParking.FacilityService.Application/DiscoveryCatalogue.cs`
- Added `src/Services/FacilityService/SmartParking.FacilityService.Persistence/AdditionalSiteApproval.cs`
- Modified `src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoveryCatalogueStore.cs`
- Modified `src/Services/FacilityService/SmartParking.FacilityService.Persistence/FacilityDirectoryStore.cs`
- Modified `src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresParkingStructureRepository.cs`

**Operations production**

- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Common/Interfaces/Services/ISiteAppealAuthorizer.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryCapacityBatchReader.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Appeals/DecideFinancialAppealCommandHandler.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Appeals/EscalateAppealToOwnerCommandHandler.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Appeals/ListSiteAppealsQueryHandler.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Appeals/StartAppealReviewCommandHandler.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Fines/ListSessionFinesQueryHandler.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/SiteAppealAuthorizer.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Infrastructure/InfrastructureDependencyInjection.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Policies/SiteOwnershipValidator.cs`
- Modified `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs`

**UserService production**

- Modified `src/Services/UserService/SmartParking.UserService.API/Common/ApiExceptionMapper.cs`
- Modified `src/Services/UserService/SmartParking.UserService.API/UserHost.cs`
- Modified `src/Services/UserService/SmartParking.UserService.Application/Authorization/PublicationEvidence.cs`
- Modified `src/Services/UserService/SmartParking.UserService.Application/Authorization/PublicationEvidenceHandler.cs`
- Modified `src/Services/UserService/SmartParking.UserService.Application/Common/Interfaces/Services/IParkingDirectory.cs`
- Modified `src/Services/UserService/SmartParking.UserService.Infrastructure/Services/ParkingDirectoryClient.cs`

**Controlled tests and fixtures**

- Added `tests/Services/SmartParking.FacilityService.Tests/AdditionalSitePublicationTests.cs`
- Modified `tests/Services/SmartParking.FacilityService.Tests/GateTestRepositories.cs`
- Modified `tests/Services/SmartParking.OperationService.Tests/FinancialAppealsAndCutoffTests.cs`
- Modified `tests/Services/SmartParking.OperationService.Tests/Policies/LotPoliciesSecurityAndIntegrityTests.cs`
- Modified `tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityTestHost.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/ApiErrorHandlingTests.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/OwnerApprovalCoordinationTests.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/ParkingSearchHttpTests.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/ParkingSearchProtectionTests.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/PublicationEvidenceTests.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/SearchTestCapacity.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/SearchTestHost.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/SearchTestOwners.cs`
- Modified `tests/Services/SmartParking.UserService.Tests/WorkflowTestSupport.cs`

**Documentation and session record**

- Modified `ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md`
- Modified `docs/03-design/api/SPARK-272-parking-search.md`

### Environment and database

The local root `.env` points `SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH` to `C:/Users/qtang/AppData/Local/SmartPark/parking-history-keys/user-service-private.pem` and `SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH` to `.cache/assistant-docker/user-public.pem`. The private file was materialized from the existing Driver signer and matched to the existing public verifier. Its protected ACL grants the developer account access. The final path edit corrected a transient sandbox profile reference and the configured paths resolved in the persistent profile. The Driver key and key ID were preserved. The two Compose overlays mount only the private signer into UserService and only the public verifier into Operations, read-only.

Both `Assistant__Reads__Search__Enabled` and `Assistant__Reads__Operations__Enabled` are true. Both matching `Origin` entries use `https://operation-service:8443`. The six retired root inputs were already absent. Guest mode and Facility outbox settings were preserved. The frontend environment requires zero changes.

The Operations PFX, password and public CA settings remain unset. Prior checks found no usable Operations bundle in the scoped local locations or matching certificate in the Windows personal stores. The workspace certificates for UserService and Assistant are unsuitable substitutes. An externally held approved bundle can still be supplied. Otherwise the lead must authorize issuance of a protected server PFX with private key, matching password, valid lifetime, DNS SAN `operation-service`, server-auth EKU and chain to the matching public CA. The repository documents owner-supplied material and provides validation/mounting, with no operational credential issuance command. Supply `SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH`, `SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD` and `SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH` through the local environment. The runner validates the bundle with `scripts/operations-tls.ps1`; only the public CA is mounted into Assistant. See [LOCAL-SETUP](../../../LOCAL-SETUP.md) and the [TLS helper](../../../scripts/operations-tls.ps1).

NS-D01 through NS-D04 require zero schema changes. The Development marker uses the existing audit JSON. The separate installed Assistant transition creates the partial, non-unique `ix_assistant_conversation_history` over owner, chat role, descending last-message-or-creation time and descending ID, and removes `ux_assistant_conversation_current`. Immediately before deployment, recheck the old/new index state, pristine management state (revision zero, disabled, no keys) and empty credential, receipt, connection-test, conversation, message, request and tool-run tables. If pristine, use the guarded setup transaction. If the predicate has changed, stop, back up IoT, quiesce old Assistant instances, verify the current-chat prerequisites and present the reviewed [existing-volume transaction](../../../scripts/database/migrations/20261201_iot_assistant_history.sql) before execution.

### Outstanding acceptance

The Technical Lead retains source acceptance and Git authority. After acceptance and TLS readiness, run the Assistant setup checker, then Docker setup with `-ValidateOnly`, then one build-enabled `scripts/run-app-service.ps1 -Service All -NoLogWindow`. Record the accepted revision and worktree state, resulting image IDs, deployed container image IDs and service readiness. No installed transition, deployment, provider setup or business transaction occurred in this qualification.

Use one newly created additional site under an existing approved Owner. Record the same SiteId for one outdoor floor, zone QA-A, two ordinary CAR bays, a valid entrance, explicit late-tolerance policy, and a read-back SITE CAR tariff of 12,000 VND/hour. Establish absence before explicit publication and catalogue presence afterwards, current and one-hour search evidence, Driver marker and details, Assistant discovery once its provider is ready, and continued discovery of the five seeded sites. The historical Driver map defect remains open for installed acceptance.

## PR #138 canonical database merge · 3 December 2026

**Handoff.** Working-tree resolution complete under MR138-A through MR138-D. The Technical Lead owns staging, the merge commit and publication. This entry records the integration into SPARK-272. PR #138's completed session retains its original develop results.

### Git baseline and resolution

Repository `Quangthm/Mock-Project-Smart-Parking`, branch `feature/SPARK-272-operations-local-parking-simulation`. HEAD, ORIG_HEAD and the local origin feature tracking ref were `e5c31c4812d1c410069f8afa44cc91848890d8ac` (0 ahead, 0 behind). MERGE_HEAD was `0fea178b79ad6fab0a8960d7f8dbaa9874a3a16c`, and the merge base was `cc2c30b81b6cbfc489635377e956e43233cee2a1`. No network Git operation was needed.

The initial index held ten automatic changes and four both-modified paths with stages 1, 2 and 3. The three stages identify the conflicting blobs. Marker counts came from their working files. No delete/modify conflicts, untracked files or unrelated tracked edits were visible. All 16 incoming paths were reviewed.

| Conflicted path | Blocks | Working-tree decision |
|---|---:|---|
| `scripts/apply-workflow-migrations.ps1` | 5 | Preserve feature root, env, Compose selection, paired pin, endpoint/container/DB/quiescence checks, User, maintenance and Operations guards. Integrate UTF-8 SQL, quoted stdin relation probes, bounded canonical sections and accurate status and commit reporting. |
| `Discovery/PhaseBFacilityHarnessTests.cs` | 3 | Use the feature discovery fixture without a publication overlay at three calls. Retain the temporal boundaries, payload limit and owner-local mutation/outbox assertions. |
| `DiscoverySlotCandidateTests.cs` | 6 | Use the same fixture at seven calls, including the feature-only Scan case outside the markers. Keep membership, structural eligibility, nullable evidence, fixed backup, route and size assertions. |
| `PublishedSiteLocationTests.cs` | 2 | Use the canonical-only fixture for both publication/location and permission cases. |

The three test paths are under `tests/Services/SmartParking.FacilityService.Tests/`. Comparing with index stage 2 confirmed that every other nonblank source line in those files is intact. The active fixture now accepts no extra DDL. The retired `OccupancyProjectionFixture.cs` remains absent. The incoming change to `TestDoubles/FacilitySlice3IsolatedDatabaseEnv.cs` was already satisfied on the feature branch. Its standalone rerunnable outbox replay and the broker fixture's replay remain available for isolated qualification. The automatic `FacilityLayoutOutboxTests.cs` merge adds canonical EF schema parity to the feature tests. The retired gate staging tests remain absent.

### Database behavior and adoption limits

- Compose initializes six databases from seven canonical files. Facility loads 02 then 03a. Discovery DDL creates the empty publication table, revision and triggers exactly once. The runner loads full files only for a genuinely empty database. A Compose-initialized volume follows the current-base path and may recheck rerunnable sections.
- Current Facility runs the bounded transactional outbox with its reviewed column, constraint and index checks before the existing site-model, maintenance and emergency sections. The three Facility projection tables have no application consumers. The seed's readiness probe was their remaining setup dependency. Both canonical provision and readiness requirements were removed. Existing tables and rows can remain.
- Operations retains `outbox_events`, its lease, claim indexes, historical pending rows and its separate SPARK-393 MassTransit tables. `OccupancyOutboxStore.AddSnapshotRequired` writes sequence zero. The worker claims and acknowledges rows in `outbox_events`. The old `site_event_sequences` allocator had no runtime caller. Remove its fresh provisioning and seed prerequisite. The bounded realtime transaction checks the worker's eight columns and event primary key before commit. The Operations MassTransit relation probes and three Scan/checkout column checks remain. Unknown pre-existing MassTransit column, key or index shapes require owner comparison with SPARK-393. Each successful section can precede a later failure.
- Existing User installations still pass session/outbox preflight and binding-revision checks before media upgrade, then media and full post-verification. Incompatible bases require a separately reviewed migration. The explicit Facility maintenance prerequisite remains. Assistant existing-data plans preserve file order, target and SHA-256. A base sentinel cannot establish Assistant readiness. There is no automatic legacy conversation conversion, ownership inference or site publication.
- Production handlers, registration, contracts, financial logic and seed data are outside the diff. All verification used source, mocked commands or controlled test adapters. Real DDL, populated-schema adoption, PostgreSQL transactions, broker recovery, delivery and installed demo behavior await an authorized isolated environment.

### Verification commands and outcomes

From the repository root, the offline scripts passed under both supported shells:

```powershell
pwsh -NoProfile -File scripts/test-canonical-database-setup.ps1
powershell -NoProfile -File scripts/test-canonical-database-setup.ps1
pwsh -NoProfile -File scripts/test-assistant-migration-plan.ps1
powershell -NoProfile -File scripts/test-assistant-migration-plan.ps1
```

The canonical test intercepts Docker and uses a scratch environment file. Each host covered 24 successful combinations (six services, empty/current, Compose/pinned), plus paired-pin, endpoint, project identity, database identity/quiescence, legacy, outbox failure and missing-quoted-table rejection. The plan test rejects Docker and dotnet calls. The first sandboxed Windows PowerShell invocations were rejected by its authorization manager. Both passed outside the sandbox.

PowerShell Language.Parser.ParseFile passed on the runner, canonical test, both Assistant test scripts and the seed under PowerShell 7.6.9. Windows PowerShell 5.1.26100.9818 passed on the four dual-host scripts. Its parser also rejected the seed's pre-existing PowerShell 7 syntax during an initial five-file check. The seed declares PowerShell Core 7.6 as a requirement. The seed and live Assistant PostgreSQL script were parsed only.

Static checks covered seven ordered canonical mounts, all six bounded Facility/Operations runner sections, the User media, manual maintenance, discovery and Assistant boundaries, quoted names on stdin and all runner psql calls using the validated target. A per-database inventory of CREATE TABLE/INDEX/TRIGGER/FUNCTION declarations found 67 User, 70 Facility, 116 Operations, 52 Payment, 19 Notification and 28 IoT declarations, with zero duplicates within a database. Source search found no retired projection fixture/repository or ledger/allocator references in application and test C#.

```powershell
dotnet build tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --disable-build-servers -m:1 -v:quiet

$env:SMARTPARK_STRUCTURE_TEST_CONNECTION=$null
$env:SMARTPARK_RABBITMQ_TEST_CONNECTION=$null
$env:VSTEST_CONNECTION_TIMEOUT='15'
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-build --no-restore --nologo --filter 'FullyQualifiedName~FacilityLayoutOutboxTests|FullyQualifiedName~DiscoverySlotCandidateTests|FullyQualifiedName~DiscoverySlotCandidatesV2bContractTests|FullyQualifiedName~PhaseBFacilityHarnessTests|FullyQualifiedName~PublishedSiteLocationTests' --logger 'console;verbosity=normal'

$env:VSTEST_CONNECTION_TIMEOUT='15'
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1 --filter 'FullyQualifiedName~CheckoutRealtimeTests.Outbox_BroadcastsCommittedRefreshWithoutFacilityProjection|FullyQualifiedName~CheckoutRealtimeTests.LayoutInvalidatedConsumer' --logger 'console;verbosity=normal'

$env:VSTEST_CONNECTION_TIMEOUT='15'
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo -m:1 --filter 'FullyQualifiedName~CheckoutRealtimeTests.Outbox_BroadcastsCommittedRefreshWithoutFacilityProjection|FullyQualifiedName~CheckoutRealtimeTests.LayoutInvalidatedConsumer' --logger 'console;verbosity=normal'
```

| .NET run | Discovered | Executed | Passed | Failed | Skipped | Aborted runs |
|---|---:|---:|---:|---:|---:|---:|
| Facility initial sandbox | 0 reported | 0 | 0 | 0 | 0 | 1 |
| Operations initial sandbox | 0 reported | 0 | 0 | 0 | 0 | 1 |
| Facility completed | 25 | 11 | 11 | 0 | 14 | 0 |
| Operations completed | 3 | 3 | 3 | 0 | 0 | 0 |

Facility and its dependencies compiled with zero errors and two existing CS9107 warnings. Both initial sandbox testhosts timed out at 15 seconds before discovery. The Facility test command above was repeated outside the sandbox. Operations used its already-built assembly on retry. Facility's 14 skips comprise seven database candidate cases, four Phase B, two publication/location and one PostgreSQL/RabbitMQ relay case. The completed Operations cases cover two refresh event types and the layout invalidation relay.

The prior 108 retirement passes/seven skips, 80 Scan passes, two bounded reads, 114 MVP passes/six skips, 110 PR #137 passes/one skip and 40 final appeal passes stand in their original ledgers with earlier failures and aborted attempts. PR #138's own solution build, dual-shell offline checks and 162 passes/three skips belong to its original develop baseline.

### Manual Git completion

Against feature HEAD there are two additions, fifteen modifications and zero deletions. Six automatic results already match their working files: completed PR #138 session (A), Compose (M), IoT 06 SQL (M), both Assistant PowerShell tests (M) and FacilityLayoutOutboxTests (M). Four automatic results have working-tree adaptations: database README, Facility 02, Operations 03b (M) and canonical setup test (A). The four UU files have the resolutions above. Three further modified files are the active discovery fixture, the seed prerequisite probe and this active session.

The index still holds all twelve unmerged stage entries. Stage the following eleven working files after review. The commands are for the Technical Lead:

```powershell
$facilityTests = 'tests/Services/SmartParking.FacilityService.Tests'
$resolvedPaths = @(
    'scripts/apply-workflow-migrations.ps1'
    "$facilityTests/Discovery/PhaseBFacilityHarnessTests.cs"
    "$facilityTests/DiscoverySlotCandidateTests.cs"
    "$facilityTests/PublishedSiteLocationTests.cs"
    "$facilityTests/FacilityDiscoveryFixture.cs"
    'scripts/database/README.md'
    'scripts/database/microservices/02-facility-service-db.sql'
    'scripts/database/microservices/03b-reservation-operations-service-db.sql'
    'scripts/test-canonical-database-setup.ps1'
    'scripts/seed-mvp-data.ps1'
    'ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md'
)
git add -- $resolvedPaths
git ls-files -u
git diff --cached --check
git status --short --branch
```

When the unmerged list is empty and the staged diff includes all seventeen files, GitHub Desktop can finish the current merge. Suggested subject: `fix(database): integrate canonical setup on SPARK-272 [SPARK-272]`. Suggested body: Integrate PR #138's canonical Facility, Operations and Assistant schemas. Preserve pinned upgrades, owner-local Facility publication and Operations occupation authority. Retain focused offline evidence and the isolated database/broker qualification gap.

## Issued-fine appeal correction · 3 December 2026

The Technical Lead approved APL-D01–D05 and APL-A01 on clean feature HEAD `1b2ff1cd2bd99206d6678f886a188d4c0a76a658`. Branch `feature/SPARK-272-operations-local-parking-simulation` matched its local upstream and was 15 ahead and zero behind `origin/develop` at `cc2c30b81b6cbfc489635377e956e43233cee2a1`. This checkpoint supersedes the two issued-fine limitations recorded below for the preceding implementation. The installed qualification limits still apply.

**INT-F11.** The issued-fine decision now opens the Operations UoW before the vehicle and site guards, verifies fresh scope, appeal, fine, session and controlling checkout evidence, and commits the local change together with one history entry. The decision notification follows commit. Issued-fine review and escalation use the same site serialization. Checkout and departure refresh already tracked open fines under their guards. A controlled competing checkout demonstrated why that read matters: before correction it froze 50,000 VND after a committed adjustment had reduced the fine to 20,000 VND.

**INT-F12.** A paid session exits both unpaid decision paths. A missing, ambiguous or mismatched settled collection gives a retryable error before a new acceptance. After the external lookup, Operations rechecks the current decision and settled order under the guards. It commits acceptance, the exact outstanding obligation, and the genuine order and collection before the Payment POST. The existing settlement consumer and reviewer endpoint share the same refund request, key and guarded outcome attachment. The status consumer also checks the accepted amount; this is the additional source file authorized by APL-A01. Older responses preserve newer financial evidence. A definitive Payment refusal leaves the accepted obligation available for investigation. The unchanged paid-target decision path retains its older POST-before-local-acceptance behavior.

**Recovery and acceptance limits.** A site-authorized reviewer replays the original decision endpoint with the original site, appeal, decision, note and amount. Operations uses the stored financial binding and `appeal-refund:{appealId:N}`. The current staff UI hides this action after acceptance. A process interruption can require explicit API recovery, and exhausted settlement-event retries require authorized investigation. The wire contracts carry the collection on the outgoing request but omit it on responses and status events. Payment owns refund creation, authorization and payout. [Exact API recovery procedure](../../../docs/02-architecture/api/operation-service/02-appeals-fines-and-support.contract.md#24-issued-fine-decisions-and-interrupted-refund-recovery)

### Focused execution

The commands below used cached restore assets and ran only the displayed filters. The Operations test project built its normal dependencies. The initial Payment build emitted NU1900 for the unavailable advisory feed. Its VSTest run aborted before discovery at the sandbox testhost connection timeout. The same built assemblies ran outside the sandbox. All selected cases use controlled fixtures.

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1 --filter 'FullyQualifiedName~FinancialAppealsAndCutoffTests.IssuedFine_|FullyQualifiedName~AC131_AC132_AC133_AC137_CheckoutCutoff_PreVsPostCutoffAndMonthlyCoverage|FullyQualifiedName~PaidDepartureReplayResumesOnlyOutstandingRefundAndKeepsNewerRefundState|FullyQualifiedName~CheckoutPrepareReplayReusesOriginalBindingAndCapturesNewEvidence|FullyQualifiedName~PaidDeparture_StagesRefreshInSameUnitOfWorkOnlyForMatchingOrder' --logger 'console;verbosity=normal'
dotnet test tests/Services/SmartParking.PaymentService.Tests --no-restore --nologo -m:1 --filter 'FullyQualifiedName~AC134_CreateAppealRefund_RejectsPendingOrUnknownTransaction|FullyQualifiedName~AC136_MultiplePartialAppealRefunds_RespectCollectedCapAndIdempotency' --logger 'console;verbosity=normal'
dotnet test tests/Services/SmartParking.PaymentService.Tests --no-build --no-restore --nologo -m:1 --filter 'FullyQualifiedName~AC134_CreateAppealRefund_RejectsPendingOrUnknownTransaction|FullyQualifiedName~AC136_MultiplePartialAppealRefunds_RespectCollectedCapAndIdempotency' --logger 'console;verbosity=normal'
```

| Run | Discovered cases | Executed | Passed | Failed | Skipped | Aborted runs |
|---|---:|---:|---:|---:|---:|---:|
| Operations, initial | 33 | 33 | 32 | 1 | 0 | 0 |
| Operations, refreshed tracked fine and additional handoff cases | 37 | 37 | 37 | 0 | 0 | 0 |
| Operations, final with conflicting cutoff binding | 38 | 38 | 38 | 0 | 0 | 0 |
| Payment, sandbox testhost connection timeout | 0 reported | 0 | 0 | 0 | 0 | 1 |
| Payment, final outside sandbox | 2 | 2 | 2 | 0 | 0 | 0 |

Operations covered partial and full pre-cutoff waiver, bound and unbound cutoff, both orderings against checkout and settlement, concurrent acceptance, rejection, review and escalation, collection match and mismatch, duplicate requests, refusal, failed local save, lost response, early and conflicting events, preparation replay and paid-departure replay. The two Payment cases cover settlement validation and collected balance/idempotency. The fixture uses separate EF in-memory contexts and a shared controlled site guard. Installed PostgreSQL locking and rollback, RabbitMQ delivery and real provider/payout behavior remain unverified. No installed changes or transactions were executed.

**Retained ledgers.** The prior MVP package recorded 114 distinct controlled passes (38 frontend, one Facility, 23 Payment and 52 Operations), six PostgreSQL skips, and successful solution and frontend builds. PR #137 separately recorded 110 affected passes (79 discovery, five Facility, 17 Payment, nine frontend) and one PostgreSQL skip. The 108 retirement passes/seven skips, 80 Scan passes, two bounded-read passes and PR #136/#134 checks retain their historical qualifications. The present run does not add to those totals.

## Final MVP integration checkpoint · 3 December 2026

The continuation started clean on `feature/SPARK-272-operations-local-parking-simulation` at published `4a41a09716315a46d59d882c2345893a07935188`, aligned with the configured upstream and 13 commits ahead of published develop `e9b66203fd992f3d42c8ac2f74259e4209b43d08`. HEAD contains the three-file follow-up to merge `288717a5a`. PR #136, PR #129 and the accepted Discovery/Reservation retirement are present.

Facility retains owner-local guarded structure, audit and authoritative outbox commits. Operations retains occupancy, session identity, candidate compatibility, bodyless Scan, CAR W/B, allocation release and scoped realtime. The earlier open owner-local approval concern is superseded by the Technical Lead's explicit direction. Avoid destructive changes to occupied or committed bays for the demo. Full SPARK-402 and AV-30.1 are deferred.

Driver discovery now renders exact, lower-bound and unknown availability from the six-field response. A certified zero minimum does not mark a site full. Payment prefers a valid applicable SITE revision over wider fallback and only checks effective wider scopes for sites lacking a local revision. The JSONB-safe projection, authenticated site attribution and supported Owner tariff terms remain in use.

First paid departure still saves fine settlement, applicable allocation release and scoped refresh together. A matching Payment event replay resumes only outstanding post-cutoff appeal refunds. Missing collection evidence uses existing consumer retries. The Payment request key remains appeal-specific. Refund response and status event writers reload under the same Operations site guard so an older response cannot roll status back. The unused Driver payment preview and its unresolved Modal reference were removed.

**Installed appeal limitation.** The separate existing issued-unpaid-fine appeal decision handler calls vehicle and site guards that require a current database transaction, but it does not open one and has no ambient transaction from the controller or MediatR registration. The in-memory cutoff test uses guards that do not enforce this prerequisite. That decision path also falls through to an outstanding adjustment if it reads an already settled session but Payment supplies no collection match. If the original settlement event has already been handled, the pending adjustment has no automatic trigger. The approved replay change does not qualify live acceptance of that route. If a settlement-triggered refund remains undelivered after configured retries, existing manual investigation/replay is required. No new recovery mechanism was added.

### Controlled verification

- `dotnet build SmartParking.slnx --no-restore --nologo -m:1 -v:minimal` completed with zero errors. The affected Operations projects were rebuilt for the final filtered test run. The frontend production command `npm run build` from `FE` passed with existing bundle-size and dynamic-import warnings.
- `node --test tests/frontend/driver-discovery.test.cjs tests/frontend/reservation-happy-path.test.cjs tests/frontend/payment-checkout.test.cjs` discovered and executed 38 tests. All 38 passed, including covered zero confirmation and ordinary payable checkout.
- `dotnet test tests/Services/SmartParking.FacilityService.Tests --no-build --no-restore --nologo --filter 'FullyQualifiedName~ExecuteStructureOperationCommandHandler_CommitsOwnerLocallyWithoutPlannerOrRemoteHold' --logger 'console;verbosity=normal'` passed one of one outside the sandbox. The first sandbox attempt aborted before execution at the 15-second testhost connection timeout. The installed Facility and Operations candidate and Scan suites were left at their retained evidence levels.
- `dotnet test tests/Services/SmartParking.PaymentService.Tests --no-build --no-restore --nologo --filter 'FullyQualifiedName~DiscoveryPriceHttpTests|FullyQualifiedName~LateZeroOrderInvoiceAndReceiptShareTheCommitAndAreIdempotent|FullyQualifiedName~ZeroValueReceiptDispositionIsProviderIndependentAndIdempotent|FullyQualifiedName~EnsureReservationDepositOrderCommandHandlerTests|FullyQualifiedName~AppealRefundsAndCoveredCheckoutTests' --logger 'console;verbosity=normal'` reported 25 cases, with 23 executed and passed, zero failures and two PostgreSQL fixture skips. The command refuses to run if the database fixture connection is configured. Tariffs were exercised through a synthetic TestServer and in-memory persistence.
- Retained evidence is recorded separately below. The earlier retirement, Scan, bounded-read and PR #136 results were not rerun as full suites. The latest PR #134 frontend and direct backend counts remain historical.

**3 December 2026 · SPARK-272 configuration cutover.** Operations forwards a bounded batch of site/tenant pairs to Payment with its signed `discovery:prices:read` permission. CAR search uses fresh Facility candidate evidence. For other sites Operations reads active local structure state. A site with no usable attribution causes a dependency error. A scoped site without a tariff returns `not_configured`. Discovery and reservation run with the normal application services. Configure the existing Operations signing key, its matching Facility/Payment public key, User JWT/JWKS trust and the three restricted reservation broker identities. Bind the durable audit queues before starting the services. The Development Compose network uses the explicit local HTTP transport settings. Use HTTPS outside Development.

## DC-R1 closure for Technical Lead review · 3 December 2026

**Current branch and scope.** `feature/SPARK-272-operations-local-parking-simulation` at `6a320bb458fb980ed0192f1524032ebfff032429` matches its local `origin/feature/SPARK-272-operations-local-parking-simulation` reference. DC-R1 started with a clean worktree and index. The previous report captured 97 uncommitted paths at parent `c1f141404a0791963f33ffb6814104c0c5e6c96a`. Before DC-R1, the retirement and independent seed-policy reconciliation were committed together. The 100-path cumulative inventory below includes three additional paths and pre-existing edits to overlapping seed files. DC-R1 preserves that work. Local `origin/develop` is `47f32f381a2f7fa8616e5715695b412b52e802d7`; the branch is six commits ahead and fourteen behind that ref. No remote refresh or develop integration was performed.

- **DC-D12.** Fresh matching CAR candidate evidence supplies tenant identity; a single bounded read per batch covers remaining site IDs with active local structure rows. Publication alone can leave closed CAR, MOTORCYCLE or stale-candidate sites without a row. Search can return 503 before Payment. A scoped site without a tariff returns `not_configured`. The five-site manifest supplies both site and tenant, and the Operations seed synchronizes active rows by site ID. Static inspection verified this identity path at the parent and current HEAD. Installed coverage and availability quality remain separate. The onboarding gap is accepted for this package. [Seed SQL](../../../scripts/database/seeds/mvp/03-operations.sql) · [Local reader](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs)
- **DC-D13-R.** Six deleted deployment files remain absent. Setup and runners use the normal stack. Retired input names remain only where needed for cleanup, regression evidence or historical documentation. Enabled Assistant reads require fixed trusted HTTPS origins. The chatbot owner must establish container connectivity and trust, coordinate local settings with the Lead and verify public search, private Driver reads, response quality, privacy and the widget. [Chatbot owner handoff](chatbot-development-progress.md)
- **DC-D14.** The canonical architecture now describes the published local Scan writer, departure, scoped refresh and guarded read timeout in §§18–20 and the decision trace. Older next actions and working-tree descriptions below are dated evidence. This section governs the next session. [Current architecture](../../../docs/02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md)
- **DC-A01.** The prior DC-1–DC-4 ledger remains 115 discovered, 108 executed and passed, zero final failures and seven installed PostgreSQL skips. Original failed attempts and their targeted corrections remain in the ledger. DC-R1 changed four Markdown files only. New product cases discovered / executed / passed / failed / skipped: **0 / 0 / 0 / 0 / 0**. Checks were static: seed identity and SQL predicates, retired-file/reference audit, Assistant route and option wiring, AV-24 links and source, cumulative inventory, empty index and diff whitespace. Historical AV-24/F01 counts are separate.
- **Next actions.** Reviewer checks the four documentation changes against the linked implementations and inventory. Technical Lead accepts DC-R1 and manually publishes the documentation commit. Independently review the resulting published SHA, then authorize develop integration and affected regressions. Qualify installed PostgreSQL guards/rollback and real broker, outbox, Quartz and SignalR delivery. Complete the chatbot-owner checks and manual MVP acceptance on the approved target. The manual DELETE, ADD OR UPDATE and KEEP blocks below still apply. Actual .env, user-secrets and installed infrastructure remain under Lead control.

DC-R1 modified only this continuation, the chatbot progress handoff, the [Assistant QA guide](../../../docs/04-testing/assistant-handoff-testing.md) and the canonical availability architecture. The three earlier manual commit suggestions describe the package already present in `6a320bb45`. Suggested pending commit: `docs(operations): close SPARK-272 retirement and chatbot handoff`.

### Historical DC-1–DC-4 retirement checkpoint

At the previous reporting checkpoint, the branch was at `c1f141404a0791963f33ffb6814104c0c5e6c96a` with an empty index and an uncommitted retirement above PR #131. Its verification ledger follows. The DC-R1 section above supersedes its publication status.

- DC-1/DC-2 source is present. Search uses the tenant from the normal matching, fresh CAR candidate response, even for incomplete capacity evidence. Only sites still missing scope go into a bounded active `structure_site_state` read per batch. Create/publish alone does not write that row. Completed structure edits do. Closed CAR sites, MOTORCYCLE sites and sites with stale candidates can therefore return HTTP 503 before Payment. There is no additional Facility request. Facility catalogue, candidates and validation wire contracts and the public search response are unchanged.
- Payment accepts `sites: [{siteId, tenantId}]` on the existing POST, plus vehicle type, observation time and optional paired interval. Missing, empty and duplicate site scopes are invalid. Contradictory persisted tenant evidence fails the batch. No applicable revision returns `not_configured`. Current reads return the applicable local-time hourly rate. Interval reads require whole-stay coverage by one revision and use ParkingPricingCalculator with immutable rounding, timezone, time blocks and grace. Explicit discoveryEstimate takes precedence. Unsupported minimums, wider scopes and revision crossings return `not_supported`.
- DC-3 source registers reservation authentication, saga, scheduler, consumers, EF relay and required checkout/audit publishers by default. Only the User operator-access projection remains optional. DC-4 removes both old overlays and four scripts. Normal Compose owns the existing cursor volumes. Assistant Search/Operations still requires a container-reachable HTTPS origin and trusted certificate. No such Operations listener is supplied by the retained local app stack. User TLS remains available.
- Retained evidence: base Compose config with .env.example, the PS5.1 scratch setup harness and general script syntax, and PS7.6 seed parser passed before resumption. Prior AV24-R-F01 ledger records 2/2 controlled tests and 80 earlier passes, historical only.

### Controlled verification ledger

This ledger consolidates the latest outcome of each logical case. All counts below refer to selected cases. The seven skips require installed PostgreSQL. No suite-wide pass is inferred.

| Group | Discovered | Executed | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: | ---: |
| Payment discovery, JWT, reviewed settlement and missing financial evidence | 23 | 23 | 23 | 0 | 0 |
| Actual Owner upsert through discovery, seeded all-day terms and HTTP boundaries | 6 | 6 | 6 | 0 | 0 |
| Operations saga, bounded deadline, scheduler and required financial/audit delivery registrations | 12 | 12 | 12 | 0 | 0 |
| Facility candidate contract and guarded Scan cancellation | 13 | 6 | 6 | 0 | 7 |
| Anonymous search, own reservation reads and test-owned capture-only User delivery | 59 | 59 | 59 | 0 | 0 |
| Independent private Facility-to-Operations authorization | 2 | 2 | 2 | 0 | 0 |
| **Total** | **115** | **108** | **108** | **0** | **7** |

An early Payment compile hit a shared output lock. Build output was isolated. Sandbox VSTest runs aborted before executing tests because the runner could not connect to its child process. Completed results were collected by running the compiled test DLLs with local VSTest communication.

The actual sequence, including failures, is retained in `.cache/SPARK272-retirement`. Each tuple is passed/failed/skipped. Facility `facility-scan.trx` 6/0/7. Payment `payment.trx` 23/0/0 and `payment-compatibility.trx` 3/3/0. Three Development-only fixture startup failures came from validating unrelated handlers in the intentionally partial host. `payment-transport.trx` 4/0/0 after isolating that fixture. Operations `registration.trx` 10/1/0, then `registration-corrected.trx` 1/0/0 after replacing the obsolete admission-only expectation. `normal-delivery.trx` 1/0/0. `private-auth.trx` 2/0/0. User `search.trx` 16/43/0. A caller-supplied bearer header caused JWKS access before anonymous search. The first fix restored valid anonymous requests: `search-corrected.trx` 57/1/0. The outstanding wrong-method request also needed anonymous handling to preserve 405. `search-method.trx` 1/0/0. The capture-only case passed in the first User run. These results predate the final ledger-only update. Do not repeat completed tests to reconstruct the ledger.

Commands were run from the repository root. Use the existing result files for this revision. The command form below records the original options and the table records the actual filter and binary for each result.

```powershell
dotnet build $project --no-restore -m:1 -p:UseSharedCompilation=false "-p:BaseOutputPath=bin/$output/" -p:IntermediateOutputPath=obj/SPARK272/Debug/net10.0/
dotnet vstest "tests/Services/SmartParking.${service}Service.Tests/bin/$output/Debug/net10.0/SmartParking.${service}Service.Tests.dll" "--TestCaseFilter:$filter" "--Logger:trx;LogFileName=$result.trx" --ResultsDirectory:.cache/SPARK272-retirement
```

Each term below uses the VSTest `FullyQualifiedName~` predicate, joined by `|`. The Facility and first Operations runs reused binaries recovered from the interrupted build.

| Result | Service / output directory | Filter terms |
| --- | --- | --- |
| facility-scan | Facility / checkFacility | BlockedFacilityReadDisposesScanTransactionWithoutPlacement, DiscoverySlotCandidateTests |
| registration | Operation / checkOperation | MissingConfigurationFailsAtStartupWithRetiredFlags, ReservationQuartzDeadlineTests, TypedAdmissionRejectsInvalidAndRetiredInputsBeforeDispatch |
| registration-corrected | Operation / checkOperation | SchedulerSagaAndDeadlineConsumerAreRegisteredWithoutActivationFlags |
| normal-delivery | Operation / checkOperation | NormalMessagingRegistersBothFinancialOutcomesAuditAndDurableDelivery |
| private-auth | Operation / checkOperation | DedicatedAuthenticationAndScopePrecedeReading |
| payment | Payment / SPARK272 | DiscoveryPriceHttpTests, ReviewedPaymentSettlementTests, EnsureReservationDepositOrderCommandHandlerTests |
| payment-compatibility | Payment / SPARK272 | DiscoveryReadsTheRevisionWrittenByTheOwnerWorkflow, SeedAllDayRevisionRetainsHourlyAndFreeStayTerms, PlainHttpRequiresDevelopmentOptInAndLocalPeer |
| payment-transport | Payment / SPARK272 | PlainHttpRequiresDevelopmentOptInAndLocalPeer |
| search | User / SPARK272 | ParkingSearchHttpTests, CaptureOnlyConfigurationKeepsTheScopedPublisherAndDisablesDeliveryWorker, OwnReservationReadHttpTests |
| search-corrected | User / SPARK272 | ParkingSearchHttpTests, OwnReservationReadHttpTests |
| search-method | User / SPARK272 | TimeBoundsUnknownQueryAndAntimeridianAreHandled |

**Configuration checks.** Previously passed: Windows PowerShell 5.1 parser on the changed general scripts, PowerShell 7.6.9 parser on the seed script, base `docker compose --env-file .env.example -f compose.app.yml config --quiet` and scratch setup. Following a setup default correction, `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/test-setup.ps1` passed against scratch directories and simulated secrets. The retained overlay combination also passed `docker compose --env-file .env.example -f compose.app.yml -f compose.reservation-private-key.yml -f compose.reservation-public-key.yml -f compose.user-tls.yml -f compose.assistant.yml -f compose.assistant-trust.yml config --quiet` using synthetic interpolation inputs in a child process. No live listener, container or broker was involved. The seed diff removes one Preview output line. Fixture SQL and deterministic identities are unchanged. The source audit found no retired runtime setting, static price binding, legacy disabled implementation or new Facility purpose in `src`. Named cleanup patterns remain in setup/import and retired-flag regression cases.

**Installed checks.** Verify actual database schemas and active structure rows, persistent cursor keys across restart, restricted RabbitMQ ACLs, prebound profile and Gate audit queues, PostgreSQL atomicity, outbox recovery, Quartz redrive and real signed cross-container traffic. Controlled tests establish positive settlement logic and both outcome registrations. Zero-deposit order, invoice and receipt atomicity and provider-backed checkout require their installed fixtures. The unselected full solution and other host fixtures have not been qualified against the mandatory configuration. Assistant Search/Operations needs an approved, container-reachable HTTPS Operations origin with a trusted certificate. The former `https://operation-service:8443` listener came from the retired overlay. The retained User TLS overlay only serves User. No approved replacement Operations HTTPS origin was identified in the supplied configuration. Obtain that origin from the Technical Lead for enabled Assistant reads.

### Manual local configuration

#### DELETE

Remove matching assignments from the actual root .env manually. The list also covers double-underscore application aliases and their colon-delimited configuration equivalents. The last item represents every configured site UUID.

```text
SMARTPARK_DISCOVERY_DOCKER_ENABLED
SMARTPARK_DISCOVERY_DOCKER_DIRECTORY
SMARTPARK_DISCOVERY_DOCKER_CERT_PASSWORD
SMARTPARK_RESERVATION_ADMISSION_ENABLED
SMARTPARK_RESERVATION_SAGA_ENABLED
SMARTPARK_RESERVATION_FACILITY_ENABLED
SMARTPARK_RESERVATION_REVIEWED_SETTLEMENT_ENABLED
SMARTPARK_OPERATION_AUDIT_ENABLED
ReservationAdmission__Enabled
ReservationAdmission__SagaConsumersEnabled
ReservationIntegration__Enabled
ReservationIntegration__ReviewedSettlementEnabled
Messaging__AuditEnabled
Messaging__OutboxDeliveryEnabled
Discovery__Enabled
Discovery__UserOrigin
Discovery__FacilityOrigin
Discovery__PaymentOrigin
Discovery__PaymentServiceKey
DiscoveryPricing__Operations__Current__Key
DiscoveryPricing__Operations__Current__ExpiresAt
DiscoveryPricing__Operations__Previous__Key
DiscoveryPricing__Operations__Previous__ExpiresAt
DiscoveryPricing__SiteTenants__<site-uuid>
```

#### ADD OR UPDATE

The following values suit the protected local Development stack. Reuse existing provisioned credentials and matching key material. Replace the placeholders before use. These services require a signing identity, its verifier, broker credentials and valid evidence freshness. The existing inline PEM mechanism is also supported by Compose. These example path assignments use existing host files.

```dotenv
Discovery__MaxAgeSeconds=60
Discovery__ClockSkewSeconds=5
SMARTPARK_RESERVATION_ALLOW_HTTP_JWKS=true
SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true
SMARTPARK_OPERATION_FACILITY_PRIVATE_KEY_PATH=<absolute-path-to-existing-Operations-private-PEM>
SMARTPARK_FACILITY_OPERATION_PUBLIC_KEY_PATH=<absolute-path-to-matching-public-PEM>
SMARTPARK_RESERVATION_USER_BROKER_USER=<existing-restricted-User-account>
SMARTPARK_RESERVATION_USER_BROKER_PASSWORD=<existing-password>
SMARTPARK_RESERVATION_OPERATION_BROKER_USER=<existing-restricted-Operations-account>
SMARTPARK_RESERVATION_OPERATION_BROKER_PASSWORD=<existing-password>
SMARTPARK_RESERVATION_FACILITY_BROKER_USER=<existing-restricted-Facility-account>
SMARTPARK_RESERVATION_FACILITY_BROKER_PASSWORD=<existing-password>
```

Use HTTPS service and JWKS origins and set both HTTP exceptions to false outside local Development. If Assistant Search or Operations reads are enabled, configure the corresponding `Assistant__Reads__Search__Origin` and `Assistant__Reads__Operations__Origin` with the approved trusted HTTPS origin. No such assignment is available to copy from this checkout.

#### KEEP

Preserve existing values. Placeholders below identify existing material and must never replace it. Keep the currently selected JWT private key source (file, PEM or base64), TLS mounts and all unrelated root settings. User identity, database access, shared service credentials, service origins and broker access are mandatory for the normal stack. Provider, Assistant, optional User projection, JWT key-source alternatives and timeout overrides retain their existing applicability.

```dotenv
SMARTPARK_DEV_PASSWORD=<existing-database-password>
SMARTPARK_SERVICE_KEY=<existing-service-key>
SMARTPARK_JWT_ISSUER=<existing-issuer>
SMARTPARK_JWT_AUDIENCE=<existing-audience>
SMARTPARK_JWT_KEY_ID=<existing-key-id>
SMARTPARK_JWT_JWKS_PATH=<existing-JWKS-route>
SMARTPARK_JWT_PRIVATE_KEY_FILE=<existing-file-if-used>
SMARTPARK_JWT_PRIVATE_KEY_PEM=<existing-PEM-if-used>
SMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64=<existing-base64-if-used>
SMARTPARK_RABBITMQ_USER=<existing-shared-broker-user>
SMARTPARK_RABBITMQ_PASSWORD=<existing-password>
SMARTPARK_RABBITMQ_VHOST=<existing-vhost>
SMARTPARK_RABBITMQ_PORT=<existing-port>
SMARTPARK_RABBITMQ_MGMT_PORT=<existing-management-port>
SMARTPARK_MESSAGING_ENABLED=<existing-optional-User-projection-setting>
SMARTPARK_RESERVATION_ADMISSION_TIMEOUT_SECONDS=<existing-override-or-empty>
SMARTPARK_PAYOS_CLIENT_ID=<existing-if-configured>
SMARTPARK_PAYOS_API_KEY=<existing-if-configured>
SMARTPARK_PAYOS_CHECKSUM_KEY=<existing-if-configured>
SMARTPARK_PAYOS_BASE_URL=<existing-if-configured>
```

Keep database ports, bootstrap passwords, User TLS, Assistant CA/keyring, normal service URLs, SMTP, OTP, media and other provider credentials. Preserve both discovery cursor volumes and both Data Protection purposes. Keep the private resource-availability route's own settings.

#### Normal setup and startup

After the Technical Lead updates the local .env, run the first command at the repository root. Before the second command, confirm the expected schemas, restricted accounts, queue bindings and service-key files. For enabled Assistant owner reads also confirm the trusted Operations HTTPS origin.

```powershell
.\setup.ps1
.\scripts\run-app-service.ps1 -Service All
```

To synchronize user-secrets on an already provisioned installation, the existing alternative is `.\setup.ps1 -SkipDatabase -SkipRestore`. The harness used scratch data only. The actual .env and user-secrets were untouched. No live seeding, database reset, migration, provider settlement, Git staging/commit/push or Jira update was performed.

### Manual commit suggestions

1. **SPARK-272 Price discovery from authenticated Operations site scopes.** Replace manual bindings with fresh candidate evidence and bounded local state reads. Apply effective Owner and seed tariff revisions and verify scoped service authentication.
2. **SPARK-272 Register the normal reservation workflow and durable publishers.** Retire admission, saga, Facility, reviewed settlement and audit/outbox switches. Preserve deadline recovery, both financial outcomes, optional User projection and fixture-owned delivery controls.
3. **SPARK-272 Retire Discovery deployment and align setup and handoff.** Use normal service origins and cursor volumes, remove old overlays and helpers, synchronize retired aliases, and document the Assistant TLS prerequisite.

### Cumulative file inventory against c1f141404

The earlier worktree had 84 modified files, 10 deletions and 3 untracked additions (971 tracked insertions, 1,251 deletions and 58 untracked lines). At DC-R1 entry, the committed baseline already contained 100 changed paths (1,627 insertions, 1,404 deletions against its parent). DC-R1 modifies four existing documentation paths. In the cumulative list below A means a tracked addition relative to the parent. The three additional seed/migration paths were present before DC-R1.

Paths are repository-relative. A identifies an addition relative to the parent, M a modified tracked file and D a deleted tracked file. The Markdown entries are the full documentation inventory. ConfiguredSiteBindings and IDiscoverySiteBindings were removed from their containing sources. UnconfiguredOperationsAuditPublisher was removed from OperationsAuditPublisher.cs. The other four obsolete Operations implementations and the six deployment files appear as D below.

```text
M  .env.example
M  LOCAL-SETUP.md
M  QUICK_START.md
M  UPDATE_SCRIPT_GUIDE.md
M  ai/tasks/active/SESSION-20261128-mvp-seed.md
M  ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md
M  ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md
M  ai/tasks/active/chatbot-development-progress.md
M  compose.app.yml
D  compose.assistant-discovery-trust.yml
D  compose.discovery.yml
M  docs/02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md
M  docs/02-architecture/architecture-decisions/reservation-workflow-target.md
M  docs/03-design/api/SPARK-272-parking-search.md
M  docs/03-design/api/owner-site-retail-tariffs-api-design.md
M  docs/03-design/api/reservation-first-slice-api-design.md
M  docs/04-testing/SmartParking-MVP-Seed-Demo-Guide.md
M  docs/04-testing/assistant-handoff-testing.md
M  docs/04-testing/postman/SPARK-272-manual-test-guide.md
M  docs/04-testing/postman/SPARK-273-manual-test-guide.md
M  docs/04-testing/reports/SPARK-273-deployment-checklist.md
M  docs/05-project-management/decision-log/deferred-and-implementation-register.md
M  docs/07-skills/SmartParking_Env_Config_SKILL_v1.0.md
D  scripts/discovery-docker.ps1
D  scripts/initialize-discovery-docker.ps1
M  scripts/apply-workflow-migrations.ps1
M  scripts/database/seeds/03b-reservation-policy-defaults.sql
M  scripts/database/seeds/mvp/03-operations.sql
M  scripts/load-env.ps1
M  scripts/messaging/provision-profile-audit-topology.ps1
M  scripts/run-app-service.ps1
D  scripts/run-discovery-docker.ps1
M  scripts/run-schema-service.ps1
M  scripts/seed-mvp-data.ps1
M  scripts/setup-assistant-docker.ps1
M  scripts/test-assistant-docker-setup.ps1
D  scripts/test-discovery-docker.ps1
M  scripts/test-setup.ps1
M  setup.ps1
M  src/Services/FacilityService/SmartParking.FacilityService.API/DiscoveryCatalogueEndpoints.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/ReservationServiceAuthentication.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/ReservationSlotMessaging.cs
M  src/Services/OperationService/SmartParking.OperationService.API/Authentication/PassPlanServiceAuthentication.cs
M  src/Services/OperationService/SmartParking.OperationService.API/DiscoveryHosting.cs
M  src/Services/OperationService/SmartParking.OperationService.API/OperationHost.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/DiscoveryPolicy.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryCapacityBatchReader.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryOwners.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/DiscoveryOrigins.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/DiscoveryOwners.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/InfrastructureDependencyInjection.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/PassPlans/PaymentPassTermsHttpAdapter.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Passes/PassFinancialTermsClient.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Passes/PassLatePaymentReconcilerClient.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Passes/PassPaymentOrderClient.cs
D  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/DisabledAccountAccessRequester.cs
D  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/DisabledReservationFactsPublisher.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/FacilityServiceToken.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/OperationsAuditPublisher.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFacilityClient.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationMessaging.cs
D  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/UnavailableQuoteAdmissionStarter.cs
D  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/UnavailableReservationQuoteOwner.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs
M  src/Services/PaymentService/SmartParking.PaymentService.API/Authentication/OperationsServiceAuthentication.cs
M  src/Services/PaymentService/SmartParking.PaymentService.API/Controllers/ReviewedReservationQuotesController.cs
M  src/Services/PaymentService/SmartParking.PaymentService.API/DiscoveryPriceHosting.cs
M  src/Services/PaymentService/SmartParking.PaymentService.API/appsettings.json
M  src/Services/PaymentService/SmartParking.PaymentService.Application/DiscoveryPrices.cs
M  src/Services/PaymentService/SmartParking.PaymentService.Application/DiscoverySchedule.cs
M  src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/InfrastructureDependencyInjection.cs
M  src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/Options/RabbitMqOptions.cs
M  src/Services/PaymentService/SmartParking.PaymentService.Persistence/Adapters/DiscoveryPriceSource.cs
M  src/Services/UserService/SmartParking.UserService.API/UserHost.cs
M  src/Services/UserService/SmartParking.UserService.Infrastructure/Messaging/ProfileMessagingRegistration.cs
M  src/Services/UserService/SmartParking.UserService.Persistence/ProfileOutboxRegistration.cs
M  tests/Services/SmartParking.FacilityService.Tests/GateTestRepositories.cs
M  tests/Services/SmartParking.FacilityService.Tests/ReservationGateUseCaseTests.cs
M  tests/Services/SmartParking.OperationService.Tests/ReservationQuartzDeadlineTests.cs
M  tests/Services/SmartParking.OperationService.Tests/ReservationQuartzDurabilityTests.cs
M  tests/Services/SmartParking.OperationService.Tests/ReservationSagaTransportTests.cs
M  tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityTestHost.cs
M  tests/Services/SmartParking.OperationService.Tests/SimulatedParkingScanContractTests.cs
M  tests/Services/SmartParking.PaymentService.Tests/Integration/DiscoveryPriceHttpTests.cs
M  tests/Services/SmartParking.PaymentService.Tests/LotTariffsTests.cs
M  tests/Services/SmartParking.UserService.Tests/IdentityMessagingTests.cs
M  tests/Services/SmartParking.UserService.Tests/OwnReservationReadFixture.cs
M  tests/Services/SmartParking.UserService.Tests/OwnReservationReadHttpTests.cs
M  tests/Services/SmartParking.UserService.Tests/ParkingSearchHttpTests.cs
M  tests/Services/SmartParking.UserService.Tests/ProfileOutboxBrokerTests.cs
M  tests/Services/SmartParking.UserService.Tests/ProfileOutboxTests.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestCapacity.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestHost.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestOwners.cs
M  tests/Services/SmartParking.UserService.Tests/UserServiceDatabaseFixture.cs
A  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/PricingSiteScope.cs
A  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/PaymentServiceToken.cs
A  src/Services/PaymentService/SmartParking.PaymentService.Application/DiscoveryPriceSiteScope.cs
```


## 1. Session Information

The following AV-DOC, AV-E2d, AV-24 and F01 sections retain the original baselines, evidence and next steps for historical reference. Use the DC-R1 closure at the top for current work.

- **Session ID:** TASK-SPARK-272-SESSION-20261202
- **Date:** 2026-12-02
- **Agent:** Main Agent
- **Branch:** `feature/SPARK-272-driver-view-parking-information-and-availability`
- **Related task:** [SPARK-272](https://mangamanagement.atlassian.net/browse/SPARK-272)
- **Status: Blocked** for joint integration and activation. Documentation and Operations candidates below may proceed under their own approvals.

## 2. Objectives

- [x] Close the accepted Operations availability implementation through AV-E2d and the accepted AV-DOC.2a documentation foundation. The [completed enhancement session][archive] retains execution evidence.
- [ ] Obtain owner evidence, coordinated consumer acceptance and explicit activation approval. The Jira owner retains disposition of the broader issue.

## 3. Work Completed

### 2 December 2026 — AV-DOC.2d

Independent post-push review closed AV-DOC.2c at `5a0657ab002cf31c73a9fb09425af5ffe8a79d23`. The Technical Lead authorized the educational guide, DOC-F04–F06, index and live-status corrections, and static package verification. Entry HEAD, upstream and the directly queried published feature tip matched the closure pin. Parent was `8b0bd901e4d2b3dc3b99ed743275d62325a93fc3`. The entry index and worktree were clean, the guide destination was unused, and seven active and 34 completed records were present.

AV-DOC.2d is implemented and statically verified at the levels in §7. The English guide teaches G, signed W and Wp, whole-stay B, accepted policy, evidence quality, consumer presentation and the target refresh chain. It includes 18 worked examples, five additional scenarios, seven answered exercises, a bay sketch, two time-track diagrams, a realtime flowchart and a glossary. The Technical Lead handles publication. Independent review of the published .2d package remains pending.

### 2 December 2026 — AV-DOC.2c (DOC-A11)

DOC-A10 accepted AV-DOC.2b. Independent post-push review verified and closed that checkpoint at `8b0bd901e4d2b3dc3b99ed743275d62325a93fc3`. The checkout, upstream and published feature tip matched on entry to .2c. DOC-A11 authorized alignment of up to 35 existing Markdown files (34 listed documents and this session). Independent post-push review closed the resulting 35-file .2c package at `5a0657ab002cf31c73a9fb09425af5ffe8a79d23`. Joint integration and activation remain blocked.

DOC-A07 accepted the canonical architecture and contracts after independent review of the published foundation. DOC-A08 authorized this session disposition. Before the move, the incoming-link check found a live Facility–Operations handoff reference outside the nine-file scope and stopped with a clean worktree. The reviewer verified the link at the published baseline. DOC-A09 authorized its one-line definition repair. DOC-A10 and the subsequent independent review closed the published package.

| Accepted checkpoint | Recorded evidence |
|---|---|
| AV-E2c.1a/.1b | Canonical calculation corrections, bounded retrieval and scope-specific PostgreSQL qualification. |
| AV-E2c.2a | 76 distinct controlled passes, one isolated PostgreSQL pass and 18 repeated evidence captures. |
| AV-E2b.3a | 39 distinct controlled passes. |
| AV-E2b.3b | 29 distinct final passing controlled cases over 30 executions. |
| AV-E2b.3c | 13 distinct final passing isolated PostgreSQL cases over 16 executions. The performance measurements belong to those fixtures. |
| AV-E2d.1 | A12 authorized bounded implementation. A13 accepted 56 distinct controlled passes and 44 additional passing executions. Independent review of published source and assertions at `b35575dbcbf4dc9ad535de9e29e1f37a376de512` satisfied A14's execution condition. |
| AV-E2d.2 | A14 separately authorized isolated PostgreSQL. Four distinct methods ran once each, covering five objectives with zero failures, skips or repeats. A15 accepted the results and two-file closure. Independent publication review verified `76995626db85bb5d00a5adbafbadf7da45cf95d0`. |

The [A14 observations][observations] record admission-owner inclusion and exclusion, equal site totals for full and motorcycle-only views, seven ordinary SELECTs and an eighth for accepted historical policy recovery. In one mixed-site read, the 2,049-row scope degraded, the 2,048-row scope retained exact 0/0 and the healthy site retained exact 1/1. The fixtures also distinguished original stay from commercial buffer and measured the exclusive projection cutoff on one database instant while actual occupation persisted. The [isolated instance, commands and cleanup][cleanup] identify the environment and its teardown. The evidence groups overlap. Each retains its original verification level.

Group A milestone: aligned the gate review, implementation register, policy catalogue, MVP and Owner handoffs, and scan design. Historical fixture evidence and scan transport were retained.

Group B milestone: aligned Facility owner instructions, structural authority, SRS/business rules/use cases, and architecture/API design. The exact wire remains owned by the accepted specifications. DOC-F03 records the provisional Facility caller budget.

Group C milestone: aligned release-specific frontend/chatbot guidance, QA expectations, AC-097 and historical S06 routing. Demo execution and later installed acceptance remain separate.

## 4. Technical Decisions

- The [canonical architecture][architecture] governs AV-01–AV-31, E2B-D01–D17 as amended by D18–D20, E2C2-D01–D09 and AV30-D01–D06. Its decision crosswalk and [historical v0.11][decisions] preserve supersessions. Latest explicit Lead decisions and approved companion requirements govern.
- Facility owns genuine structural identity, restrictions and model/mapping revisions. In the approved target it commits authorized local structural changes and required durable facts atomically. The complete producer and reconciliation path remains separately gated. Operations owns recorded occupation, movement and verified departure. It calculates G, signed W = G − R − U, projected Wp and whole-stay B. Registered stock, visible resources and actual occupation are independent. A certified minimum of zero leaves the exact count unknown. The interval uses structural eligibility on original `[S,E)` and commercial compatibility on `[S,E+buffer)`, applying the buffer once. Forecast expiry never clears actual occupation.
- Payment owns financial execution. The original SPARK-273 guarded reservation workflow and approved broker exception remain in force. Availability is advisory. D18 limits private freshness checks to structural input age. D19 preserves public freshness and withdraws per-resource validity certificates. D20 requires genuine maintenance activation events.
- The December 4 demo uses PR #122 at `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a`, four-field exact-only availability and v2 cursors. The published feature has six-field exact/minimum availability and v3 cursors. The [public API][public] selects current or a paired interval. The [private CAR API][private] supports current, explicit future point and interval via `POST /internal/discovery/v1/resource-availability:read` and stays default-disabled pending joint activation.
- Refresh uses explicit actions and supported scoped invalidations. Business polling, a new scheduler, worker, cache, persistent calculated projection, infrastructure and distributed coordination are outside the approved design.

## 5. Files Changed

| File or group | Historical AV-DOC.2b change, now published |
|---|---|
| [Completed enhancement session][archive] and this continuation | Move the original evidence file from active to completed, insert its dated closure, and open this focused record. |
| [Canonical architecture][architecture], [private API][private], [architecture index](../../../docs/02-architecture/architecture-decisions/README.md) and [decision-log index](../../../docs/05-project-management/decision-log/README.md) | Record accepted publication and route readers to evidence or remaining work. |
| [v0.10](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.10.md) and [v0.11][decisions] | Repair pre-annex evidence links and align the v0.11 successor notice. |
| [Public API][public], [chatbot handoff](../../../docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md) and [tester handoff](../../../docs/04-testing/reports/SPARK-272-final-tester-handoff.md) | Repair historical execution links. |
| [Facility–Operations contract](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md) | DOC-A09 repairs only the session reference definition used by the authority table. |

**AV-DOC.2c inventory:** Group A M11/M18/M24/M37/M42/M43, Group B M08–M10/M19–M23/M25–M29/M31–M33, Group C M12–M16/M34–M36/M38–M41, and this active continuation. All 35 entries are modified Markdown.

| AV-DOC.2d inventory | Change |
|---|---|
| [SmartParking-Availability-Calculation-Guide.md][guide] | Added the educational reference. |
| [Research and reference README](../../../docs/06-research-and-reference/README.md) | Indexed the guide and linked its normative source. |
| `ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md` | Recorded .2c closure, .2d authorization and verification in this active continuation. |
| [Main SRS](../../../docs/01-requirements/srs/smartpark-srs-v1.1.md) | DOC-F04 clarifies immutable or recovered accepted protection and requires exit/re-entry after a paid stay. Billing cutoff, settlement, gate authorization/action and verified departure remain distinct. |
| [Historical 3D design](../../../docs/03-design/api/3d-digital-twin-api-design.md) | DOC-F05 supersedes the old cadence and T−5 for current allocation, availability, occupation and refresh. It records the historical reference limitation and preserves SPARK-228 scope. |
| [UC-GATE-01](../../../docs/01-requirements/use-cases/uc-gate-01.md) | DOC-F06 places the advisory warning and applicable acknowledgement or authorized override before entry authorization in the target sequence. |
| [Canonical architecture][architecture] | Updated the §20 checkpoint row and linked the non-normative guide. |
| [Handoff README](../../../docs/05-project-management/handoffs/README.md) | Recorded completed .2c owner-document alignment and retained canonical routing and outstanding gates. |

## 6. Issues and Blockers

| Workstream | Responsible owner(s) | Dependency and next evidence |
|---|---|---|
| SPARK-407-A1/A2 and AV-E2c.2b | Facility | Apply Facility owner checkpoints F-A11–F-A14. Verify original Operator role and assigned-site authorization for monitoring under A1. Under the applicable A2/producer gate, supply genuine site-scoped structural candidates, exclusive category, completeness, restrictions, backup and original-stay eligibility. |
| AV-E2b.4 and Operator layout | Facility, Operations and Operator frontend | Demonstrate the actual Facility signer, trusted verification key lifecycle and rotation, original role/assigned-site checks, matching immutable model and mapping revisions and one scoped Operations call. Exercise authorized composition, neutral failure and rendering with actual services. |
| SPARK-276 and chatbot | Frontend and chatbot owners | Verify exact and minimum handling, v3 ordering/cursors, stale/unknown cases and the demo boundary. Exercise D12 booking entry with a genuine site and permitted prefill, and D13 privacy through actual consumers. |
| AV-E2c.2c public cutover | Facility, Operations, frontend, chatbot, QA and Lead | Coordinate genuine producer and compatible consumers. Verify filter, ranking and release behavior together before seeking activation. |
| AV-F | Service owners, security, QA and on-site Operator | Supply installed-service trust and authorization evidence, broker behavior, representative performance, end-to-end and manual journeys. Consumer and physical acceptance are outstanding. |
| AV-24 | Operations, with Facility and gate owners | Separately review a source-backed plan for Operations-local occupation, movement and departure writers. Trace all current claim/release callers, physical exclusivity, concurrency, replay safety and lifecycle guards. |
| Public explicit future point | Operations and public consumer owners | Obtain separate selector contract and consumer review before implementation. |
| L03 | Operations and Lead | Measure query cost, cancellation and scaling with representative inputs. Submit query prioritization separately. |
| AV-DOC.2d | Technical Lead and independent architecture reviewer | Publish and independently review the documentation package. The closed .2c DOC-F03 records the provisional 2,000 ms Facility timeout, capped by the remaining outer budget, alongside the separate implemented 1,500 ms Operations budget. |
| AV-D1 and AV-D2 | Facility inventory owner and Operations | D1 needs genuine exclusive, exhaustive named motorcycle inventory and eligibility. D2 needs disjoint pooled stock and correlated operational evidence. |
| Policy publication | Owner policy service and Operations reader | Verify owner-side consistency, validation and atomic rejection across publication paths. Retain accepted historical terms. |
| D08/SPARK-402 and SPARK-403–409 | Operations recovery owner, Facility durable producers, Payment for financial effects | Verify genuine committed facts, identities and replay, scoped reconciliation and no-op behavior. Preserve existing rights and financial effects. |
| AV-30.1 and realtime | Operations, Facility, realtime consumers and QA | After committed reconciliation or a proven successful no-op, evaluate bounded affected current site/category availability once. Prove scoped invalidation and actual consumer reread of its own selection, including degraded outcomes, then end-to-end acceptance. |

## 7. Validation Results

Historical controlled and isolated PostgreSQL results remain in §3. The accepted .2c review recorded the G01–G18 register check and a SPARK-276 synthetic-slot finding. Those remain earlier evidence.

| Verification | AV-DOC.2d result |
|---|---|
| V01 scope | Pass. One new guide, seven authorized Markdown modifications, no moves or deletions, empty index and no unrelated untracked files. |
| V02 educational completeness | Pass. Reviewed the guide and counted examples 1–18, scenarios A–E, seven questions and seven answers. |
| V03 arithmetic | Pass. Independently recomputed distinct-bay sets, headroom deductions and half-open overlaps. Examples 1–11 give W of 5; 5→4; 3; 3; 5→4→4→5; 4→4; 3; 5; 4→4→4→5; 2; and −1. Examples 12–13 give Wp 4→5 in each sequence. Example 14 gives initial B=1 and subsequent 0, 0, 1. Example 15 gives B=0 and B=1. Examples 16–18 establish the stated bounds, zero/unknown distinctions and invariant G=4/W=2. Rechecked all five additional scenarios and exercise answers against their assumptions. |
| V04 temporal and policy | Pass. Checked inclusive protection, exclusive rolling cutoff, unchanged actual occupation, explicit future-point equality, independent tails and accepted revisions. Example 14 checks full later stays and the 10:59/11:00 maintenance boundary. |
| V05 quality | Pass. Five-bay completions yield {4,5}. For the larger illustration, G≥80, R≤2 and U≤3 imply W≥75 across the assumed bounds. The illustration claims neither exactness nor attainability. Checked minimum zero, exact zero, unknown, inapplicable and signed W. |
| V06 release and consumers | Pass. Compared both exact API specs and verified local PR #122 merge pin. Reviewed release-specific selectors, count quality, cursor revisions and default-disabled private state. |
| V07 DOC-F04–F06 | Pass. Checked the three corrections against the canonical architecture and the companion sessions, reservation and gate requirements. |
| V08 package consistency | Canonical routing, requirements, owner handoffs, public/private wire and active/archive links checked against the published .2a–.2c diffs. The G01–G18 item text was unavailable in the checkout or assignment, so a fresh item-by-item register check is [UNVERIFIED]. The accepted .2c check remains recorded above. |
| V09 links and history | Pass for changed local links, heading references, Markdown coherence and protected blobs. Historical 3D debt stays at ten unresolved targets across eleven occurrences in the parent, HEAD and worktree. All eleven historical revision blobs, all 40 protected session blobs, and 22 frozen baseline and traceability blobs match HEAD. Both requested annexes are 147,560 bytes, SHA-256 `7ef30ae8afa698589b5889926164f3b817757191318460573db745008a1d8dcf`. The standalone and embedded v0.7 bodies are 147,052 bytes, SHA-256 `c3b9ad7ed4f7a707569c46e1b51de88e8912084320cabfb5e33ae6410056a1f6`. |
| V10 diff and session | Pass. Reviewed status, name-status, stat, numstat, whitespace, staged inventory and the complete untracked guide. This continuation stays active. Independent publication review remains pending. |

Verification was static. Runtime execution, product builds and tests, installed-service and manual acceptance, feature activation and Jira actions were outside this documentation checkpoint. The unavailable external demo checklist and technical-report guide remain outside the package.

## 8. Git Status

AV-DOC.2c's local handoff consisted of 35 unstaged Markdown modifications. Its independent publication closure is recorded in §3. AV-DOC.2d entry and exit used `feature/SPARK-272-driver-view-parking-information-and-availability` at `5a0657ab002cf31c73a9fb09425af5ffe8a79d23`, matching its origin tracking branch, zero ahead/behind. Entry was clean. Exit has seven unstaged Markdown modifications and the untracked guide, with an empty index, seven active records and 34 completed records. No staging or publication was performed.

## 9. Handoff / Next Steps

- [ ] Technical Lead: manually publish the eight paths listed in §5. Independent architecture reviewer: verify the published .2d guide, editorial corrections and static evidence before closing the checkpoint.
- [ ] Each owner: bring the product evidence in §6 to the applicable checkpoint. The joint gate remains blocked and independent Operations work retains its own approvals.

## 10. Context for Next Session

Start with the [accepted architecture][architecture], [public release contract][public] and [private wire contract][private]. Use the [guide][guide] for teaching and the [archive][archive] for historical commands, fixtures and findings. Confirm branch and publication with `git status --short --branch --untracked-files=all` and `git rev-parse HEAD '@{upstream}'`. The documentation programme can close after independent review while the broader product continuation remains active. The product work and evidence in §6 retain their own authorization and activation gates.

## 11. AV-24.2b-R · Operations-local parking Scan · 2 December 2026

The Technical Lead replaced the uncommitted AV-24.2b package on the PR #126 baseline. This entry supersedes the receipt, live-slot index, new endpoint, enablement policy, separate command and phased retention of the old physical writer in AV24-D11/D13/D17 and the original AV-24.2b authorization. The withdrawn receipt/index SQL and its installation preflight have been removed.

### Implementation

The existing Operator Scan button reads assigned-site parking sessions and sends the oldest active, unlocated CAR's reference to the existing bodyless `POST /api/parking-sessions/{referenceId}/scan?siteId={siteId}`. The handler authorizes the site, resolves the session or reservation reference, and returns the existing open location on retry. The global normalized-plate guard precedes the site guard. It reloads the target, reads the current signed Facility discovery representation, then evaluates the existing Operations current availability calculator on an independent read-only context. The site guard spans evaluation, the final vacancy check and commit.

Selection requires genuine registered exclusive CAR membership, known structural eligibility, known physical vacancy and a known ordinary bay. Empty protected or allocated bays participate. Scan chooses uniformly from the proven pool, checks structural freshness, fulfills only a matching effective allocation, records the slot and scan time, and queues the site refresh in one save and transaction. The existing session DTO carries the committed result. Scan does not move an already located session. The existing checkouts record departure and preserve settlement and allocation release. All refreshes use the existing Operations outbox.

Facility supplies registered structural membership, eligibility, restriction evidence and fixed-backup designation over its existing discovery route. Public discovery retains its existing wire fields. Facility claim/release commands, routes, mutation store, projection worker and repository were retired with the Operations lease client and compensation. Facility's operational and structural layouts and structure-edit guards now use occupied slot IDs from the existing Operations commitments snapshot. Owner, operator and public redaction boundaries remain in their respective handlers. The historical projection schema and records were preserved. The frontend renders actual session evidence and retains the display clock and SignalR refresh. The local pending queue, random placement, fabricated camera/session data, five-minute Scan timer and walk-in picker were removed.

### Verification evidence

| Evidence | Result |
|---|---|
| Earlier AV-24.2b checkpoint | 296 passes and 16 environment skips in the recovered historical ledger. Retained evidence includes 75 public search passes and earlier canonical five-bay/formula oracles. The public integration skip and other database skips remain unverified. The 296 total is historical and contributes zero to the revision total. |
| Superseded | Receipt replay/retention, receipt and index mappings, second save, new site-level endpoint, request-key parsing and simulation-policy tests. Previous remote-claim, projection and explicit-slot expectations are superseded. |
| Gate and Facility checks recovered during this revision | 42 passed across gate use cases, CQRS/security and the existing candidate validator. The later 18-case run had 15 overlaps and added three distinct cases covering canonical protected-bay placement, current-site validation and redaction. |
| Other recovered revision results | 4 checkout/realtime tests, 6 existing cross-service structure HTTP checks and 16 Scan route/strict Facility client cases passed. The previous route/transport process finished with exit code zero. |
| New checks at resumption | Both Facility response-shape cases passed. The 17-case Scan run added one distinct case for expired structural input. The other 16 were affected guard/response regressions. The independent-reader guard test passed. The Postman collection and environment parsed, all request scripts compiled and both Scan requests were bodyless. |
| Frontend | 4 distinct Node cases passed across Scan selection, committed rendering, checkout refresh, Cashier refresh and slot inspection. The production build passed and targeted TypeScript semantic/syntax checks returned zero diagnostics for all five changed application files. An additional Owner dashboard test failed because its existing mock lacks `getSessionGeneration`. OwnerDashboard and that mock discrepancy predate this change. |
| Recovered frontend dependency gap | The checkout component test passed using the locked FE dependencies installed in a temporary directory. The repository dependency tree was untouched. The missing workspace Vitest launcher, earlier empty filter and interrupted test-host attempts contribute no passing results. Cached .NET builds reported NU1900 for unavailable advisory data and existing CS9107 warnings. |

The revision has **80 distinct passing cases** across .NET, Node and Vitest. Repeated regressions, builds, static checks and withdrawn cases are excluded from the total. Controlled save-failure evidence confirms the handler does not commit on failure. Actual PostgreSQL rollback, contention and cross-service refresh delivery require installed integration verification.

### Integration and handoff

The source producer and consumer are present. Joint rollout requires a current CAR publication, trusted Facility origin, existing signed Operations credential and discovery freshness settings, plus coordinated deployed versions of the occupied-slot snapshot and its Facility consumers. The consumer rejects an older snapshot missing occupied-slot evidence. Qualify the structural SQL against actual mixed, restricted, backup and legacy rows, PostgreSQL concurrency/rollback, real outbox and SignalR delivery, and browser check-in → Scan → existing checkout. Cash, PayOS and monthly-pass end-to-end runs remain gated. No infrastructure was started, no features were activated and no Jira state changed.

Manual commit subject: `SPARK-272 Use the existing Scan for Operations-local bay placement`

Manual commit description: Select a proven empty registered CAR bay using existing availability and transaction guards. Move layout occupation reads and departure refresh to Operations, retire Facility physical mutation and projection, and remove client-side simulated assignments.

### Exact cumulative inventory against PR #126

Paths are relative to the repository root. A includes untracked files. D includes the previous Facility projection fixture, whose discovery-only replacement appears under A. Changes are counted without rename detection. The index is empty of staged changes. The continuation branch and local develop point to `1ac464f673481237b4e76117d3bdb1bd15164939`. The independent SPARK-402 branch remains at `79c72ea03954cbc0bbd513ce9db312e711d4a756`.

94 files. 2 added, 69 modified, 23 deleted. 1,069 insertions and 2,202 deletions, including the new files and this record.

```text
M  FE/src/lib/operatorApi.ts
M  FE/src/roles/operator/check-in-out/CheckInOut.tsx
M  FE/src/roles/operator/parking-lot/LotStatus.tsx
M  FE/src/roles/operator/parking-lot/SlotInspectionModal.tsx
M  FE/src/roles/operator/parking-lot/useLotStatus.ts
M  FE/tests/realtime-screen-wiring.test.cjs
M  ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md
M  compose.app.yml
M  docs/04-testing/postman/SPARK-244-manual-test-guide.md
M  docs/04-testing/postman/SmartParking-Realtime-Layout-SPARK-244.postman_collection.json
M  docs/04-testing/postman/SmartParking-Realtime-Layout-SPARK-244.postman_environment.json
M  docs/04-testing/test-plans/SPARK-238-branch-verification-test-guide.md
M  docs/04-testing/test-plans/SPARK-244-branch-verification-test-guide.md
M  src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/DiscoverySlotCandidatesController.cs
M  src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/FacilityController.cs
M  src/Services/FacilityService/SmartParking.FacilityService.API/FacilityHost.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Interfaces/Persistence/IOperatorGateSlotRepository.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Interfaces/Persistence/IStructureCommitments.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/DTOs/FacilityDtos.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/DiscoveryCandidateSlot.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/DiscoverySiteRequest.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/ReadDiscoverySlotCandidatesQuery.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/ReadDiscoverySlotCandidatesValidator.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Occupancy/IOccupancyProjectionRepository.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Occupancy/OccupancyProjectionEvent.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Gate/Commands/ClaimGateSlot/ClaimGateSlotCommand.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Gate/Commands/ClaimGateSlot/ClaimGateSlotCommandHandler.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Gate/Commands/ClaimGateSlot/ClaimGateSlotCommandValidator.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Gate/Commands/ReleaseGateSlot/ReleaseGateSlotCommand.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Gate/Commands/ReleaseGateSlot/ReleaseGateSlotCommandHandler.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Gate/Commands/ReleaseGateSlot/ReleaseGateSlotCommandValidator.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Layout/Queries/GetOperationalLayout/GetOperationalLayoutQueryHandler.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Occupancy/Commands/ApplyOccupancyProjection/ApplyOccupancyProjectionCommand.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Occupancy/Commands/ApplyOccupancyProjection/ApplyOccupancyProjectionCommandHandler.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Occupancy/Commands/ApplyOccupancyProjection/ApplyOccupancyProjectionCommandValidator.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Structure/Queries/GetParkingStructure/GetParkingStructureQueryHandler.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/OccupancyProjectionWorker.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/ServiceClients.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/SmartParking.FacilityService.Infrastructure.csproj
M  src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoverySlotCandidateReader.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Persistence/OccupancyProjectionRepository.cs
D  src/Services/FacilityService/SmartParking.FacilityService.Persistence/OperatorGateSlotRepository.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresParkingStructureRepository.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationSlotReader.cs
M  src/Services/FacilityService/SmartParking.FacilityService.Persistence/SlotEligibilitySql.cs
M  src/Services/OperationService/SmartParking.OperationService.API/Controllers/ParkingSessionsController.cs
D  src/Services/OperationService/SmartParking.OperationService.API/Controllers/ScanParkingLocationRequest.cs
M  src/Services/OperationService/SmartParking.OperationService.API/Controllers/WalkInGateActionRequest.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/ApplicationDependencyInjection.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Common/Interfaces/Persistence/IParkingSessionRepository.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Common/Interfaces/Persistence/ISlotAllocationRepository.cs
D  src/Services/OperationService/SmartParking.OperationService.Application/Common/Interfaces/Services/IOperatorGateSlotClaims.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/DTOs/ReservationGateDtos.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryCapacityBatchReader.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Discovery/IDiscoveryOwners.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationAvailabilityRepository.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationAvailabilityFacts.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/CheckInWalkInCommandHandler.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/GateDeparture.cs
D  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/GateSlotOccupancy.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/GateValidators.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/GateWriteHandlers.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/ReservationUseCases.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/ScanParkingSessionCommandHandler.cs
M  src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/SimulatePaidGateDepartureCommandHandler.cs
M  src/Services/OperationService/SmartParking.OperationService.Domain/StructureEditPolicy.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/DiscoveryOwners.cs
D  src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/ParkingGateSlotClient.cs
M  src/Services/OperationService/SmartParking.OperationService.Infrastructure/InfrastructureDependencyInjection.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ParkingSessionRepository.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationAvailabilityRepository.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/SlotAllocationRepository.cs
M  src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/StructureRepository.cs
M  tests/Services/SmartParking.FacilityService.Tests/CqrsAndSecurityVerificationTests.cs
M  tests/Services/SmartParking.FacilityService.Tests/DiscoverySlotCandidateTests.cs
A  tests/Services/SmartParking.FacilityService.Tests/FacilityDiscoveryFixture.cs
D  tests/Services/SmartParking.FacilityService.Tests/GateCommandFixture.cs
M  tests/Services/SmartParking.FacilityService.Tests/GateTestRepositories.cs
D  tests/Services/SmartParking.FacilityService.Tests/GateTestSlotLease.cs
D  tests/Services/SmartParking.FacilityService.Tests/OccupancyProjectionFixture.cs
D  tests/Services/SmartParking.FacilityService.Tests/OccupancyProjectionRepositoryTests.cs
M  tests/Services/SmartParking.FacilityService.Tests/OperationalLayoutReadPathTests.cs
M  tests/Services/SmartParking.FacilityService.Tests/PostgresStructureWorkflowTests.cs
M  tests/Services/SmartParking.FacilityService.Tests/PublishedSiteLocationTests.cs
M  tests/Services/SmartParking.FacilityService.Tests/ReservationGateUseCaseTests.cs
M  tests/Services/SmartParking.OperationService.Tests/CheckoutRealtimeTests.cs
M  tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacitySnapshotTests.cs
M  tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.CapacityConcurrency.cs
M  tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityTestHost.cs
A  tests/Services/SmartParking.OperationService.Tests/SimulatedParkingScanContractTests.cs
M  tests/Services/SmartParking.UserService.Tests/SearchTestCapacity.cs
M  tests/Services/SmartParking.UserService.Tests/StructureHttpContractTests.cs
```

## 12. AV24-R-F01 · Bound the guarded Facility read

The reviewed source is `aedc543aa479dbcf92b61b80f75e5b280c09f68a` on `feature/SPARK-272-operations-local-parking-simulation`, directly above the PR #126 merge `1ac464f673481237b4e76117d3bdb1bd15164939`. The worktree was clean at preflight.

Scan keeps the Facility structural read inside the vehicle and site guards so a coordinated structure edit cannot interleave with placement. That read now shares discovery's five-second deadline and links it to caller cancellation. The Facility client carries the token through response headers and body buffering. On expiry Scan returns HTTP 504 `DEPENDENCY_TIMEOUT`. Caller cancellation propagates. Both paths unwind before any placement, allocation or refresh write. Disposing the uncommitted EF transaction releases its transaction-scoped PostgreSQL advisory locks.

Focused verification used `dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-restore --filter FullyQualifiedName~BlockedFacilityReadDisposesScanTransactionWithoutPlacement`. Both cases passed. The stalled Facility case took five seconds and returned the timeout code. The caller-cancelled case propagated cancellation. Both verified plate-before-site ordering, transaction disposal, unchanged session location/version and reserved allocation, and zero save, refresh or commit calls. These are controlled handler tests. Live PostgreSQL lock release remains an integration check. The 80 earlier revision passes were retained without rerunning them.

## 13. Updated develop merge · 3 December 2026

**Status:** Working-tree conflict resolution complete. Manual staging, review and merge commit remain pending. Functional integration and demo readiness are [UNVERIFIED].

The active branch is feature/SPARK-272-operations-local-parking-simulation. HEAD, upstream and ORIG_HEAD are 610c9f4d1dbf9fefce2e3c1f17dc42a1d5cb8748. MERGE_HEAD, develop and locally cached origin/develop are e9b66203fd992f3d42c8ac2f74259e4209b43d08. The merge base is 27c29ecf7799735b8b328abe02e57e140d425bbe. PR #136 is an ancestor of the incoming tip. The previous merge is committed as b4cd7602a and its structural-contract and messaging follow-up is 610c9f4d1. The incoming first-parent change is PR #134, which brings frontend, checkout, appeals, support, notification and reporting changes. Preflight found 321 automatically staged paths, five content conflicts, one delete/modify conflict and zero unrelated local edits.

| Path | Resolution |
|---|---|
| compose.discovery.yml | Kept the DC-R1 deletion. The incoming entrypoint fix supported retired manual pricing bindings. |
| IParkingSessionRepository.cs | Preserved Scan uncertainty and vacancy methods alongside incoming session ID and account reads for appeals. |
| ParkingSessionRepository.cs | Preserved the Scan queries and incoming no-tracking appeal reads. |
| SimulatePaidGateDepartureCommandHandler.cs | Kept incoming fine settlement and post-cutoff refund handling. Preserved guarded Operations departure, allocation release, and a single refresh in the settlement transaction. Actual departure invalidates bookings, layout and capacity. Settlement without a new departure invalidates bookings. Removed the Facility release dependency and duplicate save and commit. |
| InfrastructureDependencyInjection.cs | Kept incoming Payment and User appeal adapters, appeal notifications and the Operations refresh worker. Removed the retired projection publisher call. |
| ReservationMessaging.cs | Kept required reservations, cancellation, deadlines, audit and durable outbox. Registered the incoming refund sync consumer and queue once, alongside the existing payment consumer and optional Facility layout relay. |

The automatically merged CheckInOut.tsx called a history setter removed by the prior merge. It now uses the existing session invalidation path when the parent does not supply a refresh callback. Incoming estimate review, monthly coverage, and cash/PayOS handling were retained. CheckoutRealtimeTests.cs checks that a paid departure requests layout and capacity refresh in the existing transaction. The bodyless Scan, its Facility producer and Operations candidate consumer, the canonical W/B engine, and the Facility operational layout reader have no source diff in this merge.

### Verification

- Historical evidence remains scoped to its original source. Sections 11 and 12 record 80 controlled Scan-related passes and two bounded-read cases. DC-R1 records 108 controlled passes and seven installed PostgreSQL skips. Relevant unchanged source was inspected without rerunning those checks. The prior checkout, realtime and frontend results do not qualify the new PR #134 paths.
- Frontend production build passed. The build still reports a large bundle and an ineffective dynamic import. The focused command node --test tests/frontend/driver-discovery.test.cjs passed all seven cases on the incoming exact-only UI contract. The focused command node --test tests/frontend/reservation-happy-path.test.cjs passed all twelve cases.
- Operations test-project and Payment persistence compilation passed. Standard VSTest aborted after a 90-second test-host connection timeout. A temporary in-process runner directly invoked the four selected test cases against the compiled assembly. Both paid-departure cases, the checkout cutoff and monthly coverage case, and the checkout preparation replay case passed. This provides focused in-memory evidence. The frontend checkout component test was not run because the local Vitest launcher is absent.
- Working-tree git diff --check passed. Git's complete staged check flags incoming Markdown hard breaks in the appeals contract and a blank line at EOF in useRevenueReport.ts. Searches found no remaining conflict markers in the affected code and no runtime references to the retired worker, remote slot claim/release, disabled reservation publisher, or legacy checkout refresh setter.
- The index retains all six unmerged paths. No Git history or installed environment changes were made.

### Integration handoff

**OPEN.** Owner-local structural edits still load without Operations commitments. Existing occupied/protected bays and races with Scan require a Lead decision and focused qualification. Preserve the committed Operations occupation during structural changes.

**OPEN.** The Operations public contract still emits exact, lower-bound and unknown results. PR #134's driver UI consumes the four-field exact-only presentation and shows lower-bound-only results as unknown. Coordinate consumer, chatbot and acceptance updates for the six-field feature contract. Qualify Payment's incoming JSONB-safe tariff projection with authenticated tenant scope and live Owner tariff revisions.

**OPEN.** In installed integration, prove browser check-in, Scan and both free and paid departure through the Operations outbox and SignalR layout/session refresh. Check checkout estimate versus final amount, cash, PayOS, monthly coverage, fines, appeal refund replay and out-of-order refund status delivery. Required rollout inputs include aligned Facility and Operations revisions, active CAR publications, signed owner credentials, schema and outbox upgrades reviewed separately, and RabbitMQ topology and permissions for the reservation, Facility, Payment and appeal events. Private availability remains gated.

**DEFERRED.** Full motorcycle availability, SPARK-402, AV-30.1, live readiness and performance qualification remain separate. Keep this session active for the next checkpoint. Review the working tree and manually stage and commit after resolving any release decisions.

[guide]: ../../../docs/06-research-and-reference/SmartParking-Availability-Calculation-Guide.md

[archive]: ../completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md
[observations]: ../completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md#a14-execution-and-observations
[cleanup]: ../completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md#isolated-instance-commands-and-cleanup
[architecture]: ../../../docs/02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md
[public]: ../../../docs/03-design/api/SPARK-272-parking-search.md
[private]: ../../../docs/03-design/api/SPARK-272-resource-availability.md
[decisions]: ../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md
