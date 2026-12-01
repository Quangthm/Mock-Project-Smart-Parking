# SPARK-272 enhancement session — 2026-11-27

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
