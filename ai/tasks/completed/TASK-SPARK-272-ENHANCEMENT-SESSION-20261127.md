# SPARK-272 enhancement session — 2026-11-27

## 2 December 2026 — Scoped closure and continuation

**Status: Completed.** The completed scope is the accepted Operations availability implementation through AV-E2d and the accepted AV-DOC.2a documentation foundation. SPARK-272 continues. Actual Facility integration, consumer acceptance, physical writer replacement, recovery, realtime, activation and manual acceptance each retain their own gates. The [active continuation](../active/TASK-SPARK-272-SESSION-20261202.md) identifies owners and the evidence each still owes.

| Lead decision | Evidence and disposition |
|---|---|
| A12 and A13 | A12 authorized the bounded AV-E2d.1 future CAR implementation. A13 accepted its controlled results. Independent source and assertion review at `b35575dbcbf4dc9ad535de9e29e1f37a376de512` satisfied the condition for A14. |
| A14 and A15 | A14 separately authorized isolated PostgreSQL qualification. Four distinct methods each passed once and covered five objectives, with zero failures, skips or repeats. A15 accepted those results and the two-file qualification closure. Independent publication review verified the package at `76995626db85bb5d00a5adbafbadf7da45cf95d0`. |
| DOC-A07 | The Lead accepted the published AV-DOC.2a architecture and contract foundation and its independent post-push review at `bc108483853e790d87de4cb26eeed1b51256158d`. |
| DOC-A08 and DOC-A09 | DOC-A08 authorized the scoped session disposition. The first pre-move check stopped before edits because the Facility–Operations contract used a live reference outside the nine-file scope. After independent verification, DOC-A09 authorized changing that single reference definition as the tenth file. AV-DOC.2b is submitted for independent review. |

The entries below preserve the status, commands and findings recorded at each historical checkpoint.

## 2 December 2026 — AV-DOC.2a architecture and contract foundation

**In Progress.** A15 accepted AV-E2d.2's four passing PostgreSQL methods, five objectives and two-file documentation closure. Independent publication review completed at `76995626db85bb5d00a5adbafbadf7da45cf95d0`. This supersedes the preparation-time status below. AV-DOC.1 was accepted subject to DOC-R01–DOC-R07. DOC-D01–DOC-D07 and DOC-A01–DOC-A06 authorize only the two foundation documents, seven routing/status edits and this active record for AV-DOC.2a.

**Foundation implemented in the working tree. Independent architecture review and explicit Technical Lead acceptance pending.** The feature branch, HEAD and upstream stayed at `76995626db85bb5d00a5adbafbadf7da45cf95d0`, zero ahead/behind. The directly queried published feature tip matched. Entry had no staged, unstaged or untracked changes.

| Action | Exact repository path | Work |
|---|---|---|
| Add | `docs/02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md` | 21-section canonical architecture, evidence and decision crosswalk |
| Add | `docs/03-design/api/SPARK-272-resource-availability.md` | Implemented private wire, synthetic examples, source references and joint integration checklist |
| Modify | `docs/02-architecture/architecture-decisions/README.md` | Architecture routing |
| Modify | `docs/05-project-management/decision-log/README.md` | v0.1–v0.11 historical revision index |
| Modify | `docs/05-project-management/handoffs/README.md` | Live architecture, wire and owner handoff routing |
| Modify | `docs/03-design/api/README.md` | Three read directions |
| Modify | `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md` | Dated successor and A15 notice above the original text |
| Modify | `docs/03-design/api/SPARK-272-parking-search.md` | Published feature versus demo and private/public time selection |
| Modify | `ai/architecture-reference.md` | Dated Conflict Register entry |
| Modify | `ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md` | Authorization, delivery inventory, results and handoff |

**Documentation verification.** V01/V02 checked the decision crosswalk, later approvals, scope and supersession against v0.11 §§1–9 and owner records. V03 checked the selected route, JWT, parser/validator, canonical reader and response writer; eight illustrative JSON blocks parsed, covering three request modes, four successes and an unavailable response. V04 compared public DTO, cursor and selection/freshness behavior at the historic demo and feature pins. V05/V06 compared the evidence ledger, five A14 objectives and owner/activation gates. These were static checks; no historical runtime test or example was executed.

V07 checked changed local links, reference definitions, heading targets, all historical version paths and the active session. V08 checked untouched annex bytes from heading through EOF (147,560, SHA-256 `7ef30ae8afa698589b5889926164f3b817757191318460573db745008a1d8dcf`) and embedded original body (147,052, SHA-256 `c3b9ad7ed4f7a707569c46e1b51de88e8912084320cabfb5e33ae6410056a1f6`) against the pre-edit bytes and standalone v0.7. V09/V10 checked the original session location, exact working-tree inventory, empty staging area, whitespace, and the two new Markdown files separately. Final scope is two untracked additions and eight unstaged modifications, zero moves/deletions, no extra artifacts or runtime changes.

**Next action:** independent review of these ten paths and explicit Lead disposition. AV-DOC.2b session archival/continuation, .2c existing project and owner-document alignment, and .2d teaching guide/final verification each need separate authorization. Preserve individually actionable AV-24, L03 and public selector work alongside blocked producer, trust, recovery, realtime and acceptance dependencies. During .2c correct BR-CAP-05 on admission versus actual placement and review BR-CAP-04 on accepted policy. Carry DOC-R05's linkage, interval, minimum-proof and forecast assumptions into the guide. The final demo checklist and technical-report guide were unavailable. No alternative path was assumed. No staging, publication, Jira action or feature activation occurred.


## 2 December 2026 — AV-E2d.2 targeted PostgreSQL qualification

**A14 qualification complete. Four distinct PostgreSQL cases executed once each and passed. Zero failed, skipped or repeated. Independent review and Technical Lead acceptance of .2 are pending.** A13 accepted .1 at its reported controlled level. The Lead published `b35575dbcbf4dc9ad535de9e29e1f37a376de512`. Independent review of its five production files, seven test files and two checkpoint records satisfied A14. The parent was `1b16fd9a9cb8ab7bb4b4611feff9e4a612f18706`.

The worktree at `C:/Github/smart-parking-system` entered clean on `feature/SPARK-272-driver-view-parking-information-and-availability`, 0 ahead and 0 behind its origin tracking ref. Only this session and the v0.11 checkpoint ledger were updated, both unstaged. The .1 controlled results, including the cross-owner occupied tail and empty reserved tail, remain at A13. The earlier .3c query, cancellation and performance measurements retain their original scope.

### A14 execution and observations

HTTP cases used OperationHost TestServer, an ephemeral signed Facility JWT, synthetic registered and authorized visible resources, the actual scoped DiscoveryCapacityBatchReader, EF/Npgsql and the canonical availability calculation. The seven future-mode SELECTs read the DB instant, structure state, structure holds, applicable policies, sessions, allocations and reservations. Referenced accepted policies added the eighth SELECT. Counts came from the scoped command observer. Writer setup, transaction control, direct selection probes and final evidence queries were outside the counts.

| Requirement / published method | Expected and observed result |
|---|---|
| PG-E2D-01 — PG_E2d_FutureAdmissionOwnersAndScope | Out-of-lookahead CONFIRMED and proven released CANCELLED phases each omitted the owner with the site excluded and selected its exact UUID with the site included. Both returned exact G/W 5/4. A foreign owner was excluded, with exact G=5 and unknown W. Live named representation and historical protection each returned 4/4. The own OCCUPIED tail at +5h returned 4/4, freed the original bay, and retained actual=true/projected=false on the assigned bay. |
| PG-E2D-02 — same method | Full and motorcycle-only views returned identical site totals in every phase. Narrowed responses contained exactly the authorized motorcycle row with calculation null. Both views used seven SELECTs for each of the five ordinary cases and eight for the one accepted-revision recovery case. |
| PG-E2D-03 — PG_E2d_FutureOwnerUnionSentinel | A single canonical reader call used seven SELECTs for three scopes at +2h. Under the 4h horizon the probe returned 2,049 rows including the admission-only owner and the reader returned unknown G/W. Under the 1h horizon it returned 2,048 rows excluding its admission-only owner, with exact 0/0. The healthy scope retained exact 1/1. A connection-local PostgreSQL temporary policy table supplied the two resolved horizons. |
| PG-E2D-04 — PG04_DatabaseClockForecastAndBufferedHalfOpenStay | Real current and both future HTTP reads returned exact 5/5 with inapplicable B. The visible motorcycle remained actually occupied. Its projected occupation changed from true at +3h59m to false at +4h01m. Full and narrow views agreed. Interval W was inapplicable, G=5 and B changed from 4 to 3 with a 15-minute commercial buffer. The fixture restored the original buffer. |
| PG-E2D-05 — PG04_ExclusiveForecastBoundaryOnOneDatabaseInstant | A persisted visit and resolved four-hour policy shared one read-only REPEATABLE READ snapshot. One PostgreSQL microsecond before, exactly at and one microsecond after the cutoff yielded exact G/W 0/0, 1/1 and 1/1. Actual occupation stayed true. This precision was measured at the fact-to-domain boundary. |

The HTTP fixture's local site was `71f65a04-13b1-4ee4-8ee6-f1c7584f8052`, its selected local owner `b2e057e5-a434-40cf-8c8b-85681c61ee00` and its excluded foreign owner `a225b935-3b97-4354-b082-cfea47eec02e`. A teardown diagnostic identified the two sentinel fixture site/owner pairs as `c005ce88-6bdc-4c5c-8394-d336fdb23bdc` / `ac31adcc-728f-457d-87c6-c77b86e53415` and `f88685cd-cba6-49e6-a2cc-560664a2099e` / `bfc238e1-37ff-4f7d-b336-31a7fa6df63e`. Each had 2,049 stored reservations. The test directly asserted inclusion and exclusion by owner UUID and measured the selected population separately. The teardown query did not label those UUID pairs by horizon.

### Isolated instance, commands and cleanup

The cached Linux image ID was `sha256:aa6cb33cf4c19c765cefcf48d96176258800870a9a1e930ad126200f9d825139`. The sandbox denied the Docker pipe. The permitted tag inspection initially reported the image missing. The engine inventory then listed the image and immutable-ID inspection verified it. Nothing was pulled. An initial preflight container `spark272-e2d2-2fd68f44b581` (`4bf3d36ab19b540a0ca84e6c5c0620979b48be9310548306dc6050818038c1ea`) stopped before schema initialization or test execution because the wrapper expected an entry in Docker's Mounts array. It was removed and both inventories matched. The successful preflight checked HostConfig.Tmpfs and the live kernel mount table.

| Successful run | Observed value |
|---|---|
| Container / label | `spark272-e2d2-97969526a997` / `spark272.e2d2=97969526a997` |
| Container ID | `ec176932707ef8bf321e44c9ce2e173c69799451c33cab4a82433b26b5df89c6` |
| Database / cluster ID | `spark272_3c_97969526a997` / `7714383808550236201` |
| Server / binding | PostgreSQL 16.15 / `127.0.0.1:51602` to container port 5432 |
| Data directory / live mount | `/var/lib/postgresql/data` / tmpfs, verified before schema initialization |
| Assembly / testhost | `1.0.0+b35575dbcbf4dc9ad535de9e29e1f37a376de512` / .NET 10.0.12, xUnit VSTest adapter 3.1.4 |

The previous test assembly carried the parent commit ID. The bounded build succeeded with zero errors, nine NU1900 audit-metadata warnings and two existing CS9107 warnings. Schema initialization emitted four existing-column notices and the seed completed. The fixture independently matched the loopback host, nonce database and cluster identifier before its synthetic writes. In the commands below, the shell held the generated password and test connection settings only in the qualification process.

```powershell
dotnet build tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-restore --nologo -m:1 -p:UseSharedCompilation=false
docker --context desktop-linux ps -a --no-trunc --format '{{.ID}} {{.Names}} {{.State}} {{.Ports}}'
docker --context desktop-linux volume ls -q
docker --context desktop-linux image inspect $img --format '{{.Id}}'
docker --context desktop-linux run -d --pull=never --name $pgName --label "spark272.e2d2=$nonce" --tmpfs /var/lib/postgresql/data -p '127.0.0.1::5432' -e "POSTGRES_DB=$pgDb" -e POSTGRES_PASSWORD $img
$ci=(docker --context desktop-linux inspect $runId | ConvertFrom-Json)
docker --context desktop-linux exec $runId cat /proc/self/mountinfo
docker --context desktop-linux exec $runId pg_isready -q -h 127.0.0.1 -U postgres -d $pgDb
docker --context desktop-linux exec $runId psql -XAtq -U postgres -d $pgDb -c "select current_database(),system_identifier,current_setting('server_version'),current_setting('data_directory') from pg_control_system()"
foreach ($file in @('scripts/database/microservices/03b-reservation-operations-service-db.sql','scripts/database/seeds/03b-reservation-policy-defaults.sql')) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath $file | docker --context desktop-linux exec -i $runId psql -Xq -v ON_ERROR_STOP=1 -U postgres -d $pgDb
}
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --no-restore --nologo --filter 'FullyQualifiedName~PG_E2d_|FullyQualifiedName~PG04_DatabaseClockForecastAndBufferedHalfOpenStay|FullyQualifiedName~PG04_ExclusiveForecastBoundaryOnOneDatabaseInstant' --logger 'console;verbosity=normal'
docker --context desktop-linux exec $runId psql -XAtq -v ON_ERROR_STOP=1 -U postgres -d $pgDb -c "select concat_ws('|','DISPOSAL',count(*),count(*) filter(where xact_start is not null),(select count(*) from pg_class where relpersistence='t' and relname='operational_policies')) from pg_stat_activity where datname=current_database() and pid<>pg_backend_pid() and backend_type='client backend'"
docker --context desktop-linux rm -f $runId
git diff --check
```

The fixture disposed its HTTP client, host, writer context, pools and signing key. Before removal, the DB probe found zero other client backends, zero open client transactions and zero temporary policy relations. The wrapper rechecked the created container ID, name and nonce label before removal. Entry/exit comparisons of every container ID/name/state/port, volume name and matching temporary PEM filename found zero differences. Both attempts ended with 27 pre-existing containers, 47 pre-existing volumes and zero fixture PEM files. Process-local connection, cluster-ID and password variables were cleared. No broker or installed stack started.

The historical v0.7 annex retained its 147,560 bytes and SHA-256 `7ef30ae8afa698589b5889926164f3b817757191318460573db745008a1d8dcf`. Public future selection, actual Facility policy publication/signing, writer authority, performance and activation retain their separate evidence and approval gates.

## 1 December 2026 — AV-E2d.1 projected CAR point headroom

**A12 controlled implementation complete. Independent architecture review and Technical Lead acceptance are pending.** A11 accepted AV-E2b.3c. Independent post-push review of the qualification source and assertions closed at `1b16fd9a9cb8ab7bb4b4611feff9e4a612f18706`, parent `9b309ef7ea33065b4715df0cb0a337ba000d3291`. The earlier A10 status below records the original handoff. Its 13 PostgreSQL passes over 16 executions, six current-mode SELECTs, 96 successful measurements, 282.66 ms maximum latency and 701,045-byte maximum remain evidence for .3c. The 704,701-byte controlled maximum belongs to .3b. No historical qualification suite was repeated.

The worktree was clean at entry in `C:/Github/smart-parking-system` on `feature/SPARK-272-driver-view-parking-information-and-availability`. Local HEAD and its origin tracking ref matched the published baseline, 0 ahead and 0 behind. The working changes are entirely unstaged. The Facility handoff is part of the baseline. Before and after the v0.11 checkpoint update, its historical v0.7 annex was 147,560 bytes with SHA-256 `7ef30ae8afa698589b5889926164f3b817757191318460573db745008a1d8dcf`.

### Canonical and private behavior

The existing point calculation computes signed `Wp(t) = G(t) - Rp(t) - Up(t)`. Actual visits remain available for occupation and assignment identity. One recovery unit can be owed per effective ordinary bay with an independent projected occupant and another owner's applicable protection. A corroborated occupied assignment can sustain that obligation through its finite tail. An empty reserved allocation supplies no physical witness. An unlocated entrant consumes one projected unit unless a distinct applicable ordinary entitlement already represents it. Temporal claims and allocation tails have their own half-open lifetimes.

Current CAR always includes ordinary demand. For a future CAR point, Domain and the scoped reader both use the resolved, saturating `ProjectionHorizon()` and strict `target < cutoff`. Valid zero expires at equality. Missing or negative duration permits possible demand. Reevaluation rolls the horizon. After known expiry only admission-specific incompleteness becomes immaterial. The operational-family coverage checks remain in force. The new selector binds a requested-site UUID array to `scope.site = ANY(@admission_owner_sites)`. SQL still correlates the tenant, site and reservation ID of an open unlocated CAR or applicable allocation. The temporal, allocation-owner and admission-owner branches share one reservation SELECT with one 2,049-row sentinel per requested pair.

Private point W supports signed exact/minimum and unknown. Either point mode degrades for missing exact W. Interval W is inapplicable. Inconsistent applicability fails closed. The precedence is TARGET_ELAPSED, CALCULATION_UNKNOWN, REGISTERED_INCOMPLETE, VISIBLE_INCOMPLETE, PARTIAL_EVIDENCE. Public future selection, public activation and Facility integration retain separate gates.

### A12 inventory and proposed manual staging

All 14 paths are modifications to existing files. Five production files own the canonical point accounting, scope selection and private writer. Seven test files cover Domain, provider binding, controlled HTTP and compiled PostgreSQL fixtures. The remaining two are checkpoint records.

```text
ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md
docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md
src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityResponseWriter.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs
src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs
src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryFactBatchQuery.cs
tests/Services/SmartParking.OperationService.Tests/CertifiedAvailabilityProofTests.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityBatchTests.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityVerificationTests.cs
tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityContractTests.cs
tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityPostgresTests.cs
tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityTestHost.cs
```

### Controlled acceptance

The following expected results matched the final controlled executions. PostgreSQL provider command text and parameters were inspected without opening a database connection.

| Requirement | Controlled fixture and independently expected result | Method |
|---|---|---|
| V01 | Five empty bays give exact G=W=5 and inapplicable B, including with missing immaterial V. | AvE2dProjectedAdmissionsAndProtection, AvE2dBoundsAcrossLegalCompletions |
| V02 | One open unlocated CAR gives G=5 throughout and W=4/5/5 before/at/after expiry. | AvE2dProjectedAdmissionsAndProtection |
| V03 | A CAR or motorcycle physically on a CAR bay gives G=W=4 before expiry and 5 afterwards. Actual remains true. | AvE2dProjectedAdmissionsAndProtection |
| V04 | Independent occupant plus protection gives W=3 then 4. An empty reserved bay creates no recovery. A corroborated occupied tail can still displace a different protected owner. | AvE2dProjectedAdmissionsAndProtection, AvE2dLinkedOwnersAndFiniteAssignments |
| V05 | Represented entrant G=W=4. Out-of-window or released owner G=5/W=4. Missing material owner yields unknown. | AvE2dLinkedOwnersAndFiniteAssignments, AvE2dProjectionBoundaryAndRollingEvaluation |
| V06 | Before protection, at its start and at booking start W=4/3/4. Successive protection consumes one recovery unit. Accepted claim end, allocation end and hold expiry are exclusive. Matching and mismatched scans distinguish effective and disputed tails. | AvE2dLinkedOwnersAndFiniteAssignments, OccupiedAllocationTailMustAgreeWithItsOpenSessionIdentity, PositiveHoldAtDecisionTimeBlocksOnlyCommercialOverlapUntilExactDeadline |
| V07 | One occupied protected bay and four more independent admissions give exact W and minimum −1. Private JSON retains the sign. | AvE2dProjectedAdmissionsAndProtection, AvE2dPrivatePointQualitiesAndVisibility |
| V08 | Missing/negative duration gives minimum 4 for one unlocated entrant and exact 5 with empty facts. Uncertified material families yield unknown. Named commercial and actual physical facts survive independent evidence loss. | AvE2dBoundsAcrossLegalCompletions, AvE2dProjectionBoundaryAndRollingEvaluation |
| V09 | Missing eligibility gives minima −1 or 0. Missing protection on an occupied bay gives minimum 3. Missing V with independent admission gives minimum 4. Known correlation yields exact 4. Duplicate identity gives unknown. Incomplete stock preserves the certified minimum. | AvE2dBoundsAcrossLegalCompletions |
| V10 | V=0 gives current G=W=0 and explicit future G=W=1 at the same instant. Rolling evaluation can restore projected occupation. Elapsed selection retains unknown applicable measures. | PurposeSurvivesEqualityAndElapsedSelection, AvE2dProjectionBoundaryAndRollingEvaluation |
| V11 | Fixed registered stock across absent, complete, partial, empty and motorcycle-only views. Restricted/backup facts survive, actual true/projected false after expiry. Private serialization returns only authorized rows and visible-only calculation null. | AvE2dExpiredOccupationAcrossVisiblePopulations, VisibleOccupationFollowsAuthorizedViewAcrossModes, VisibleCarModelPreservesOrdinaryRowsAndSiteTotals, AvE2dPrivatePointQualitiesAndVisibility |
| V12 | Signed current W, interval B, original-stay maintenance, commercial buffer, hold deadline, real-location guard, claimant exclusion, category quota, cross-category conflict and public nonnegative projection. | Guarded and public filters below, CurrentWalkInHeadroomTracksActualVisitAndAcceptedEntitlement, ModeBindingAndMeasuresUseOneReaderCall |
| R01 | Orphan admission before cutoff yields unknown. At expiry W=5 absent surviving obligations. A disputed active pin still prevents exact W. Incomplete visits/reservations/allocations retain their operational coverage requirements. | AvE2dProjectionBoundaryAndRollingEvaluation, AvE2dBoundsAcrossLegalCompletions |
| R02 | Shared selector includes current, possibly surviving or pre-cutoff future CAR sites. It excludes expired, interval and non-CAR sites. Tests cover zero, negative, null, strict equality, saturation and mixed-site UUID array binding. | AvE2dProjectionBoundaryAndRollingEvaluation, ProviderBindsExactPairsAndBoundedFactFamiliesWithoutOpeningConnection |
| R03 | Missing V with an unlocated entrant yields exact G=5 and minimum W=4. Empty facts yield exact 5 and a represented entrant yields exact 4. Signed exact/minimum, zero minimum and unknown remain distinct. | AvE2dBoundsAcrossLegalCompletions, AvE2dLinkedOwnersAndFiniteAssignments, AvE2dProjectedAdmissionsAndProtection |
| R04 | Exact negative W yields evaluated. Minimum or unknown W yields degraded/PARTIAL_EVIDENCE. Registered/visible reasons retain priority. Inapplicable W on a CAR point fails closed with 503. | AvE2dPrivatePointQualitiesAndVisibility, ModeBindingAndMeasuresUseOneReaderCall |

For a certified minimum the trusted resource rows establish G ≥ g. Distinct affected bays, bounded disputed entitlements and possibly independent admissions supply upper bounds r and u on recovery and admission deductions. Thus W ≥ g − r − u. In the missing-duration unlocated fixture the only completions are 4 and 5. Missing protection on the independently occupied bay gives 3 or 4. An uncertain ordinary bay with one admission gives −1 or 0, and without an admission gives 0 or 1. Extra unobserved stock can increase the certified stock minimum. An uncertified material operational family, including sentinel overflow, supplies no exhaustive owner prefix.

### Executed verification

```powershell
dotnet build tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-restore --nologo -m:1 -p:UseSharedCompilation=false
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --no-restore --nologo --filter 'FullyQualifiedName~AvE2d|FullyQualifiedName~PurposeSurvivesEqualityAndElapsedSelection|FullyQualifiedName~CurrentWalkInHeadroomTracksActualVisitAndAcceptedEntitlement|FullyQualifiedName~VisibleOccupationFollowsAuthorizedViewAcrossModes|FullyQualifiedName~VisibleCarModelPreservesOrdinaryRowsAndSiteTotals|FullyQualifiedName~ProviderBindsExactPairsAndBoundedFactFamiliesWithoutOpeningConnection|FullyQualifiedName~ModeBindingAndMeasuresUseOneReaderCall' --logger 'console;verbosity=normal'
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --no-restore --nologo --filter 'FullyQualifiedName~UnlocatedLinkedEntrantUsesItsEffectiveEntitlementOnce|FullyQualifiedName~SuccessiveEntitlementsOnOccupiedBayUseOneRecoveryUnit|FullyQualifiedName~MaintenanceUsesOriginalStayAndCommercialBufferEndsExclusively|FullyQualifiedName~PositiveHoldAtDecisionTimeBlocksOnlyCommercialOverlapUntilExactDeadline|FullyQualifiedName~OccupiedAllocationTailMustAgreeWithItsOpenSessionIdentity|FullyQualifiedName~VisibleOccupationForecastLeavesPhysicalGuardOnTheRecordedLocation|FullyQualifiedName~AdmissionKeepsClaimantExclusionAndRejectionOrder|FullyQualifiedName~CategoryQuotaIgnoresOtherCategoriesButPhysicalResourceConflictStillApplies' --logger 'console;verbosity=normal'
dotnet test tests/Services/SmartParking.UserService.Tests/SmartParking.UserService.Tests.csproj --no-restore --nologo -m:1 -p:UseSharedCompilation=false --filter 'FullyQualifiedName~SignedDeficitRemainsKnownZeroForPublicDiscovery|FullyQualifiedName~ProjectsCanonicalMeasureAndFiltersConfirmedCapacity' --logger 'console;verbosity=normal'
git diff --check
```

Three bounded Operations builds succeeded as the fixtures and final allocation-tail control were incorporated. The final build reported zero errors, nine NU1900 warnings about unavailable NuGet audit metadata and two existing CS9107 warnings. The first sandboxed launch of each of the three test filters timed out connecting VSTest to its local testhost before case discovery. The scoped retries used the same commands with local testhost access.

| Filter | Final selected/executed/passed | New / existing | Earlier case executions |
|---|---:|---:|---:|
| Projected W, reader, private and affected comparisons | 30/30/30 | 13 / 17 | 30 passed |
| Guarded and shared current/interval decisions | 14/14/14 | 0 / 14 | 14 passed |
| UserService current/interval projection | 12/12/12 | 0 / 12 | 0 |
| A12 total | 56/56/56 | 13 / 43 | 44 passed |

All 100 case executions passed. Zero failed assertions, skipped cases or unresolved testhost failures. The 44 repeated Operations executions verified the final occupied-assignment change and its cross-owner and empty-reservation controls. The three sandbox launch failures executed zero cases. The historical case counts above use their original scopes.

### Prepared AV-E2d.2 qualification

After fresh Lead authorization only, use the .3c isolation conventions below, a new nonce-named loopback-only disposable PostgreSQL 16 instance on tmpfs, the Operations schema and explicit policy seed, and verified process-local database name and cluster identifier. The existing fixture checks `SMARTPARK_QUOTE_TEST_DB` and `SMARTPARK_3C_SYSTEM_ID`.

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --no-restore --nologo --filter 'FullyQualifiedName~PG_E2d_|FullyQualifiedName~PG04_DatabaseClockForecastAndBufferedHalfOpenStay|FullyQualifiedName~PG04_ExclusiveForecastBoundaryOnOneDatabaseInstant' --logger 'console;verbosity=normal'
```

The two new methods prepare real selection of out-of-lookahead, released and foreign owners, named representation, an occupied tail, view independence, the conditional history read, and mixed 4-hour/1-hour sites with 2,048 versus 2,049 reservation rows and an independent healthy site. The two PG04 methods now assert complete future W=5 and 0/1/1 at the exclusive forecast boundary. Seven future SELECTs (eight when the fixture needs revision recovery), actual owner selection, site-local overflow and those revised PG04 results await isolated execution. A12 ran no PostgreSQL cases or infrastructure. Public future-point selection, actual Facility use, installed-service qualification and activation await separate approvals. The December 4 demo remains on PR #122 at the exact-only/v2 baseline.

## 1 December 2026 — AV-E2b.3c isolated PostgreSQL qualification

**Complete within A10. Independent review and Technical Lead acceptance of .3c are pending.** A09 accepted the controlled .3b transport. The Lead committed and published `9b309ef7ea33065b4715df0cb0a337ba000d3291`. Independent post-push source and assertion review satisfied the A10 review condition. These decisions supersede the earlier .3b status below. The December 4 demo stays at PR #122 exact-only/v2.

**Repository and inventory.** Entry and exit were at that full HEAD on `feature/SPARK-272-driver-view-parking-information-and-availability` in `C:/Github/smart-parking-system`, tracking the same branch on origin, 0 ahead and 0 behind the local tracking ref. Index empty. The only entry difference was the untracked `docs/05-project-management/handoffs/SmartParking-Facility-Technical-Lead-Handoff-v1.0-20261201.md`. It remains outside the package. A10 adds [ResourceAvailabilityPostgresTests.cs](../../../tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityPostgresTests.cs) and modifies this session and the [v0.11 decision ledger](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md). Zero production changes or deletions. No earlier suite ran. Retain .2a's 76 controlled cases, one C02 PostgreSQL pass and 18 repeat captures, .3a's 39 controlled passes, and .3b's 29 distinct final passes over 30 executions. The .3b synthetic maximum remains 704,701 bytes.

### Infrastructure and execution

Two successive disposable PostgreSQL 16.15 instances used the locally cached `postgres:16-alpine` image `sha256:aa6cb33cf4c19c765cefcf48d96176258800870a9a1e930ad126200f9d825139`. Docker Desktop Linux engine 29.6.1, x86_64, 16 CPUs, 16,120,885,248 bytes engine memory. Windows x64 TestServer, Debug build, SDK 10.0.401, runtime 10.0.12, xUnit adapter 3.1.4. Each run used tmpfs at `/var/lib/postgresql/data`, one Docker-assigned loopback port, an in-memory random password and synthetic rows. No stack, RabbitMQ, shared database or installed application was started.

| Run | Container name / database | Container ID | System identifier | Host port |
|---|---|---|---|---:|
| Initial matrix | spark272-3c-47019cc383cf / spark272_3c_47019cc383cf | 774daa8803c43fd9395aea6f66019aab8d6c1d7bad4b9afa921cd32171c0cd67 | 7714360473621999651 | 61570 |
| Targeted follow-up | spark272-3c-21daa827d455 / spark272_3c_21daa827d455 | f103786776e326c7ec4ceef534e7d7cb0205ec57fecf38a26b6e14ab8440ae09 | 7714361346941087779 | 60386 |

The wrapper captured container IDs/names/states/ports and volume names before each start. It verified the returned ID, nonce label, image, running state, data tmpfs and loopback mapping, waited for TCP readiness, and verified the database, cluster identifier, version and data directory before initialization. The test process independently matched the loopback database name and `pg_control_system()` identifier before writing any fixture rows.

```powershell
docker --context desktop-linux ps -a --no-trunc --format '{{.ID}} {{.Names}} {{.State}} {{.Ports}}'
docker --context desktop-linux volume ls -q
docker --context desktop-linux run -d --pull=never --name $pgName --label "spark272.3c=$nonce" --tmpfs /var/lib/postgresql/data -p '127.0.0.1::5432' -e "POSTGRES_DB=$pgDb" -e POSTGRES_PASSWORD $imageId
$info = docker --context desktop-linux inspect $runId | ConvertFrom-Json
docker --context desktop-linux exec $runId pg_isready -q -h 127.0.0.1 -U postgres -d $pgDb
docker --context desktop-linux exec $runId psql -XAtq -U postgres -d $pgDb -c "select current_database(),system_identifier,current_setting('server_version'),current_setting('data_directory') from pg_control_system()"
foreach ($file in @('scripts/database/microservices/03b-reservation-operations-service-db.sql','scripts/database/seeds/03b-reservation-policy-defaults.sql')) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath $file | docker --context desktop-linux exec -i $runId psql -Xq -v ON_ERROR_STOP=1 -U postgres -d $pgDb
}
```

`$nonce` is a fresh 12-digit hexadecimal suffix. Set the process-local `SMARTPARK_QUOTE_TEST_DB` to the verified loopback instance and `SMARTPARK_3C_SYSTEM_ID` to its observed system identifier. The fixture fails closed on a mismatched target. Schema initialization used the two existing scripts. Their four already-existing-column notices in each run were informational.

```powershell
dotnet build tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1 -p:UseSharedCompilation=false
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter 'FullyQualifiedName~ResourceAvailabilityPostgresTests' --logger 'console;verbosity=detailed'
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter 'FullyQualifiedName~ResourceAvailabilityPostgresTests.PG07_Bounded|FullyQualifiedName~ResourceAvailabilityPostgresTests.PG04_Exclusive|FullyQualifiedName~ResourceAvailabilityPostgresTests.PG10_Representative' --logger 'console;verbosity=detailed'
git diff --check
```

First build stopped with two fixture CS0229 errors (ambiguous Version), nine NU1900 warnings and two existing CS9107 warnings. Qualifying the test host constant resolved both errors. The next two builds each succeeded with nine NU1900 warnings and zero errors. NU1900 concerns unavailable vulnerability metadata. The sandbox initially denied Docker pipe access. The permitted Docker execution succeeded. Both testhosts discovered and ran all selected cases with zero skips or testhost failures.

| Run | Selected / executed | Passed | Failed | Repeat accounting |
|---|---:|---:|---:|---|
| Initial | 11 / 11 | 10 | 1 | Allocation overflow returned null for commercial commitment at the original bay. The fixture expected true. AV-11 requires allocation coverage to prove the effective bay. |
| Follow-up | 5 / 5 | 5 | 0 | Three bounded-family repeats added direct materialized-row counts above the sentinel. Two new cases cover exact horizon equality and the populated performance profile. |
| Final disposition | 13 distinct | 13 | 0 unresolved | 16 executions, 15 passing executions and one preserved first-attempt assertion failure. |

### PG01–PG10 outcomes

Only the qualification TestServer enabled the exact private POST. An ephemeral RSA-2048 signer supplied an RS256 Facility service JWT bound to the test tenant/site. The host used production authentication, MediatR, `ReadResourceAvailabilityHandler`, the registered scoped `DiscoveryCapacityBatchReader`, EF/Npgsql and the canonical `DiscoveryCapacitySnapshot` / `ReservationAvailabilityFacts.Calculate` path. The harness asserted the concrete reader type and added a scoped `DiscoveryBatchCommandObserver` to its DbContext. The request builder supplied synthetic registered and authorized visible membership. The test suite did not start the controlled HTTP host or replace the reader. No actual Facility signer, Operator assignment or 3D composition was exercised.

| Requirement | Level and observed evidence | Result |
|---|---|---|
| PG01 | Authenticated TestServer POST reached PostgreSQL. Four occupation/departure HTTP reads each executed six SELECTs. | Pass |
| PG02 | Direct registered reader, identical five CAR resources and one persisted located visit. No visible inventory, then visible sizes 0, 1, 64, 2,048. Distinct union 5, 5, 5, 64, 2,048. Six SELECTs in every case, five calculations, exact G=W=4 throughout. Observations 0, 0, 1, 64, 2,048. | Pass |
| PG03 | Five ordinary CARs plus one visible-only occupied motorcycle. HTTP returned five calculations, G=W=5 and inapplicable B. Motorcycle-only response retained 5/5, one true/true observation, null calculation and no hidden CAR IDs. Persisted RecordDeparture changed it to false/false. A motorcycle occupying an ordinary CAR bay and occupied restricted and backup CAR bays yielded three blocked resources and G=2. | Pass |
| PG04 | Actual HTTP full and motorcycle-only views agreed across current, future point and interval. Current G/W=5/5. Future G=5, W unknown, motorcycle actual true and projection true/false on opposite sides of the four-hour horizon. Interval G=5, W inapplicable. With three bookings, overlap inside the requested stay gave B=4 at zero buffer. A 15-minute Operations buffer included the booking at original end, excluded the one at end+15, and gave B=3. The platform fixture value was restored. A separate real PostgreSQL fact-to-domain case anchored its target to one read-only snapshot DB timestamp and persisted policy. At −1 µs, equality and +1 µs, actual occupation stayed true, target occupation was true/false/false and G was 0/1/1. | Pass |
| PG05 | Wrong tenant/same site and same tenant/wrong site each had booked, pinned, located and unlocated-admission facts. Three narrow authorized views retained G=W=5, false occupation/commitment/allocation and only the selected ID. Conflicting persisted site ownership degraded to unknown and empty rows. Either signed/body scope mismatch returned 403 before SQL. | Pass |
| PG06 | Session-command interceptor queried the live transaction settings (repeatable read/on) and awaited a separate writer's atomic departure from bay 1 and active booking on bay 2. The in-flight HTTP read returned occupied/uncommitted, the next returned vacant/committed. Both gave G=4. This distinguishes incompatible mixed snapshots that an aggregate-only assertion could miss. | Pass |
| PG07 | Separate visits, bookings and allocations fixtures. At 2,048 applicable rows, G=3. With 2,055 persisted in that family, real bounded SQL materialized 2,049, and G/W became unknown with null values. Visits overflow withheld occupation and preserved an independent commercial blocker. Booking and allocation overflow retained independent occupation. Allocation overflow withheld effective-bay commitment. Separately, a single uncertain named claim retained a certified G minimum of 4 out of 5 with null exact. | Pass |
| PG08 | Isolated ACCESS EXCLUSIVE lock, with matching backend PID, query and lock wait confirmed by pg_stat_activity. The real private deadline produced 504 DEPENDENCY_TIMEOUT. A separately canceled client received cancellation. Each blocked query disappeared while the lock remained held. A second wave reached 16 real blocked SQL reads, the seventeenth got 429, and all 16 completed with 200 on rollback. Subsequent W=5 and zero open fixture transactions. | Pass |
| PG09 | Actual UTF-8 JSON body measurements below. At 2,048 registered and visible CARs, 2,048 calculations and observations, the real response was 701,045 bytes under the 786,432 cap. Historical synthetic maximum 704,701 bytes remains separate. | Pass |
| PG10 | Four current-read fixture profiles, sequential and concurrency four, 96 measured requests plus four warm-ups. Six SELECTs in every measured request, zero timeout/overload, zero open fixture transactions. | Pass |

The observer counts async EF reader executions. For these completed current reads they were the database timestamp, site state, structure holds, sessions, allocations and bookings. The last three retrieve operational fact families. Setup, identity probes, BEGIN, SET TRANSACTION READ ONLY, COMMIT/ROLLBACK and cleanup were outside the count. The single reader invocation and one calculation per scope are established by the handler/reader call path and the measured command sequence. The observer does not instrument domain method calls.

### Database-backed payload and latency

Each row below contains 12 measured requests. Four concurrent requests were issued in each of three waves. Sequential rows used 12 single requests. Registered, visible, union, calculation-row and observation-row counts all equal the stock column. Sparse profiles had two open sessions (one located, one unlocated admission), one current reservation and zero allocations. The populated 256-bay site had 32 located sessions, eight unlocated admissions, 24 current reservations and eight linked allocations. Its G/W were 200/192. Each profile used one separate HTTP 200 warm-up: 113.31, 34.93, 81.15 and 153.78 ms for sparse 5, 256, 2,048 and populated 256 respectively.

| Stock / facts | Concurrent | Input bytes | Output bytes | Median ms | p95 ms | Max ms | Process allocated bytes / 12 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 5 sparse | 1 | 1,602–1,603 | 2,327 | 24.47 | 31.80 | 31.80 | 14,080,000 |
| 5 sparse | 4 | 1,602–1,603 | 2,327 | 32.84 | 93.36 | 93.36 | 14,307,848 |
| 256 sparse | 1 | 59,081–59,082 | 88,177 | 26.24 | 51.97 | 51.97 | 30,024,712 |
| 256 sparse | 4 | 59,081–59,082 | 88,177 | 36.31 | 51.08 | 51.08 | 30,015,768 |
| 2,048 sparse | 1 | 469,450 | 701,045 | 63.37 | 282.66 | 282.66 | 151,842,816 |
| 2,048 sparse | 4 | 469,448–469,450 | 701,045 | 104.12 | 201.87 | 201.87 | 150,038,816 |
| 256 populated | 1 | 59,081–59,082 | 88,002 | 32.68 | 44.88 | 44.88 | 32,581,776 |
| 256 populated | 4 | 59,081–59,082 | 88,002 | 38.75 | 78.60 | 78.60 | 32,783,144 |

Latency covers TestServer SendAsync through reading the response bytes, after request construction/signing. It includes transport handling, real DB work and response serialization. Median averages the middle two samples. Nearest-rank p95 equals the largest of 12. Allocation deltas include the test client, request construction, response buffers, host and managed DB provider. They do not establish server-only allocations, peak or retained memory. The sample covers this isolated environment and these fact densities. Production SLA, combined worst-case populations and real Facility network latency remain unqualified.

### Cleanup and disposition

Each run disposed host, client, EF contexts, locks/transactions, RSA signer and the test-specific connection pools. Before removal, each instance reported zero remaining clients other than the verification connection. The wrapper restored its three process-local variables and removed only its captured container ID. All 27 pre-existing container identities/states/ports and all 47 volume names matched the entry inventories after both runs. The temp key inventory returned to zero. The setup created no persistent volume.

```powershell
docker --context desktop-linux exec $runId psql -XAtq -U postgres -d $pgDb -c "select count(*) from pg_stat_activity where datname=current_database() and pid<>pg_backend_pid()"
docker --context desktop-linux rm -f -v $runId
```

No mandatory .3c case remains open at the levels stated above. Submit these three files for independent review and Technical Lead acceptance. Facility trust/assignment/integration (.4), D08, AV-24, AV-30.1, future W (AV-E2d), public producer/consumer activation and deployment retain separate gates. Architecture version remains v0.11. Historical annex from its heading through EOF: 147,560 bytes, SHA-256 `7ef30ae8afa698589b5889926164f3b817757191318460573db745008a1d8dcf`.


## 1 December 2026 — AV-E2b.3b private Operations transport

**Status.** AV-E2b.3b is complete in the local worktree for Technical Lead review. A08 accepted AV-E2b.3a. The published feature commit `628fc47fe2535154bf6f9e5cca9893e700ee894f` (parent `847ccadc3699d06f491ed816456bac96a6daf69a`) received independent source and test-assertion review. Its 39 controlled passes and the earlier .2a evidence retain their recorded verification levels. The December 4 public demo uses PR #122 exact-only/v2. See the [v0.11 decision and verification ledger](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md).

**Worktree.** The feature branch and upstream matched at 628fc47f, ahead/behind 0/0, with an empty index and clean worktree at original entry. At interruption the worktree contained the eleven production changes and two new test files. The initial API build had failed with CS0118/CS1503 in the response writer, and the domain-type qualification was already in place. No .3b test had completed. Continuation added the contract tests, completed the host fixture, corrected query-suffixed alias handling and updated these two records. The final inventory is twelve additions and four modifications with zero deletions. All changes are unstaged.

| Directory or project | Change |
|---|---|
| Operations API / ResourceAvailability | Add `ResourceAvailabilityEndpoint.cs`, `ResourceAvailabilityGuard.cs`, `ResourceAvailabilityOptions.cs`, `ResourceAvailabilityRequestReader.cs` and `ResourceAvailabilityResponseWriter.cs`. |
| Operations API / Authentication | Add `FacilityDiscoveryAuthentication.cs`. |
| Operations Application / Discovery | Add `ReadResourceAvailability.cs`, `ReadResourceAvailabilityValidator.cs` and `ReadResourceAvailabilityHandler.cs`. |
| Operations API | Modify `OperationHost.cs` and `Middleware/InternalServiceKeyMiddleware.cs`. |
| tests/Services/SmartParking.OperationService.Tests/ResourceAvailability | Add `ResourceAvailabilityHttpTests.cs`, `ResourceAvailabilityContractTests.cs` and `ResourceAvailabilityTestHost.cs`. |
| Checkpoint records | Modify this session and the linked v0.11 decision record above its historical annex. |

**Transport.** The host records entry time, selects the endpoint, applies CORS, ApiErrors and existing admission controls, then runs the private guard, legacy key middleware, default authentication and named authorization. Only the selected, exact `POST /internal/discovery/v1/resource-availability:read` receives Facility bearer forwarding and the private legacy-key exception. The scheme `FacilityDiscoveryService` verifies RS256, a public RSA key of at least 2,048 bits, Facility issuer/subject/sender, a single Operations audience, issuance and expiry, and signed tenant/site. The `FacilityResourceAvailabilityRead` policy requires `discovery:resource-availability:read`. Scope must match the body before retrieval. The verifier bounds issued token lifetime to 60 seconds with five seconds of clock skew. Production signer/TTL qualification, rotation and trust distribution require Facility integration.

**Configuration.** All four keys use the prefix `Discovery:ResourceAvailability:`. `Enabled` defaults to false. `FacilityPublicKeyPath` has no default and requires a public verification PEM. `MaxInputAgeSeconds` defaults to 30 and accepts 1–30. `MaxResponseBytes` defaults to 786,432 and accepts 1–786,432. Invalid or unavailable private configuration returns 503 on the private route. Fixed bounds are 1,048,576 actual request bytes, JSON depth 8, 2,048 distinct IDs, 128 UTF-16 code units per revision, seven days for a future point/start and 24 hours for the original stay. Sixteen concurrent permits allow zero queue and zero retries. The linked 1,500 ms deadline runs from entry through complete response preparation. Facility's separately gated caller has a 2,000 ms maximum capped by its remaining outer budget.

**Composition.** The request carries the identity/revision/selection binding, request-only `structuralObservedAt`, registered CAR membership and an independently authorized visible population. The handler checks input age once immediately before one `IDiscoveryCapacityBatchReader.ReadAsync` call with one scope. It checks the returned identity, selection and authoritative internal evaluation time. The response echoes the binding and completeness flags. It returns the canonical G/W/B qualities, bounded outcome/reason and sorted authorized rows. Each row joins `OccupationObservations` to `Resources` by slot ID. Visible-only resources have `calculation:null`. Missing observations retain nullable occupation. The mapper omits hidden resources, claimant details and private evaluation timestamps.

| Controlled acceptance | Result |
|---|---|
| T01–T03 trust and routing | Default off, missing/invalid/private-key configuration failed closed and health stayed available. The two consumer configurations each accepted the valid Facility JWT with one read, rejected unauthorized requests before retrieval and made zero consumer JWKS calls. Case, slash and query aliases, wrong method, neighboring legacy route, consumer/pass-plan routes and hub negotiation were exercised. |
| T04–T05 input | Strict shape, explicit nulls, duplicate keys and IDs, membership contradictions and omitted known CARs, invalid scope/selection/revisions/media/depth, declared and streamed bytes, and overlapping union limits were covered. 2,048 distinct IDs and 1 MiB were accepted at their respective boundaries. |
| T06–T07 timing and reader | Age 30 seconds and positive skew five seconds passed. Over-age returned 504 before retrieval. Crossing the input-age limit during a valid read succeeded. Current, future and original interval mapping used one reader call. Wrong identity/selection and zero or multiple results returned 503. |
| T08–T10 evidence and privacy | Exact zero, lower bound zero, negative private W, future unknown W and interval inapplicable W were preserved. Five ordinary bays retained exact G=W=5 with a sixth occupied/vacant motorcycle observation or a motorcycle-only view. Restricted/backup rows, partial facts, all five degraded reasons, deterministic ordering and field allowlists were exercised. |
| T11 deadline and cleanup | Sixteen held requests saturated the limiter. The next received 429. Controlled body/reader deadlines returned 504, cancellation reached response preparation, and released permits served subsequent requests. |
| T12 wire bytes | Actual 2,048-row interval payload, two maximally escaped 128-unit revisions, UNRESERVED overlay and mixed nullable fields measured 704,701 uncompressed UTF-8 bytes. A cap of 704,700 produced 503 with a bounded error before success headers. |

**Execution.** The first command below failed before tests with two compiler errors and six warnings (four NU1900 and two existing CS9107). The Operations test-project build then succeeded twice, before the first run and after the alias/test changes, with nine NU1900 warnings each. The public test-project build succeeded with 13 NU1900 warnings. Each successful build reported zero errors. NU1900 concerned unavailable NuGet vulnerability metadata. VSTest used local testhost IPC and ephemeral keys.

```powershell
dotnet build src/Services/OperationService/SmartParking.OperationService.API --no-restore --nologo -m:1 -p:UseSharedCompilation=false
dotnet build tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1 -p:UseSharedCompilation=false
dotnet build tests/Services/SmartParking.UserService.Tests --no-restore --nologo -m:1 -p:UseSharedCompilation=false
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~ResourceAvailabilityHttpTests|FullyQualifiedName~ResourceAvailabilityContractTests|FullyQualifiedName~PassPlanHttpPipelineTests" --logger "console;verbosity=detailed"
dotnet test tests/Services/SmartParking.UserService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~DisabledDiscoveryResolvesProductionDependenciesWithoutFixtureDataProtection|FullyQualifiedName~EligibleSitesUseOneCapacityReadPerFacilityBatch|FullyQualifiedName~SignedDeficitRemainsKnownZeroForPublicDiscovery"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~RoutingKeepsAliasesSeparateAndExistingRoutesReachable|FullyQualifiedName~ReaderMustReturnExactlyOneMatchingResult|FullyQualifiedName~StrictMediaEncodingAndDepthFailBeforeFacts" --logger "console;verbosity=detailed"
git diff --check
```

The first Operations run selected 24 cases, with 23 passes and one query-alias failure. TestServer could omit the raw target while still supplying the query string. The canonical predicate now explicitly checks the query string. The targeted run passed the corrected case and the two newly added checks. All three selected public regressions passed. Final disposition is **29 distinct cases passed** (24 new transport, two existing pass-plan and three existing public), zero unresolved failures and zero skips. There were 30 test-case executions including one failed first attempt. The public result and final Operations build were recovered from completed command output without repeating them.

**Next gate.** Await Technical Lead acceptance before separately authorizing .3c PostgreSQL command-count parity, query plans and representative latency/load qualification. Actual Facility signer/trust, Operator role and assigned-site authorization, model/mapping registration and composed-client integration belong to .4. The maintenance activation → reconciliation → recalculation/invalidation → consumer refresh chain still requires evidence under D08/AV-30.1. Private verification used TestServer and a counting reader. No installed stack, real database, broker, Facility client or manual frontend acceptance was exercised in .3b.

## 1 December 2026 — AV-E2b.3a canonical visible occupation

The Technical Lead accepted and closed AV-E2b.2 and approved A04–A07 and C01–C04 for this implementation. AV-E2b.3a is implemented in the local worktree and awaits independent Lead review. The official December 4 demo remains at PR #122 (exact-only/v2). The earlier public AV-E2c.2a and C02 evidence retains its original verification level.

**Baseline and inventory.** Branch `feature/SPARK-272-driver-view-parking-information-and-availability`, HEAD and origin tracking ref `847ccadc3699d06f491ed816456bac96a6daf69a`, parent `a69d59d1e71f0370e1594fe7f5f05e190b2e05ca`, ahead/behind 0/0. The index and tracked files were clean at entry. The supplied v0.11 record was already untracked. At handoff the index remains empty. The changes comprise the following files, with zero deletions:

| Operations project or directory | Action and filenames |
|---|---|
| Domain/Reservations | Add `ResourceOccupationObservation.cs`. Modify `AvailabilityCalculation.cs`, `ReservationAvailability.cs` and `SlotAvailabilityAtInstant.cs`. |
| Application/Reservations | Modify `ReservationAvailabilityFacts.cs`. |
| Persistence/Repositories | Modify `DiscoveryCapacitySnapshot.cs`. |
| tests/Services/SmartParking.OperationService.Tests | Modify `DiscoveryAvailabilityTests.cs` and `DiscoveryCapacityBatchTests.cs`. |
| Documentation | Update this session and the [supplied v0.11 status/continuation record](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md). The new domain file and supplied record remain untracked. |

**Controlled acceptance.** The test runner selected and passed 12 new cases (V01–V11), 20 existing Operations cases including the provider-shape control (V12), and seven existing public HTTP cases with controlled dependencies. Total 39 distinct passes, zero failures, zero skips and zero repeated test-case executions within this checkpoint. All numeric expectations passed as written.

- **C01 / V01–V05, V09, V10.** Five ordinary CAR resources plus a visible-only motorcycle bay produced five calculation rows and six observations. S6 was true/true when occupied and false/false when vacant. G and W were exact 5 in both cases. All, ordinary-only, motorcycle-only, empty complete, partial and absent views preserved the canonical rows and measures. Explicit future-point equality retained unknown W. A half-hour-into-stay reservation gave interval G=5/B=4. Occupied restricted and backup CARs remained registered, with G=W=5. A motorcycle on an ordinary CAR bay reduced both to 4.
- **C02 / V06–V08, V11.** Actual occupation stayed true across the exclusive projection horizon. Target occupation changed from true to false at equality and rolled forward after reevaluation. Verified departure cleared actual occupation. Missing/invalid material projection gave true/null for the occupied visible-only bay. Insufficient/invalid visits gave null/null while a named commercial blocker survived. Occupation survived missing reservation coverage. Held/foreign snapshots stayed null. An elapsed selection gave no observations. Protected, independently occupied and four-unlocated CAR cases retained G/W of 4/4, 4/3 and 4/−1. Linked and located demand remained deduplicated.
- **C03 / V03, V10, V11.** The production source of observation IDs is the validated visible inventory. Existing scope, identity, contradiction and 2,048-union controls passed. Unsubmitted IDs were absent. Cancellation during the observation loop propagated. Physical and guarded reservation decisions retained occupied, time-conflict, quota and reconciliation rejection behavior.
- **C04 / V12.** Source inspection shows one advisory calculation per site, reuse of the same actual-location set and first point state, and one additional projection over the requested IDs. The readonly value type is stored in the output array. Nonempty input adds linear output storage and iterator/delegate overhead. Absent/empty visible inventory uses the shared empty collection. The existing provider test inspected bounded, scoped SQL without opening a connection. Real command counts and runtime performance remain unmeasured.

**Execution evidence.** Commands below are in two groups. The first group compiled or attempted to compile the controlled fixtures inside the sandbox. The first command exited 1 before discovery. The single-node Operations compilation succeeded (nine NU1900 vulnerability-metadata warnings and two CS9107 warnings in unchanged ParkingSessionRepository and ReservationRepository, zero compiler errors). Roslyn fell back after compiler-server pipe access was denied. Both compiled-project test attempts timed out connecting to the sandbox testhost before executing cases. The public fixture build emitted NU1900 warnings. The second group ran those assemblies with local testhost IPC.

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~VisibleOccupation"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~VisibleOccupation" -m:1 -v:normal
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo -m:1 -p:UseSharedCompilation=false --filter "FullyQualifiedName~CapacityEvidenceFlowsThroughActualSearchDi|FullyQualifiedName~SignedDeficitRemainsKnownZeroForPublicDiscovery"
```

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~VisibleOccupation"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~VisibleCarModelPreservesOrdinaryRowsAndSiteTotals|FullyQualifiedName~RollingForecastEndsAtHorizonWithoutReleasingPhysicalObservation|FullyQualifiedName~CategoryQuotaIgnoresOtherCategoriesButPhysicalResourceConflictStillApplies|FullyQualifiedName~CurrentWalkInHeadroomTracksActualVisitAndAcceptedEntitlement|FullyQualifiedName~ReaderRejectsInvalidMembershipAndOversizedUnionBeforeDatabaseAccess|FullyQualifiedName~ProviderBindsExactPairsAndBoundedFactFamiliesWithoutOpeningConnection|FullyQualifiedName~AdmissionKeepsClaimantExclusionAndRejectionOrder|FullyQualifiedName~OccupiedAllocationTailMustAgreeWithItsOpenSessionIdentity|FullyQualifiedName~UnlocatedLinkedEntrantUsesItsEffectiveEntitlementOnce|FullyQualifiedName~SessionOverflowPreservesProvenNamedProtectionAndWholeStayBlockers"
dotnet test tests/Services/SmartParking.UserService.Tests --no-build --no-restore --nologo --filter "FullyQualifiedName~CapacityEvidenceFlowsThroughActualSearchDi|FullyQualifiedName~SignedDeficitRemainsKnownZeroForPublicDiscovery"
git diff --check
```

The historical v0.7 annex from its heading through EOF is 147,560 bytes with SHA-256 `7ef30ae8afa698589b5889926164f3b817757191318460573db745008a1d8dcf`. No PostgreSQL, broker, installed service, live Facility or frontend acceptance ran. AV-E2b.3b transport/JWT, .3c qualification, .4 Facility registration/trust, the maintenance event chain and D08/AV-30.1 remain separately gated.

## 1 December 2026 — AV-E2c.2a isolated PostgreSQL verification

**C02 passed.** A01 accepted the controlled implementation at its reported evidence level. A02 authorized this isolated PostgreSQL regression. A03 authorized the documentation update. The package now awaits architecture review and final Technical Lead acceptance. The earlier 75 HTTP cases and one history regression remain 76 distinct controlled passes. The 18 repeated HTTP evidence captures remain a subset. None of these ran again here.

### Environment and execution

Docker Desktop's local Linux engine used the previously recorded PostgreSQL 16 Alpine image by ID, `sha256:aa6cb33cf4c19c765cefcf48d96176258800870a9a1e930ad126200f9d825139`, with pulling disabled. The server reported PostgreSQL 16.15. Container `spark272-c02-8d93b193b2b2` had ID `e0bb2d8f5b6edc4e4e30d5689d23a65135c2e361c8671b23054706122b98deaa`. Docker assigned `127.0.0.1:60267` to container port 5432 and backed its data directory with tmpfs. Before applying SQL, the runner verified container identity and image, running state, tmpfs, loopback binding, TCP readiness and the database name `spark272_c02_8d93b193b2b2`. After schema and seed initialization the database held one platform policy and zero reservations, sessions, admission requests, allocations or structure holds.

The following commands show the execution sequence. Variables stand for the recorded temporary identities above. The wrapper generated a disposable password in memory and set the password and test connection only in its process. The connection passed to the fixture specified the verified loopback port and database.

```powershell
docker --context desktop-linux run -d --pull=never --name $pgName --label "spark272.c02=$nonce" --tmpfs /var/lib/postgresql/data -p '127.0.0.1::5432' -e "POSTGRES_DB=$pgDb" -e POSTGRES_PASSWORD $imageId
docker --context desktop-linux exec $pgId pg_isready -q -h 127.0.0.1 -p 5432 -U postgres -d $pgDb
docker --context desktop-linux exec $pgId psql -X -A -t -q -v ON_ERROR_STOP=1 -U postgres -d $pgDb -c 'SELECT current_database()'
foreach ($path in @('scripts/database/microservices/03b-reservation-operations-service-db.sql','scripts/database/seeds/03b-reservation-policy-defaults.sql')) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath $path | docker --context desktop-linux exec -i $pgId psql -X -q -v ON_ERROR_STOP=1 -U postgres -d $pgDb
}
dotnet test tests/Services/SmartParking.UserService.Tests --filter "FullyQualifiedName~PublicCarCountUsesAcceptedProtectionAndKeepsEarlierStaysBookable" --logger "console;verbosity=detailed"
docker --context desktop-linux rm -f -v $pgId
```

The nonempty process-scoped `SMARTPARK_QUOTE_TEST_DB` enabled `QuoteDatabaseFact`. The xUnit discovery and execution log named `ParkingSearchProtectionTests.PublicCarCountUsesAcceptedProtectionAndKeepsEarlierStaysBookable` and reported a pass in 9 seconds. Filtered discovery 1, selected 1, executed 1, passed 1, failed 0, skipped 0. Exit code 0. Restore/build emitted NU1900 vulnerability-metadata warnings. The sandbox initially denied Docker pipe access, and a tag lookup failed before the cached image was confirmed by its exact ID. Neither preflight event ran the regression.

### Assertions and persisted evidence

| Scenario | Observed public result |
|---|---|
| Complete current population, then accepted protection applies | Exact count 57, then 56 |
| Earlier stay, adjacent zero-buffer stay, one-minute overlap | Exact counts 57, 57 and 56 respectively |
| Independent occupation, then verified departure while Facility still reports occupied | Exact count 55, then 56 |
| Remove accepted protection evidence on the named bay after departure | Current, exact null, minimum 56, lowerBound, reason null. Fresh/null field status. Non-null DB evaluation time matched both timestamp fields. The site appeared with and without the positive filter. |
| Incomplete cohort / stale candidate evidence | Both returned current, null/null/unknown, null availability and Operations timestamps. The incomplete cohort had unknown/unknown field status and reason unknown. The stale case had stale/stale status and reason stale. Both positive-filter results were empty. |

The controlled Facility owner supplied 57 eligible CAR IDs in one complete cohort. Before teardown, read-only SQL confirmed exactly one reservation, a confirmed CAR reservation with a named target and null accepted operational policy snapshot. There was one departed session, zero sessions without an exit, zero admission requests, zero allocations, zero structure holds, zero quota rows and two policy rows. This population fits the bounded fact reads. Only the named bay's protection was uncertain, so the other 56 establish the independent floor, `57 − 1 = 56`. Current policy cannot replace the missing accepted terms. In the separate incomplete-cohort control, the structural prerequisite for calling the database reader was absent, so no positive minimum could be certified.

Operations used the real PostgreSQL reader, read-only repeatable-read transaction, database statement timestamp, canonical calculation and public HTTP serialization under TestServer. Facility and Payment replies came from the synthetic HTTP owner handler. The seven lifecycle assertions inspect the parsed exact field only. Their equal minimum and exact quality follow from the accepted mapper and controlled contract tests. This run directly asserted all six fields, source and field status for C02 and the controls. The existing diagnostics emit neither the response bodies nor the literal DB timestamp for this method. Raw JSON capture for each transition would require additional instrumentation. [Lifecycle and C02 assertions](../../../tests/Services/SmartParking.UserService.Tests/ParkingSearchProtectionTests.cs#L106) · [Six-field assertions](../../../tests/Services/SmartParking.UserService.Tests/SearchTestHost.cs#L77) · [DB observation](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs#L21)

### Cleanup, scope and review

The fixture leaves its rows in the disposable database. After the read-only inspection, cleanup verified the captured container's ID and name and removed that container. Its ID was absent on two checks. All 27 pre-existing container IDs/states and all 47 volume names matched the initial inventories. The wrapper's environment comparison reported false. A fresh process found both variables absent, and a scratch variable reproduced PowerShell converting an originally absent value into an empty process value during restoration. The wrapper had exited. No credentials or connection settings persisted.

Entry and exit used `feature/SPARK-272-driver-view-parking-information-and-availability` at `a69d59d1e71f0370e1594fe7f5f05e190b2e05ca`, matching its origin tracking ref, 0 ahead/0 behind. Both inventories contained six unstaged tracked Markdown files, nine unstaged tracked C# files, three untracked Markdown files and zero staged files. This checkpoint updated only this session, the pending C02 paragraph in the public API document and active status/continuation wording in v0.10. The source, tests, English handoffs and historical annex were preserved.

The December 4 demo stays on PR #122 exact-only/v2. The working-tree build uses the six-field response and v3. Real Facility evidence and .2b implementation, .2c Facility/frontend/Assistant/QA compatibility and activation, the private Operations endpoint, future-point W, D08 reconciliation, AV-24 occupation writers, AV-30.1 post-commit evaluation/refresh, motorcycle/pool availability and installed-service/manual acceptance each retain separate gates. No subsequent checkpoint was started.

## 1 December 2026 — Controlled AV-E2c.2a implementation

The Technical Lead accepted the v0.10 handoffs and distribution manifest at their recorded evidence levels. Current teammate instructions are in English. This supersedes the Vietnamese-language direction in the v0.10 continuation and earlier session entry. Vietnamese search and chatbot localization remain supported. The prior records and historical annex are retained.

The approved Operations slice is implemented and verified in the working tree. It consumes canonical W/B, rechecks published closure and observation freshness at one delivery time, and uses confirmed capacity and quality in availability continuations. The official December 4 demo uses PR #122 exact-only/v2. Producer changes, consumer activation and D08/AV-30.1 remain separately gated.

**Change inventory.** Modified the existing Operations `Availability.cs`, `ParkingSearchHandler.cs` and `DiscoveryCursors.cs`. Modified `ParkingSearchProtectionTests.cs`, `ParkingSearchEnhancementTests.cs`, `ParkingSearchHttpTests.cs`, `SearchTestCapacity.cs`, `SearchTestOwners.cs` and `SearchTestHost.cs` under `tests/Services/SmartParking.UserService.Tests/`. Updated the existing public API document and this active record. The earlier handoffs and governing record were preserved. No files were added or deleted by .2a. Branch and upstream remained at `a69d59d1e71f0370e1594fe7f5f05e190b2e05ca`. The initial six unstaged tracked Markdown edits and three untracked Markdown files became fifteen unstaged tracked edits and the same three untracked files.

**Focused execution.** The HTTP run built the affected projects and passed all 75 selected cases. The independent history regression passed its single selected case. Both had zero failures and zero skips. One PostgreSQL case was explicitly excluded from the HTTP group. These are 76 distinct controlled cases. A further 18 passing executions repeated a subset solely to capture the requested serialized evidence after verbose console output was truncated.

```powershell
dotnet test tests/Services/SmartParking.UserService.Tests --filter '(FullyQualifiedName~ParkingSearchHttpTests|FullyQualifiedName~ParkingSearchEnhancementTests|FullyQualifiedName~ParkingSearchProtectionTests)&FullyQualifiedName!~PublicCarCountUsesAcceptedProtection' --logger 'console;verbosity=detailed'
dotnet test tests/Services/SmartParking.OperationService.Tests --filter 'FullyQualifiedName~HistoricalLocationTests.HandlerReturnsOnlyLatestUsableSiteAndSkipsOwnerForEmptyHistory' --no-restore -m:1
dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --filter 'FullyQualifiedName~HistoricalLocationTests.HandlerReturnsOnlyLatestUsableSiteAndSkipsOwnerForEmptyHistory'
dotnet test tests/Services/SmartParking.UserService.Tests --no-build --no-restore --filter 'FullyQualifiedName~ProjectsCanonicalMeasureAndFiltersConfirmedCapacity|FullyQualifiedName~CurrentClosureRechecksExactBoundaryAtDelivery|FullyQualifiedName~DeliveryWithdrawsExpiredDatabaseOrCandidateEvidence' --logger 'console;verbosity=detailed' | Select-String '^[ ]*\{"kind":|Total tests:|Passed:|Failed:|Skipped:|Test Run' | ForEach-Object { $_.Line }
```

The first sandboxed HTTP command exited during restore before executing tests. The same command completed with normal local build/testhost access. The history build succeeded with cached assets. Its sandboxed runner and the sandboxed JSON capture each timed out connecting to testhost before execution. Both no-build runs completed with normal local testhost access. NuGet reported NU1900 because vulnerability metadata was unavailable. Existing dependencies compiled. No database, broker, container or installed service was run.

**Wire evidence.** These objects came from the controlled HTTP response body. Each test also checked the corresponding source timestamp and field status.

```jsonl
{"kind":"current","availableCount":49,"minimumAvailableCount":49,"countQuality":"exact","asOf":"2030-12-31T23:59:58+00:00","reason":null}
{"kind":"current","availableCount":null,"minimumAvailableCount":48,"countQuality":"lowerBound","asOf":"2030-12-31T23:59:58+00:00","reason":null}
{"kind":"interval","availableCount":null,"minimumAvailableCount":8,"countQuality":"lowerBound","asOf":"2030-12-31T23:59:58+00:00","reason":null}
{"kind":"current","availableCount":0,"minimumAvailableCount":0,"countQuality":"exact","asOf":"2030-12-31T23:59:56+00:00","reason":"closed"}
{"kind":"current","availableCount":null,"minimumAvailableCount":null,"countQuality":"unknown","asOf":"2030-12-31T23:59:56+00:00","reason":"stale"}
```

The last two examples exercise a fresh Facility closure and an expired closure observation. Both have null Operations provenance. The fresh closure has fresh/null field status. The expired closure has stale/stale status. Controlled checks also covered exact and minimum W flooring, interval B including zero, null DB calculations, stale DB and Facility evidence, original-stay boundaries, supported price during degradation, motorcycle, dependency errors and cancellation. Minimum 55 preceded exact 49 and minimum 48. An equal-rank quality change beyond page one invalidated the availability cursor. Price continuations respected filtered membership and distance kept its live keyset. A genuine v2 token, malformed token and mismatched query produced 400 INVALID_CURSOR, a matching five-minute-old token produced 409 CURSOR_EXPIRED, and catalogue/digest changes produced 409 SEARCH_CHANGED.

**C02 pending.** The existing PostgreSQL fixture supplies 57 eligible CAR bays, one named claim with missing protection evidence after a verified departure, and no independent admission or allocation deduction. With the fixture’s applicable coverage, at most that named bay remains uncertain: the independent expected result is exact null, minimum 56, fresh lowerBound, included by the positive filter. The exact 57 → 56 → 55 → 56 lifecycle and earlier/adjacent/overlap expectations remain in the test. A separate incomplete-cohort control asserts unknown and exclusion. This test was compiled and explicitly excluded from execution. Next gate: Technical Lead review, followed by separately authorized isolated PostgreSQL verification. Real .2b structural evidence and .2c consumer/QA compatibility remain outstanding.

## 1 December 2026 — v0.10 and owner handoffs ready for Lead review

**Current checkpoint.** The confirmed v0.10 §§1–9 govern E2C2-D01–D09, C01–C03 and AV30-D01–D06. The Lead prioritized contract documentation and three Vietnamese owner handoffs. December 4 uses the merged exact-only API. The .2a implementation plan is approved as scoped; execution awaits the next Lead prompt after review of these handoffs. Earlier dated session entries retain their original evidence and status. [Decisions v0.10](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.10.md) · [Public API by release](../../../docs/03-design/api/SPARK-272-parking-search.md)

| Owner | Deliverable and next evidence |
|---|---|
| Facility | Validate exclusive CAR membership, complete/partial populations, current validity and original-stay semantics against the shared 404A selected-slot predicate. Identify SPARK-403 fact scope/identity and actual SPARK-409 refresh callers. Exact .2b producer/consumer implementation and AV-22 transport remain separately gated. [Vietnamese Facility handoff](../../../docs/05-project-management/handoffs/SPARK-244-PR105-Facility-3D-Architecture-Handoff.md) · [Amended AV-E2b contract](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md) |
| Frontend | Deliver approved exact-only discovery and the shared D12 entry by genuine siteId. Prepare AV-29 labels and validation cases. Identify authorized Operator/3D callbacks and any missing Driver subscription. [Vietnamese frontend handoff](../../../docs/05-project-management/handoffs/SPARK-276-discovery-frontend.md) · [Approved D12](../../../docs/05-project-management/handoffs/2026-12-01-D12-shared-booking-entry-frontend-handoff.md) |
| Assistant | Continue Q1–Q5/C-D14/C-D15 Driver-first demo work. Identify the minimum-only validator/card changes for .2c, preserving D13, ordering, locale and D12. [Vietnamese chatbot handoff](../../../docs/05-project-management/handoffs/2026-12-01-chatbot-demo-implementation-handoff.md) · [Architecture v1.1](../../../docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md) |

**Provenance.** Read-only inspection found local `feature/SPARK-272-driver-view-parking-information-and-availability` and its origin upstream at `a69d59d1e71f0370e1594fe7f5f05e190b2e05ca`, 0 ahead/0 behind. Official GitHub develop and `origin/develop` are `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` (PR #122 merged). Local HEAD is one commit behind with identical tree `dc50d21ec6ae81db7cbb2473a572ffff4141870e`. On entry the index and tracked worktree were clean. The confirmed v0.10, December 1 D12 and chatbot demo handoffs were already untracked at their intended paths. PR #103 is open/draft at `e44aa655b6a881de15ea4460dcf84f81cc93bb40`; #105 closed unmerged at `2df801ae27601e48bd2fc20aa87bd40237d49af0`. The Facility review and nine external revised plans record earlier baselines. [PR #122](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/122) · [PR #103](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/103) · [PR #105](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/105)

**Evidence.** .1a correction `cc35d493` and .1b `b24f64e5` retain their accepted source reviews. Prior agent reports recorded 183 distinct controlled passes, then 23 distinct isolated PostgreSQL cases / 25 passing executions with zero failures or skips. Combined delivery and MR-I01 retain their recorded levels below. This checkpoint checked documents, source paths, PR metadata and historical-annex identity. No application, PostgreSQL, broker, Postman or UI tests ran. Real producer/consumer readiness, installed configuration and manual acceptance remain open.

**Next Operations prompt.** Implement only `Availability.cs`, `ParkingSearchHandler.cs` and `DiscoveryCursors.cs` in their reviewed Operations projects, the six existing files in `tests/Services/SmartParking.UserService.Tests/` (`ParkingSearchProtectionTests.cs`, `ParkingSearchEnhancementTests.cs`, `ParkingSearchHttpTests.cs`, `SearchTestCapacity.cs`, `SearchTestOwners.cs`, `SearchTestHost.cs`) and the existing parking-search API document if alignment is needed. C01 limits the clock correction to known published windows and evidence freshness. C02 expects fresh exact null / minimum 56 / lowerBound with positive-filter inclusion in the 57-bay missing-protection fixture, plus a genuine unknown control. This is source-derived and awaits a separately approved PostgreSQL execution. C03 limits work to the controlled change and focused checks. No Git operation, infrastructure run or activation accompanies this scope.

**Later integration.** .2c requires actual Facility, Operations, FE, Assistant and QA compatibility. D08/AV-30.1 separately needs the durable consumer, commit/no-op boundary, affected current scope and supported invalidation after bounded canonical evaluation. Advisory failure cannot reverse reconciliation or repeat financial effects. Private AV-22, physical writers and future-point W retain their own gates.

## 30 November 2026 — PR #122 final integration verification

The Lead accepted MR-S01, MR-PMIN and MR-PH at independently reviewed `23c7b507d96a825b5a85ddf052d9a13af9fc666f`. M01 retains the accumulated scope, including SPARK-392, seeds and documentation. Under revised M02, availability consumes valid persisted policy through existing provisioning. The publication defect remains open with the teammate named in the accepted [Owner policy handoff](../../../docs/05-project-management/handoffs/SPARK-272-owner-policy-consistency-handoff.md). Accepted combined evidence includes both builds, 124 .NET cases, 33 frontend cases, four setup groups, the fixed-time offline preview (131 reservations, 113 sessions), and eight seed caller checks.

MR-I01 discovered, executed and passed four guarded Operations cases, one Payment persistence case and one paired RabbitMQ case, with zero failures or skips. The paired case exercised a signed synthetic callback, Payment outbox delivery and Operations confirmation after its payment consumer started. Persisted results included the paid collection and the independent zero receipt. Both disposable databases, the broker/vhost, the test network and process-scoped settings were cleaned up.

[PR #122](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/122) was open, draft and mergeable, 26 ahead and zero behind develop with 265 changed paths. Both GitHub checks succeeded. Recommend final Lead review and merge. Chatbot PR #103 remains draft and awaits official develop synchronization, shared booking entry and privacy review. Installed policy and service configuration, real-provider verification, manual acceptance, production performance and live activation remain pending.

## 30 November 2026 — accepted bounded reader and develop integration

The Lead accepted AV-E2c.1a and its correction at `cc35d49392b02ce0320b2ea60f07c343983d55da`, and AV-E2c.1b at `b24f64e54e7a7b64894df14fb517fd7e4d96eaec`. The [decision ledger](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.9.md#71-verification-ledger-recorded-evidence-not-fresh-execution) distinguishes the 183 reported controlled passes (build 0 errors, 36 warnings), disposable PostgreSQL closure (23 distinct cases, 25 passing executions, zero failures or skips, cleanup confirmed), and independent review of committed source and assertions. The independent reviewer did not execute the tests. The sparse 100-site current reader observation of 2,012.88 ms remains unexplained. Production p95 and combined maximum populations remain unqualified.

The published feature tip `51413d60f96d217175b5baf84da8fa18dc04b21d` contains develop `5934ea0401a9790fd139f493d32e1750056b6144`. At audit the branch was 24 ahead and 0 behind develop, with 264 changed paths and no open feature-to-develop PR. The combined tree requires its own build and focused integration checks. The Lead owns the PR scope decision (including SPARK-392 media changes), Git operations and final acceptance.

The Owner editor consumes the catalogue’s fallback bounds. With the checked-in platform seed, a site can publish a buffer value for which the runtime resolver has no approved override. Verify the publication-to-read path before accepting Owner configuration. Catalogue defaults and fallback bounds remain separate Owner/Admin work. Keep Payment simulation isolated from genuine settlement evidence. Official merge into develop is the next delivery milestone. Chatbot PR #103 remains draft. Sync official develop after merge, then apply D11–D13 for the public API, shared booking entry and privacy. Live activation and AV-E2c.2 require separate approval.

## 29 November 2026 — Lead amendment on Facility authority and asynchronous reconciliation

**ARCHITECTURE APPROVED — IMPLEMENTATION NOT AUTHORIZED**

The technical lead resolved R01, R04 and R05 after reviewing the Facility teammate's *SPARK-244-PR105-Alignment-Response*. Facility authorizes and commits infrastructure changes, scheduled maintenance and emergency restrictions with the required fact staged in the same local transaction. It returns at commit. Operations consumes affected registered resources asynchronously, fences future holds/reacquisition and reconciles existing entitlements under its own guards. Payment owns financial disposition. Facility keeps its authorization, structural integrity and clearance checks. No downstream acknowledgement or recovery gates the local result.

The [amended handoff §11](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md#lead-amendment-on-facility-authority) includes the fact flow, legacy row/reader transition, required capture, bootstrap, both D08 orderings, current and target structure paths, and in-flight token/receipt recovery. PR #105 couples three publisher registrations to the optional layout outbox. Its structure completion updates site/pool state as well as releasing the hold. A separate impact planner can also leave destructive edits pending before commit. The Operator audit list currently consumes system expiry records. Intentional removal of the Operations closure consumers is accepted. SPARK-393 has a source-backed failure chain. Live reproduction, permanence of a hold, installed-row provenance and external audit subscriptions remain [UNVERIFIED].

R03 preserves actual occupation alongside restrictions. Finite ends use temporal reads. Retire the ticker only after reader/guard parity, repaired physical state and disposition of actual expiry-audit/release dependencies. Keep movement delivery/projection workers. The [ten packages](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md#jira-ready-work-packages), implementation sequence (§12) and [consolidation clauses](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md#clauses-for-the-next-consolidated-revision) keep the stable PR extraction and existing defects independent. AV-22 D01–D06, D05 Option B, AV-E2a, Facility-composed CAR reads, public discovery and the independent Operations reservation path stand.

Branch and upstream still at `ad9add9a12f155eeda0bab9dbadb3c7a62456e38` (0/0), parent `3cf1c1be81b6049c1ccce29fe49ef7896f144445`. GitHub returned PR #105 open/unmerged, head `2df801ae27601e48bd2fc20aa87bd40237d49af0`, base `cbcd29d8a94c6eef748ba321a6e96d313d151309`, 154 changed files. Entry and exit inventory: this session modified and unstaged, the AV-E2b handoff untracked and amended in place, unrelated chatbot handoff v1.1 untracked and untouched. Empty index. This checkpoint was a source and documentation review. No tests rerun, runtime or shared database access, infrastructure, PR/Jira mutations or Git-history operations. Stop at architecture review.

## 29 November 2026 — AV-E2b final architecture approval

**ARCHITECTURE APPROVED — IMPLEMENTATION NOT AUTHORIZED**

The architecture reviewer and technical lead approved **AV-22 D01–D06**, including D05 Option B. The final register is in the [AV-E2b handoff §1](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md#1-av-22--authorized-resource-availability-consumption-and-facility-composition). It supersedes the proposal status in the preceding chronological review record below. Facility composes the explicitly requested Operator layout using one bounded Operations evaluation. Public aggregate search and transactional reservation workflows retain their separate Operations entry points.

Facility certifies maintenance eligibility over the original requested stay. Operations applies each applicable commercial buffer once. Actual occupation persists until verified movement, and physical work requires safe clearance. Handoff §4 records ten boundary fixtures and resolves the conditional buffered-maintenance wording in v0.7 §4.2. §§7 and 9 distinguish the assigned-site read authority, signed service grant, producer clock and candidate transport limits from runtime proof. §§11–14 give R01–R09 dispositions, Jira-ready owner packages, sequence, remaining evidence and clauses for a future consolidated revision. AV-01–AV-21, v0.7 and the historical PR review were preserved.

Finalization entry and exit: branch `feature/SPARK-272-driver-view-parking-information-and-availability` and upstream `origin/feature/SPARK-272-driver-view-parking-information-and-availability` both at `ad9add9a12f155eeda0bab9dbadb3c7a62456e38` (0 ahead/0 behind), parent `3cf1c1be81b6049c1ccce29fe49ef7896f144445`. GitHub reconfirmed PR #105 open/unmerged, head `2df801ae27601e48bd2fc20aa87bd40237d49af0`, base `cbcd29d8a94c6eef748ba321a6e96d313d151309`, 154 changed files. No material source change since the previous review.

Index empty. This existing active session is modified and unstaged; the existing AV-E2b handoff is still untracked. The pre-existing untracked `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md` is unrelated. Finalization changed only the session and AV-E2b handoff. Verification covered document structure, JSON examples and their scope/time/row invariants, source links, Git state and PR identity. Historical tests were not rerun. Deployment, live service-identity/DB/broker integration, browser acceptance and performance remain unverified. No Jira or Git-history writes. Next step belongs to the lead/reviewer: review the finalized handoff and reconcile Jira before separately authorizing any implementation.

## 29 November 2026 — AV-E2b proposed Facility consumption contract

**PROPOSED — NOT APPROVED FOR IMPLEMENTATION.** [Facility-to-Operations contract, examples, PR findings and acceptance plan](../../../docs/05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md).

Entry reconciliation: branch `feature/SPARK-272-driver-view-parking-information-and-availability`, upstream `origin/feature/SPARK-272-driver-view-parking-information-and-availability`, both at `ad9add9a12f155eeda0bab9dbadb3c7a62456e38`. GitHub compare against AV-E2a entry `3cf1c1be81b6049c1ccce29fe49ef7896f144445` returned one ahead, zero behind. The nine-file AV-E2a inventory below is historical. The current index was empty, tracked worktree clean, with one pre-existing untracked chatbot handoff.

GitHub reported PR #105 open, head `2df801ae27601e48bd2fc20aa87bd40237d49af0`, base `cbcd29d8a94c6eef748ba321a6e96d313d151309`. Reviewed the pinned source for R01–R09 independently of the local Operations branch. Proposed one authorized CAR evaluation per requested Operator layout, reuse of `DiscoveryCapacityResult.Calculation`, and a registered-ID join at Facility. The service JWT direction and site binding, physical coverage clock, exclusive inventory, model/mapping revisions, freshness budgets and cutover require lead and producer review. R08 needs flag, broker and reconnect evidence. The handoff assigns independent future work and identifies the existing SPARK-393/394/395 QA records.

Exit inventory: this session modified and unstaged; the linked AV-E2b handoff newly untracked. Unrelated `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md` remained untracked. Index empty, HEAD and upstream as above. Verification was confined to source, Git/GitHub state and document checks. No build, test, deployment, browser acceptance, production edit, Jira update or Git-history change. Next checkpoint is technical lead review of handoff §14.

## 29 November 2026 — AV-E2a internal Operations integration

The lead accepted AV-E1a.1 and its 15-case PostgreSQL closure. At entry, branch `feature/SPARK-272-driver-view-parking-information-and-availability` and local upstream `origin/feature/SPARK-272-driver-view-parking-information-and-availability` both pointed to `3cf1c1be81b6049c1ccce29fe49ef7896f144445`. The index and worktree were clean, including untracked files. AV-E2a is implemented for internal review. The nine files below are unstaged.

### Implementation and file inventory

| Files | Responsibility |
| --- | --- |
| `Application/Discovery/DiscoveryCapacityScope.cs` | Keep site-wide ordinary membership and completeness. A supplied occupied-ID set attests ordinary physical coverage. An empty set means known empty, and null means missing or partial observations. |
| `Application/Discovery/DiscoveryVisibleInventory.cs`, `DiscoveryVisibleResource.cs` | Carry optional Facility-authorized registered IDs, exclusive category, eligibility, backup evidence and an independent completeness flag. Bind the visible inventory to the same tenant, site, publication configuration, Facility read time, category and requested point or stay. |
| `Application/Discovery/DiscoveryCapacityResult.cs` | Carry visible completeness as absent, partial or complete alongside the existing `Calculation`. The caller retains its authorized structural IDs. `Calculation.Resources` contains only the evaluated ordinary rows. |
| `Persistence/Repositories/DiscoveryCapacityBatchReader.cs`, `DiscoveryCapacitySnapshot.cs` | Validate membership before opening the existing read-only repeatable-read transaction. Count overlapping IDs once per site and enforce the 2,048-resource batch bound. A batch containing a visible manifest rejects ambiguous cross-site registration. Ordinary-only reads retain tenant/site isolation. Reconcile physical observations independently and evaluate each site's ordinary population once. |
| `tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityBatchTests.cs`, `DiscoveryCapacityVerificationTests.cs` | Add five controlled cases and make the accepted database fixture's complete physical observation assumption explicit. |
| `ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md` | Record scope, verification level and Facility handoff. |

Application and Persistence paths above are under their respective `src/Services/OperationService/SmartParking.OperationService.*` projects. The existing Operations calculator, fact-family queries, guarded writers, public DTOs and SPARK-244 code have no edits in this checkpoint.

### Acceptance evidence

| Matrix | Evidence and result |
| --- | --- |
| A–C, E, M, P | Controlled ordinary-only, eight-visible, complete restricted and partial floor views produced identical canonical rows and site totals at each target. S1 remained physically occupied by an unrelated vehicle. Its current protected overlay and the free S2–S5 gave G=4, R=1, U=0, W=3. Removing the claim gave W=4. S6 backup, S7 maintenance and S8 motorcycle had registered IDs and no ordinary CAR result. After the forecast horizon and claim, the fixture gave G=5, future W=null, whole-stay B=5, and S1 retained its actual occupancy observation. |
| D, F, H–L, N | A known inactive or maintenance ID, a visible ID with unknown eligibility, and an absent ID remain distinguishable in the input. A partial floor preserves exact ordinary totals. Incomplete ordinary membership leaves G/W/B unknown in the controlled fixture. Missing or contradictory physical observations suppress the calculation. In the one-bay fixture, displaying an excluded bay left W unknown. Correlating its occupant established W=-1 with two independent unlocated CARs. An outstanding claim on that bay kept W unknown until explicit cancellation. |
| G, T | The reader rejects conflicting scope, version, observation time, target, category, ordinary/excluded membership, duplicate registration and excess IDs before opening a connection. A 2,048-ID union passed preflight and 2,049 failed. Existing provider and snapshot cases covered tenant/site predicates, per-family sentinels, cancellation and material uncertainty. |
| O, Q, S | Existing domain and snapshot cases passed for exactly-once unlocated admission across scan/departure, protected empty and independently occupied bays, successive claims, fulfillment, effective reassignment, overlays, time horizons, interval buffers, quota and guarded admission decisions. |
| A, R, S, T | Two synthetic HTTP cases passed for public deficit flooring/filtering and batching. The accepted PostgreSQL closure below supplies the public 57 → 56 → 55 → 56 lifecycle, guarded writer, database isolation and overflow evidence. AV-E2a adds pre-SQL validation and in-memory evidence handling. This verification used existing dependencies and required no database instance. |

The accounting deductions R and U follow from the controlled claim and session facts. The canonical result exposes G, W, B and resource facts. Visible rows carry no inferred availability, claimant, session or allocation identity.

Focused commands from the repository root:

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "(FullyQualifiedName~DiscoveryCapacityBatchTests|FullyQualifiedName~DiscoveryAvailabilityTests)&FullyQualifiedName!~Postgres" --verbosity quiet
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter "FullyQualifiedName~ParkingSearchProtectionTests.EligibleSitesUseOneCapacityReadPerFacilityBatch|FullyQualifiedName~ParkingSearchProtectionTests.SignedDeficitRemainsKnownZeroForPublicDiscovery" --verbosity quiet
```

Operations passed 64 and public HTTP passed 2, with zero failures or skips. Builds emitted existing compiler warnings and NuGet NU1900, NU1902 and NU1903 warnings. The package audit feed was unavailable for some projects.

### Facility producer handoff

1. For each tenant, site, category and requested instant or stay, attest complete ordinary category membership separately from complete authorized visible membership. Include registered IDs, exclusive CAR or MOTORCYCLE evidence, structural activity, applicable maintenance/restrictions and fixed backup designation. Report partial or unknown evidence explicitly.
2. Bind membership to the published configuration and the applicable model/asset revision and registered-ID mapping. Facility's current discovery reader validates CAR publication/configuration, omits incompatible rows and permits a CAR compatibility match on a multi-category declaration. The schema allows multiple categories per slot. The operational layout's contract version and prototype freshness value do not establish revision-bound coverage. [Discovery candidates](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoverySlotCandidateReader.cs) · [Eligibility](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/SlotEligibilitySql.cs) · [Compatibility schema](../../../scripts/database/microservices/02-facility-service-db.sql) · [Layout reader](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs)
3. Supply the observation times, coverage and reconciliation status for physical evidence. Facility's structural read time and Operations' evaluation time are independent. Facility owns the authorized floor/model join by registered ID, visibility, geometry and final backup masking. An unmatched structural object can remain visible without a calculated row. Private reservation and session correlation stays inside Operations. [SPARK-244 handoff](../../../docs/05-project-management/handoffs/SPARK-244-PR105-Facility-3D-Architecture-Handoff.md) · [Layout redaction](../../../src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Helpers/OperationalLayoutRedaction.cs)

Production integration awaits Facility evidence and separate transport review. Named motorcycle and pooled-capacity integration retain their existing decisions.

## 29 November 2026 — AV-E1a current CAR walk-in headroom submitted for review

The AV-20 checkpoint started at `416f243a73a8df9aaba68f17c1348abd0934a6e0`, one ahead of local origin tracking at `11c5882d9485c82e3175875acc643c34126ea140`. The initial index was empty and the supplied v0.6 decision record was untracked. Current CAR search and the seed preview now use separate walk-in headroom from the shared evaluator. Five compatible bays with one independently occupied protected bay yielded four distinct available bays and headroom for three. The isolated 57-bay HTTP fixture returned 56, 55 and 56 through occupation and verified departure. Interval and guarded reservation consumers retain their existing calculations.

Final focused groups passed 58 Operations, 49 public HTTP, 49 Facility-hosted shared/gate and nine chatbot cases, all with zero skips. The authorized temporary database container was removed. Gate enforcement is proposed separately; normal walk-in check-in can still create an unlocated session without a site headroom check. The [AV-E1a verification and gate review](../../../docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md) records exact commands, assumptions, open policy cases, file inventory and the independent AV-E2 design recommendation.

## 29 November 2026 — AV-E1 accepted, AV-D1 blocked on Facility evidence

At entry the feature branch and its origin tracking ref both pointed to `11c5882d9485c82e3175875acc643c34126ea140`. The index and worktree were clean. Facility production source has no delta since AV-A. Its candidate route validates CAR, filters CAR publications and compatibility, and supplies no guarantee that named bays exhaust site/category motorcycle stock. Operations already supports category-aware internal named calculations. The public motorcycle inventory count remains unknown where coverage is unproven; the existing published-closure zero is independent. No production code changed.

Two existing Operations category regressions and two public motorcycle HTTP regressions passed with zero failures or skips. No database or live stack ran for this checkpoint. The [v0.5 architecture continuation](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.5.md) records the source history, commands, performance limits and proposed staging inventory. The [Facility teammate handoff](../../../docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md) defines the owner guarantee, acceptance cases, proposed consumer sequence and independent AV-E2 decisions. Next action is Facility contract review and an AV-E2 scope/identity/freshness review for named CAR output. AV-D2 remains deferred.

## 29 November 2026 — AV-C gate closed and AV-E1 ready for architecture review

Both AV-B corrections were accepted. The initial database gate exposed an invalid session status in its concurrent test writer. The lead authorized the disposable PostgreSQL instance and the one-field fixture correction. The corrected nine-case gate passed, including both plate guards and late-payment reacquisition. Three additional database fixtures verified the per-site row limit, revision recovery, and current batch query counts. Public CAR search now uses the authoritative batch evaluator. The controlled HTTP fixture gave 56 generally available slots under protection and all 57 for an earlier compatible stay. The previous scalar result, readers, and count entry points were retired. The seed preview now uses the shared calculation.

The post-cutover runs passed 41 Operations, 49 public search, 21 Facility/shared evaluator and nine chatbot contract cases with zero skips. Groups overlap the gate. Manual Postman, installed data and frontend acceptance remain open. The temporary instance was removed. The [v0.4 continuation](../../../docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.4.md) records all commands, measurements, bounds, exact proposed file inventory and next checkpoint dependencies. AV-E1 is submitted for review. Motorcycle owner evidence and public resource projection remain separate checkpoints.

## Scope and baseline

The user accepted the source-backed enhancement plan and approved Enhancement A for implementation. The original four SPARK-272 checkpoints remain completed. Their 109 distinct automated passes were retained without re-execution. Local HEAD, upstream tracking ref and the verified remote branch tip were all `adb92d402da56ba47d19f085c3246f4dc8c07b24` before the enhancement edits. The entry worktree was clean. The user subsequently approved Enhancements A and B and authorized documentation-only Enhancement C. At the start of C, HEAD was `a90ef18e7` (the implementation commit), the branch was one commit ahead of its upstream, and only C documentation changes were pending.

## Enhancement A implementation

The public Operations search parses optional `keyword` and `sort`. Keyword trims outer whitespace, folds case and Vietnamese combining accents plus đ/d, matches published site names as literal substrings and has a 100-character post-trim limit. Filtering follows catalogue entry validation and precedes Facility candidate and Payment price reads. Sorting accepts `distance` (default), `price` and `availability`. Ranking occurs after existing filters and delivery freshness. Known zero ranks as known; null or stale ranks last. Distance and site ID break ties. The current and interval price fields remain Payment-owned, and the availability count remains the shared SPARK-273 result.

The protected cursor uses a v2 purpose, binds the normalized filter and sort, and carries the primary rank and a bounded digest for price or availability ranking. The digest covers ordered matching site IDs, primary rank values and distance only. Relevant live ranking changes return `409 SEARCH_CHANGED`. Default distance pagination retains its distance/site ID keyset behavior and no dynamic digest. Older protected cursors require a fresh search.

Touched production files are `DiscoveryHosting.cs`, `SearchFilter.cs`, `ParkingSearchHandler.cs`, `DiscoveryCursor.cs` and `DiscoveryCursors.cs` under the Operations service. Touched test fixtures are `SearchTestOwners.cs` and `SearchTestCapacity.cs`. Added `ParkingSearchEnhancementTests.cs`. No Facility, Payment, reservation admission, chatbot or frontend implementation changed.

## Verification and handoff

Enhancement A verification completed. The first focused run compiled the changed Operations API and passed 45/45, comprising four new enhancement tests and 41 directly affected parking-search HTTP regressions. Two further new tests were added for deterministic ties and keyword/category/radius combinations. The focused enhancement rerun compiled the changed API and passed 6/6 with zero failures or skips. These runs represent six distinct new tests; the four repeated enhancement cases and 41 existing regressions are counted once. The unchanged chatbot search owner-response checks passed 9/9. They were repeated because the search handler and cursor changed, and add no new distinct passes. The original 109-test baseline is retained. Cumulative distinct passing count is 115. `git diff --check` passed. Build output contained existing NuGet audit and CS9107 warnings.

The matching algorithm removes Unicode combining marks after FormD normalization and explicitly maps Vietnamese đ/Đ to d/D. The input limit is checked on the trimmed request before normalization. The cursor digest excludes observation timestamps, trace IDs and unrelated response fields. Price continuation remains valid after a capacity-only change; availability continuation remains valid after a price-only change. Tests directly exercised both cases.

Potential limitation: a price or availability change to any matching site invalidates the corresponding ranked continuation even if that site is outside the delivered page. This is deliberate for the bounded complete-result consistency check. A deployment invalidates earlier short-lived protected cursors. Runtime latency for a full 1,000-site re-evaluation is unmeasured and remains with performance acceptance. No material deviation from the approved A plan was needed.

Enhancement A was approved. Enhancement B's authenticated historical-origin read is implemented below. Enhancement C's documentation and handoff remain pending separate approval. Manual Postman, browser, runtime and performance checks remain deferred.

## Enhancement B implementation and verification

Operations adds `GET /api/me/discovery/last-booked-location` with the existing Driver role authorization and no-store response. The handler derives Account ID through `AdmissionActor.RequireDriver`, selects one reservation with a non-null `ConfirmedAt` and state `CONFIRMED`, `ALLOCATED`, `PARKING`, or `COMPLETED`, ordered by `ConfirmedAt` descending then reservation ID descending. The EF query is account scoped, no tracking, projects only site ID and confirmation time, and ends with `FirstOrDefaultAsync`. The database read completes before the Facility HTTP request. The query intentionally does not require `RequestId`: the approved historical selection predicates require genuine confirmation evidence and qualifying lifecycle state, and the existing schema allows successful legacy rows without that link.

Facility adds the private `GET /internal/discovery/v1/sites/{siteId}/location` read behind the existing Operations service JWT with dedicated `discovery:site-location:read` permission. It joins the current publication to an active, undeleted site and tenant, checks tenant attribution, and returns site ID, name and valid latitude/longitude. A missing publication or unusable location returns `data: null`; an inconsistent published tenant fails as a dependency error. Operations sends only the site ID, validates the returned contract, and distinguishes authoritative null from HTTP, authorization, routing and malformed-response failures. The public response carries only site ID, name, coordinates and `ConfirmedAt`. No search handler, reservation Saga, payment, schema or frontend changes were made for B.

Added Operations Application discovery records/interfaces/query/handler, `HistoricalBookingSiteReader`, `HistoricalLocationController`, and their existing DI/client integration. Added Facility Application discovery records/interface/query/handler, `PublishedSiteLocationReader`, `PublishedSiteLocationController`, a dedicated policy, and narrow legacy middleware exemption. Added `HistoricalLocationTests.cs` and `PublishedSiteLocationTests.cs`.

Facility API and Operations API builds passed. Facility focused tests passed 2/2 against disposable PostgreSQL, covering published/withdrawn/unusable site and dedicated private route authorization. Operations focused tests passed 3/3 against disposable PostgreSQL, covering confirmation ordering, ID tie-break, state filtering, Account isolation, empty fallback, owner response validation and no database writes. The additional Operations HTTP authorization test passed 1/1 for anonymous and wrong-role access. One directly affected existing Facility candidate-route authorization regression passed 1/1 because the shared internal-key middleware exemption changed; it is already in the baseline and adds no distinct pass. The retained A baseline is 115 distinct tests; B adds six new distinct passes for a cumulative 121. `git diff --check` passed. The initial sandboxed VSTest runs aborted before execution because the test host did not connect within 90 seconds; the same focused suites ran successfully outside the sandbox. These aborted runs add no passes.

Remaining limits: the existing Operations schema has only an Account index, not a composite Account/confirmation-time ordering index. The query returns one row but sorting large account histories has not been performance tested; no migration is authorized in B. Full cross-service runtime, Postman, browser, live chatbot, manual acceptance and performance work remain unverified. The fallback intentionally does not traverse older bookings when the latest qualifying site's current location is unavailable. No material deviation from the approved B direction was needed. Enhancement B stops here for review; Enhancement C documentation and handoff are ready to proceed only after approval.

## Enhancement C documentation and final handoffs

The user approved B and authorized C. No production or test source changed. Updated the existing API contract `docs/03-design/api/SPARK-272-parking-search.md` for complete search query/response behavior, literal Vietnamese facility-name keyword, three ranking modes and deterministic ties, v2 bound cursors and ranking restarts, plus public historical origin and private Facility location read. Updated the existing SPARK-272 Postman collection and local example environment: preserved requests 01–16 and added requests 17–32 for keyword, price/availability ranking, ranked pagination, changed-sort cursor, authenticated historical read, anonymous/wrong-role rejection and controlled Facility outage. Added blank token and cursor variables; no credentials or private signing keys were recorded. The manual guide supplies controlled-fixture prerequisites and the additional scenarios not represented by standalone requests.

Updated `docs/05-project-management/handoffs/SPARK-276-discovery-frontend.md` for Driver geolocation → historical → manual origin resolution, guest map, canonical request migration, filters/sorting/pagination, UI state distinctions, delayed-response precedence and real-slot SPARK-273 admission. Updated `docs/05-project-management/handoffs/SPARK-272-chatbot-search.md` to distinguish backend keyword/sort capability from unchanged chatbot parsing and distance-order checks. Updated `docs/04-testing/reports/SPARK-272-final-tester-handoff.md` to retain 109 original + six A + six B = **121 distinct passing automated tests**, with prior repeated regressions counted once. The B sandbox VSTest connection aborts are recorded separately from later successful isolated PostgreSQL tests.

Documentation-only checks: both modified Postman JSON files parsed; the collection contains 32 requests, no duplicate names, no missing environment references and no malformed method/URL/event structure; the new relative Markdown links resolve; the public and private route strings matched source; `git diff --check` passed. No build, automated test, Postman execution, browser, chatbot or performance acceptance ran during C. These remain NOT RUN with the tester/frontend owners. Known limits remain independent Facility/Operations snapshots, non-authoritative general slot update timestamps, bounded catalogue/candidate reads and five-second deadline, unsupported motorcycle pooled count, no hypothetical claim for unlocated walk-ins, ranked cursor restarts, and historical fallback's current-publication requirement, no older-booking traversal and unmeasured large-history ordering cost. No deviation from approved C scope was required. A and B are accepted; C is complete for user review and manual acceptance handoff. No staging, commit, push, reset, rebase, merge, Jira or PR action was performed in C.

## Unified availability AV-B — 28 November 2026

AV-A accepted. Lead authorized the shared domain/mapping slice and focused tests at 6745319901b637eb938e06d3b58973c22748fb60. Initial index and tracked worktree clean, v0.1 and SPARK-273 v0.8 untracked. See decision record v0.2 for AV-17–19, the approved sequence and external evidence gates. Current public discovery remains on its existing fact coverage.

### AV-B implementation and verification

Extended the existing Operations evaluator and mapping, preserved the scalar discovery and guarded entry points, and added named-resource target/result types and deterministic regressions. Public CAR protection activation needs AV-C and AV-E1. Named motorcycle discovery needs a complete Facility universe. Pool membership, occupancy and release evidence remain open with the owners.

Final validation commands from the repository root:

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-restore --nologo --filter "FullyQualifiedName~DiscoveryAvailabilityTests|FullyQualifiedName~ReservationPlateGuardTests|FullyQualifiedName~ReservationAdmissionBranchTests|FullyQualifiedName~LatePaidClaimReacquiresOriginalSlot"
dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-restore --nologo --filter "FullyQualifiedName~ReservationAvailabilityTests|FullyQualifiedName~ReservationGateUseCaseTests|FullyQualifiedName~ReservationEvaluationCheckpointTests|FullyQualifiedName~ReservationFirstSliceRuleTests"
git diff --check
```

Operations: 30 passed, 0 failed, 3 skipped. The skipped checks cover the guarded plate overlap/buffer and late paid reacquisition on PostgreSQL. SMARTPARK_QUOTE_TEST_DB was unset. Facility-hosted reservation domain, gate and evaluation suites: 64 passed, 0 failed, 0 skipped. Both focused projects built. During development, fixture writes to immutable terms failed compilation and were replaced with the production PrepareQuote factory. A precedence assertion initially expected a later slot conflict to outrank an earlier quota rejection. Separate same-boundary and cross-boundary cases now pass. Earlier runs are excluded from the final totals. Build output reported NU1900 audit connectivity, NU1903 AutoMapper advisories and existing CS9107 persistence-constructor warnings.

Status: AV-B implementation complete, awaiting review. No staging or commit. No schema, producer, query, public endpoint, dependency, gate workflow, Payment or frontend changes. The original untracked SPARK-272 v0.1 and SPARK-273 v0.8 inputs remain intact. There were no database, broker, live acceptance or performance runs. Next step is lead review before AV-C.

## AV-C preflight — 28 November 2026

AV-B committed at a095d3720598804eb687f83456b97d173c0ffa43. A read-only domain probe reproduced a guarded-admission regression at forecast expiry for a linked visit parked on a different slot without an effective allocation. See the v0.3 continuation for both outcomes, the parent-source comparison and narrow correction. AV-C conditional preflight awaits review. No production or public integration changes.

## 29 November 2026 — AV-B corrective slice, AV-C gate failed

The wrong-location case now gives SLOT_TIME_CONFLICT on A and allows B at the noon forecast boundary. Actual occupancy on B survives, and a fresh noon decision starts a new forecast. A finite OCCUPIED assignment naming a different session from the observed open visit on the same bay failed the reconciliation assertion at noon and 12:30. The matching-session control passed at both targets. Operations finished with 27 passing and two failing cases, Facility with 49 passing. The three historical PostgreSQL cases remain outstanding. The v0.3 continuation records the corrective files, commands and scope of the requested review. AV-C remains held at preflight.

## 29 November 2026 — second corrective gate passed

Both corrective slices passed their shared gate. The scoped Operations group passed 32 tests and Facility passed 49, with zero failures and skips. The intermediate fixture failure and exact command selections are in v0.3. The historical database verification remains outstanding. Internal AV-C retrieval is authorized.

## 29 November 2026 — internal AV-C implementation ready for architecture review

Both corrective gates passed and the internal AV-C batch reader is implemented. Final focused runs built both projects. Operations passed 43 with three new disposable database skips. Facility passed 54 with zero skips. The internal current fixture drops from 57 to 56 at protection start and preserves the earlier stay. Public search still uses the scalar adapter. See v0.3 for file inventory, exact test commands, historical database limitations, technical row bounds, source-derived query counts and the AV-E1 handoff. The working tree is unstaged.

## 29 November 2026 — AV-E1a.1 submitted for review

Branch `feature/SPARK-272-driver-view-parking-information-and-availability` and its local origin tracking ref both point at `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`. The starting index and tracked worktree were clean. The lead-supplied v0.7 decision record was untracked. AV-E1a is committed. The earlier AV-20 handoff retains its original fixtures and historical gate proposal.

AV-21 calculates signed W = G - R - U only for current named CAR capacity. Each independently occupied effective protected bay contributes at most one R across compatible successive bookings. Overlapping commercial stays on a relevant effective bay can invalidate W. An independent admitted CAR consumes one unit until identified accommodation, scan or departure. The evaluator uses reservation, allocation, session and category evidence internally. A confirmed linked admission before protection can independently consume capacity. Definitive cancellation with a released claim and no active pin also removes the entitlement as an explanation for that vehicle. Missing owners and contradictory correlations remain unknown even at G=0. The public handler floors known W to zero only for Driver presentation, retaining known closure and unknown. Facility, frontend, gate and reservation writers have no implementation changes.

### Verification

These commands built their affected test projects using restored dependencies. The Operations and search groups ran without a database connection. The results below are per group.

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryAvailabilityTests|FullyQualifiedName~DiscoveryCapacityBatchTests|FullyQualifiedName~DiscoveryCapacitySnapshotTests|FullyQualifiedName~DiscoveryCapacityVerificationTests|FullyQualifiedName~ReservationAdmissionBranchTests|FullyQualifiedName~ReservationPlateGuardTests|FullyQualifiedName~LatePaidClaimReacquiresOriginalSlot"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter FullyQualifiedName~ParkingSearch
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --filter "FullyQualifiedName~ReservationAvailabilityTests|FullyQualifiedName~ReservationGateUseCaseTests"
dotnet test tests/Services/SmartParking.IoTService.Tests --no-restore --nologo --filter FullyQualifiedName~SearchOwnerValidationTests
./scripts/seed-mvp-data.ps1 -Preview -ReferenceTime '2026-11-28T10:00:00Z'
git diff --check
git diff --cached --name-only
git status --short --branch --untracked-files=all
```

| Group | Passed | Failed | Skipped |
|---|---:|---:|---:|
| Operations domain, retrieval, admission and plate | 63 | 0 | 12 |
| Public search HTTP | 49 | 0 | 1 |
| Facility-hosted reservation and gate regressions | 49 | 0 | 0 |
| Chatbot owner response | 9 | 0 | 0 |

The Postman collection parsed and Node compiled all 50 event scripts. The historical 57-bay PostgreSQL/HTTP result remains at its previous verification level. The changed booking predicate and cancellation lookup have provider command and compilation coverage. Their real PostgreSQL execution, installed MVP, manual Postman and live client verification remain open. NU1900 audit connectivity warnings occurred. Source inspection shows the same bounded fact query families and repeatable-read transaction. The current reader can include more owner rows and invoke existing conditional historical recovery when their evidence requires it. The earlier sparse current measurement was six SELECTs at 1, 10 and 100 sites. There is no new load or memory measurement.

The verified offline preview at T gives current 43, 56, 39, 42, unknown for MVP-01 through MVP-05. The T+5h interval gives 45, 4, 2, 0, 4. MVP-04 has G=43, R=0 and one active unlocated CAR with a unique open plate, no reservation and no allocation. The physical ledger attributes every seeded occupied ID to a scan. Its interval zero is quota-limited. A single-bay seed check now reads G for that bay. Interim seed checks exposed the earlier site-W/single-bay confusion and an optional allocation-session key under PowerShell strict mode. Both were corrected before the final preview.

### Revised AV-E2 disposition

Use the existing `DiscoveryCapacityResult.Calculation` and its `ResourceAvailability` rows as the internal seam. Do not introduce an unused result/mapper pair. The smallest next Operations slice, once Facility provides an agreed sample manifest, is to extend `DiscoveryCapacityScope.cs` to distinguish complete ordinary and visible membership, adapt `DiscoveryCapacitySnapshot.cs` at the existing batched caller, and exercise it in `DiscoveryCapacityBatchTests.cs`. Verify that adding visible exclusions and filtering floors preserve same-evidence site totals, including null and signed W. No private transport or client implementation is approved. Keep actual and projected occupation, protected/allocated/commercial/unpaid facts, backup, eligibility, reconciliation, known/null overlays and whole-stay results independent.

Facility should attest exclusive category, publication-to-asset and ID mapping, complete visible and ordinary membership, physical freshness, temporal restrictions and redaction. Its current CAR compatibility predicate can accept multi-category declarations. Facility composes an authorized selected-site layout using one bounded Operations read and joins by registered ID and proven revision. Frontend selects current/point/stay, discards stale or mismatched responses, uses independent presentation channels, and reads G, current W or interval B for the applicable purpose. An authorized Operator may eventually receive signed W. Public disclosure remains provisional. Mandatory AV-E1b is withdrawn. Turnaround finances, warning/acknowledgement, recovery, fines and settlement are separate work. Named motorcycle evidence and pooled capacity remain deferred.

### Proposed staging inventory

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
docs/05-project-management/decision-log/deferred-and-implementation-register.md
docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md
docs/05-project-management/handoffs/SPARK-276-discovery-frontend.md
scripts/seed-mvp-data.ps1
src/Services/OperationService/SmartParking.OperationService.Application/Discovery/DiscoveryCapacityScope.cs
src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs
src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs
src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs
src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacitySnapshot.cs
src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryFactBatchQuery.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityBatchTests.cs
tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityVerificationTests.cs
tests/Services/SmartParking.UserService.Tests/ParkingSearchProtectionTests.cs
```

The supplied `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.7.md` is separate lead-authored input, available for inclusion by the lead. No files staged or committed.

Proposed commit summary: `fix(discovery): calculate signed current CAR headroom [SPARK-272]`

Proposed body: Deduplicate compatible protected entitlements by effective occupied bay and reconcile independent admitted sessions across scans and releases. Preserve signed operational headroom, the nonnegative Driver projection and commercial reservation semantics. Align fixtures, seed expectations and advisory gate guidance with AV-21.

## AV-E1a.1 PostgreSQL closure gate — submitted for lead acceptance

The lead authorized exactly one temporary PostgreSQL instance and two focused fixtures. Before this gate HEAD and its local origin tracking ref were both `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2` on `feature/SPARK-272-driver-view-parking-information-and-availability`. The index was empty, 23 tracked AV-E1a.1 files had unstaged changes, and the supplied v0.7 decision was untracked.

### Isolation and setup

Used the existing local `postgres:16-alpine` image `sha256:aa6cb33cf4c19c765cefcf48d96176258800870a9a1e930ad126200f9d825139`, with `--pull=never`, `--tmpfs /var/lib/postgresql/data`, and Docker-assigned `-p 127.0.0.1::5432`. Container `spark272-ave1a1-pg-c12e1075ae19` had ID `7b5898109f645067ac590267f1cae73b8beac25c4514e2e2d3a65fa9fe38da17`. Checked image, ID, name, running state, loopback binding `127.0.0.1:51857`, tmpfs, TCP readiness, and `SELECT current_database()` returning `spark272_ave1a1_gate` before initialization. Loaded `scripts/database/microservices/03b-reservation-operations-service-db.sql`, then `scripts/database/seeds/03b-reservation-policy-defaults.sql`, through container-local `psql -X -q -v ON_ERROR_STOP=1`. Scoped the generated password and `SMARTPARK_QUOTE_TEST_DB` to disposable processes, restoring their previous environment values in finally blocks.

### Executed tests

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter 'FullyQualifiedName~DiscoveryCapacityBatchTests.Postgres|FullyQualifiedName~DiscoveryCapacityVerificationTests.Postgres|FullyQualifiedName~DiscoveryCapacitySnapshotTests.FacilityPhysicalStateAndLocatedSessionMustAgreeForExactCount|FullyQualifiedName~DiscoveryCapacitySnapshotTests.ReaderUsesOneReadOnlySnapshotWhileAnotherWriterCommitsQuota|FullyQualifiedName~DiscoveryCapacitySnapshotTests.IntervalLoadsClaimsInProspectiveBufferAndLeavesWriterReadsGuarded|FullyQualifiedName~ReservationPlateGuardTests.SameSiteOverlapsSerializeAndPhysicalVisitsDoNotCreateReservationConflicts|FullyQualifiedName~ReservationPlateGuardTests.PlatePredicateUsesAcceptedBufferAndStopsCountingUnpaidHoldAtH|FullyQualifiedName~QuoteBookingDatabaseTests.LatePaidClaimReacquiresOriginalSlot' --logger 'console;verbosity=normal'
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter 'FullyQualifiedName~ParkingSearchProtectionTests.PublicCarCountUsesAcceptedProtectionAndKeepsEarlierStaysBookable' --logger 'console;verbosity=normal'
```

| Group and methods | Previously skipped passed | New passed | Failed | Skipped |
|---|---:|---:|---:|---:|
| DiscoveryCapacityBatchTests — PostgresFiltersCommercialHoldsAndKeepsUncertainProtectionAndFiniteOwners, PostgresUsesOneSnapshotAcrossTwoSitesWhilePhysicalStateChanges, PostgresReadsAcceptedLookaheadAndIsolatesTwoTenantsAndPhysicalEvidence | 3 | 0 | 0 | 0 |
| DiscoveryCapacitySnapshotTests — FacilityPhysicalStateAndLocatedSessionMustAgreeForExactCount, ReaderUsesOneReadOnlySnapshotWhileAnotherWriterCommitsQuota, IntervalLoadsClaimsInProspectiveBufferAndLeavesWriterReadsGuarded | 3 | 0 | 0 | 0 |
| DiscoveryCapacityVerificationTests — PostgresBoundsEachFactFamilyBeforeMaterializationAndIsolatesOverflow, PostgresHistoricalProtectionAndMissingEvidenceStayWithinOwnerScope, PostgresCurrentBatchCommandCountsAcrossRepresentativeSizes, PostgresAv21LinkedAdmissions, PostgresAv21LinkedOwnerOverflow | 3 | 2 | 0 | 0 |
| ReservationPlateGuardTests — SameSiteOverlapsSerializeAndPhysicalVisitsDoNotCreateReservationConflicts, PlatePredicateUsesAcceptedBufferAndStopsCountingUnpaidHoldAtH | 2 | 0 | 0 | 0 |
| QuoteBookingDatabaseTests — LatePaidClaimReacquiresOriginalSlot | 1 | 0 | 0 | 0 |
| ParkingSearchProtectionTests — PublicCarCountUsesAcceptedProtectionAndKeepsEarlierStaysBookable | 1 | 0 | 0 | 0 |

Operations selected 14 and public HTTP selected one. All passed on the first configured run. No production corrective change was required. The builds emitted NU1900 audit-feed connectivity warnings and NU1902/NU1903 package advisories for MessagePack, AutoMapper and SignalR.StackExchangeRedis. The public test host logged malformed-token diagnostics during successful anonymous endpoint assertions.

### PostgreSQL evidence

The new admission fixture writes real reservations, sessions and a historical policy revision and calls DiscoveryCapacityBatchReader.ReadAsync for each state. Direct booking reads exclude the eight-hour-ahead reservation on the ordinary four-hour window and select its exact ID when it owns an admitted session. The reader returns G=5/U=1/W=4. The corresponding cancelled owner is absent without the admitted-owner key and selected as CANCELLED with the key. It contributes no claim, leaving G=5/U=1/W=4. An in-window linked entrant gives G=4/R=0/U=0/W=4. A valid historical reference recovers that same result. A missing revision makes G and W unknown. Independent foreign-tenant and foreign-site owners each leave G=5 and W unknown. PostgreSQL enforces a reservation FK on parking sessions, so a dangling owner ID remains covered by the earlier domain test. No constraint was disabled.

Five empty bays give W=5. An unlocated motorcycle leaves W=5. Adding an independent unlocated CAR gives G=5/R=0/U=1/W=4. A possibly occupied excluded bay leaves G=5 and W unknown until its occupant is identified. Locating the motorcycle on that excluded bay restores W=4. Scanning the CAR onto an ordinary bay gives G=4/R=0/U=0/W=4. An independent protected claim on that bay gives G=4/R=1/U=0/W=3. Three further independent CARs give W=0 and four give W=-1. Verified departures leave the empty protected bay excluded, G=4/W=4. R and U are determined from the controlled facts; the canonical result exposes G, W and resource rows.

At 2,048 successive protected bookings on one bay, the read is complete and returns G=0/W=0. The ordinary query still selects 2,048 after one unlocated admission, while the linked-owner query selects 2,049 including the cancelled owner. The reader suppresses the overflowing site's calculation; the control site returns G=1/W=1 in both batches. The existing PostgreSQL regression observed six SELECTs for each sparse current batch of 1, 10 and 100 sites. The isolation fixture also verified a read-only repeatable-read transaction across a concurrent writer commit. Loaded latency and peak memory remain unmeasured.

Real Operations PostgreSQL plus synthetic Facility/Payment responses produced 57 outside protection, then 56 with empty protection, 55 with independent occupation, and 56 on departure during protection. Earlier and zero-buffer adjacent stays gave 57. A one-minute overlap gave 56. Missing accepted evidence gave null and availableOnly excluded the result. Guarded plate, buffer, hold-deadline, interval and late reacquisition cases passed. Prior domain signed -2, successive-entitlement deduplication, public deficit-flooring, ranking/cursor and chatbot tests retain their recorded verification levels. MVP-04 W=42 remains offline evidence. No installed environment or manual acceptance was exercised.

### Cleanup and disposition

Removed only the captured container ID and confirmed it absent. All 27 pre-existing container IDs, names and states and the 47 pre-existing volume names matched the before-run inventory. The test connection variable was unset after execution. All schema and test writes targeted the disposable database.

The gate changed only `tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacityVerificationTests.cs` (two PostgreSQL fixtures) and this session (evidence and staging inventory). The combined proposed staging list above now includes the verification file. The final index is empty with 24 modified tracked files. The lead-supplied v0.7 decision remains untracked. An additional untracked file, docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff.md, appeared during the gate. This gate did not create or edit it and excludes it from the staging proposal. No Git mutation or external task update was performed.

Proposed commit summary: `fix(discovery): calculate signed current CAR headroom [SPARK-272]`

Proposed body: Deduplicate protection by effective occupied bay and account for independently admitted vehicles across scans, releases and departure. Preserve the public nonnegative projection and guarded reservation semantics. Verify linked-owner retrieval, scoped overflow, historical policy and the public protection lifecycle against disposable PostgreSQL.

AV-E2a is ready for lead review once Facility provides the membership and revision evidence described above. Reuse DiscoveryCapacityResult.Calculation, extend DiscoveryCapacityScope.cs for distinct ordinary and visible membership, adapt DiscoveryCapacitySnapshot.cs and cover that boundary in DiscoveryCapacityBatchTests.cs. Adding visual rows or filtering floors preserves same-evidence site totals. New authoritative evidence may resolve uncertainty. Implementation and transport remain pending.
