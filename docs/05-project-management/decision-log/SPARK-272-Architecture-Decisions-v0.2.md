# SPARK-272 — Unified availability decision record v0.2

**28 November 2026 · AV-A accepted · AV-B implemented and awaiting architecture review.** This revision carries forward AV-01 through AV-16. The historical v0.1 record below preserves the original source references, implementation history and acceptance cases. Its pending AV-A status, open G01/02 overlay and evidence questions, sequence and next action are superseded here.

## Accepted source baseline

The feature branch and its origin tracking ref matched 6745319901b637eb938e06d3b58973c22748fb60. Local develop cbcd29d8a94c6eef748ba321a6e96d313d151309 was the merge base (feature +12). Against origin/develop c1343a489ae603ac9d886d8096c4027e1b20c800 the feature was +12/-9. The index and tracked worktree were clean. The two untracked inputs were this record's predecessor and the SPARK-273 v0.8 record. AV-A established local source behavior only. It did not run a database or measure latency. The normal successful Operations path opens one read-only repeatable-read transaction with 6 SELECTs for current or 8 for interval per site, plus SET and transaction control. At 100 eligible sites that gives 600 or 800 SELECTs. The offline 57 versus expected 56 current CAR case remains a public integration regression.

## Approved amendments

- **AV-17.** Preserve actual and projected occupancy, effective commercial commitment, live unpaid hold, advance protection, allocation, fixed backup and eligibility separately. Deduplicate physical resources when counting. Active protection displays PROTECTED. An effective usable assignment can display RESERVED while a later protection remains present. When that assignment ends the later protection still applies. An unrelated occupant or reaching the allocation lead does not prove usability. Preserve October 27 protection-first behavior. A confirmed 10:15–12:15 stay with four-hour accepted protection first blocks ordinary use at 06:15. A 07:00–09:00 stay and zero-buffer adjacency at 10:15 remain commercially compatible. Check positive buffers once.
- **AV-18.** Reviewed quotes consume nothing. A positive pending hold blocks incompatible commercial stays while live at decision time and has no confirmed advance overlay. At H its ordinary effect ends even before persisted expiry. Confirmed positive and confirmed zero-deposit entitlements qualify immediately independently of financial receipt linkage. Respect effective ALLOCATED/PARKING entitlement facts and release terminal claims.
- **AV-19.** Prefer the valid accepted resolved protection value, then recoverable authoritative accepted revision. Missing material evidence yields unknown. A malformed or missing positive H creates no indefinite right. Preserve guarded legacy behavior. No backfill, assumed duration or deadline. Historical revision reads belong in AV-C.

Actual scan corroboration of effective replacement survives forecast expiry. Finite assignment tails retain their own interval. Ordinary occupancy projection ends at evaluation time plus effective validity, including zero. Evaluation never releases physical occupancy. Preserve conflicting and orphan evidence. Keep the commercial overlap and plate guard predicates independent of advance protection. Select policies by purpose and avoid blocking a general read on unrelated booking policies.

## Delivery and approval gates

| Stage | Status and condition |
|---|---|
| AV-A | Accepted by architecture reviewer and lead. |
| AV-B | Implemented within its checkpoint authorization. Final focused runs passed 94 tests and skipped 3 disposable PostgreSQL cases. Unstaged, awaiting lead review. |
| AV-C | Separate approval for protection-aware lookahead, accepted revision recovery, purpose-specific policy reads, bounded multi-site facts and indexed snapshots. |
| AV-E1 | Correct public CAR counts once complete facts are supplied. Verify MVP-02. |
| AV-D1 | Facility must provide complete category-aware named inventory, sharing, temporal eligibility, fixed backup and observation evidence. |
| AV-D2 | Blocked on independently countable pools, disjoint membership or a rollup definition, correlated occupancy/commitments and authoritative release. Floor and child zone may describe the same stock. Primary-category layout metrics omit shared and unlocated occupation. |
| AV-E2 | Agree reusable resource output with Facility/frontend owners. |
| AV-F | Separately approved integration, performance measurement, documentation, Postman and handoffs. |

Architecture approval does not authorize subsequent checkpoints. AV-B leaves public discovery retrieval, plate predicates, gate enforcement, admission/payment workflows, schema, caching, workers, Facility, frontend, allocation and pooled arithmetic outside its scope. Next action is architecture review of AV-B. AV-C requires its own authorization. A staged rollout must provide complete owner evidence before activating the new general calculation.

## AV-B implementation evidence

The Operations domain and application mapper now expose current point, future point and whole-stay named-resource results. Production search still uses the overlap-only CAR adapter. Guarded admission and physical scan retain their entry points. The resource result keeps observed occupancy, target occupancy, commercial and unpaid claims, advance protection, effective assignment, backup, eligibility, reconciliation and presentation overlay separate. A wrong scan can fence a decision while an independently known assignment remains visible. General protection is independent of commercial quota and the accepted buffered interval.

Final focused runs on this worktree: Operations 30 passed, 0 failed, 3 skipped. Facility-hosted reservation domain/gate regression selection 64 passed, 0 failed, 0 skipped. The isolated Operations PostgreSQL setting was absent. No new latency, live public search, broker, pool, 3D or manual acceptance evidence was collected. Historical revision recovery and complete target-time Facility evidence remain dependencies. See the active SPARK-272 session for the commands and intermediate test corrections.

## Revision history

v0.2, 28 November 2026. Accepted AV-A, incorporated AV-17–19 and approved only AV-B. See the retained v0.1 history below.

---

## Retained historical record (v0.1)

# SPARK-272 — Approved Availability Architecture & Business Decisions

**Consolidated decision record · v0.1 · 28 November 2026**  
**Status:** Original SPARK-272 discovery implementation and Enhancements A–C are completed and committed. A separate **availability-engine correction/refactor** is now architecture-approved: reservation protection, rolling occupancy projection, category-specific CAR/MOTORCYCLE availability, named-slot and authoritative pooled resources, current/future-point/whole-interval evaluation, shared aggregate and resource results, bounded batched reads and request-scoped indexed snapshots. **Refactor Checkpoint A is current: read-only investigation prompt prepared; report not yet received. No production implementation is authorized by this record.** Exact lifecycle mapping, policy evidence, Facility dependencies, internal/public contracts and file-level implementation plan remain subject to review. No cross-request cache, persistent availability table or projection worker is approved.

**Repository:** https://github.com/Quangthm/Mock-Project-Smart-Parking  
**Working branch:** `feature/SPARK-272-driver-view-parking-information-and-availability` (base `develop`).  
**Jira:** https://mangamanagement.atlassian.net/browse/SPARK-272  
**Related:** [SPARK-273 reservation lifecycle](https://mangamanagement.atlassian.net/browse/SPARK-273), [SPARK-276 frontend discovery](https://mangamanagement.atlassian.net/browse/SPARK-276); Facility capacity and 3D model integration belong to the responsible teammates.  
**Companion record:** `SPARK-273-Architecture-Decisions-v0.8.md` (26 November 2026). It is a historical architecture baseline, not an assertion that its then-current checkpoint is still pending. Preserve its applicable reservation invariants and later explicit amendments.

> **Priority of authority:** The latest explicit user decisions supersede conflicting earlier proposals and legacy implementations. Existing approved domain rules remain binding unless explicitly superseded. Report material conflicts rather than silently inventing a rule. Architecture approval is not approval of an exact implementation, schema, contract or infrastructure change.

## 1. Context, roles and boundaries

The user is the project lead and retains business-rule approval, code review, Git control and manual functional acceptance. ChatGPT acts as architecture reviewer, technical advisor, business-rule reviewer and coding-agent supervisor. The implementation agent works in the local repository, subject to checkpoint approval. Neither reviewer nor implementation agent should reopen accepted work without a concrete regression or a new user request.

**Scope:** OperationService's reusable calculation engine and necessary fact reads, SPARK-272 aggregate discovery integration, backend resource-level results suitable for teammate integration, shared SPARK-273 regression verification, and focused documentation/Postman handoffs. Correct the currently missing protection calculation and make occupancy projection semantics explicit and reusable.

| Owner | Responsibility |
|---|---|
| Operations (user scope) | Reservations, local commitments, allocations, parking-session facts, policies, quotas, authoritative availability and resource-state calculation |
| Facility teammate | Parking structure, compatibility, registered resources, configured capacity pools, backup designations, eligibility/maintenance evidence, physical slot-state authority, mapping calculated data to 3D model objects |
| Frontend teammate (SPARK-276 and relevant UI scope) | Time and vehicle-type selection, API integration, labels/legends, refresh/reconnect behavior and rendering |
| Payment teammate | Authoritative prices, orders and financial settlement; no new responsibilities for this engine |
| Chatbot teammate | Existing search integration; new language parsing or ranking behavior only under separate task |

**Excluded:** Actual allocation/reallocation algorithm and scheduling, physical scan producer redesign, gate/check-in/check-out workflow redesign, wrong-parking fines, maintenance reconciliation D08, frontend/3D implementation, historical reconstruction, motorcycle reservation creation, new distributed coordination, and broad legacy cleanup. Identify dependencies or defects in these areas; do not silently fix them within this scope. Narrow changes needed to preserve shared calculation correctness must appear in the exact reviewed plan.

## 2. Approved decisions (AV-01–AV-16)

These decisions consolidate the user's explicit approvals on 28 November and the preceding agreed architecture. The detailed API/type shapes and checkpoint implementation inventory are still proposals.

### AV-01 — Ownership and one reusable engine [CONFIRMED DIRECTION]

- Extend/refactor existing `ReservationAvailability` and related fact/query types rather than create another competing availability calculator. Keep pure deterministic domain calculation separate from Application orchestration and Persistence/Infrastructure reads.
- All supported consumers use the same underlying normalized facts and constraint semantics. The engine may have purpose-specific operations or internal named-slot/pool logic; "one engine" does not mean identical predicates for general availability, booking admission and physical safety.
- Do not duplicate calculations in Facility, frontend, 3D model or chatbot. Facility remains authority for its own facts, not the owner of reservation protection or occupancy projection rules.
- Preserve existing dependency direction and single named C# type per file; avoid speculative interfaces or classes for each diagram box.

### AV-02 — Time-aware evaluation modes [CONFIRMED DIRECTION]

- **Current point:** target equals authoritative evaluation time. Use actual current occupancy and currently applicable protection, commitment, backup and eligibility facts. Advance-booking quota does not reduce general current availability.
- **Future point:** target is later than evaluation time. Calculate resource state and general availability at the selected time using current authoritative facts and projected occupancy. Do not treat target as the time of observation. Do not automatically apply advance-booking quota to general future-point availability.
- **Interval:** evaluate the entire requested half-open stay and applicable buffered commitment. Determine whether one compatible named resource remains suitable throughout; apply applicable category-specific reservation quota and existing booking-window rules. Distinguish interval bookability from point-in-time general availability.
- Existing admission/reacquisition and physical guard consumers retain their approved purpose-specific semantics (AV-08). Do not introduce an implicit default stay duration for current/future-point views. Historical reconstruction from current facts is not supported.
- Target/time validation and owner evidence coverage must be explicit. Reuse existing search limits for existing interval API; any new point-query contract/limits require source-backed review rather than fabricated intervals or client-clock authority.

### AV-03 — Reservation protection window [CONFIRMED]

- Effective `RESERVATION_PROTECTION_WINDOW` (documented default 4 hours / 240 minutes) is a business policy, distinct from distributed claim/token mechanisms removed in SPARK-273.
- `protectionStart = reservationStart - effectiveProtectionWindow`. A physically empty slot with an applicable upcoming reservation whose protection is active does not contribute to ordinary general availability. Example: at 12:00, reservation 15:00–17:00, P=4h -> slot is physically AVAILABLE + PROTECTED, generally unavailable.
- Protection does not establish actual occupancy, allocation, entitlement fulfillment or an exact-slot guarantee. It can coexist with another vehicle's actual occupancy; never displace the occupant. Verified departure may leave an empty but still protected slot.
- Calculate protection from authoritative applicable claims and policy, not a client timer, mutable synthetic status or hardcoded constant. Include future reservation facts whose protection intersects the requested target. Exact start equality is proposed inclusive (consistent with the formula); verify detailed canonical rule and report any contradiction. Exact end, lifecycle mapping, hold treatment and policy revision source remain Checkpoint A items.
- General availability excludes applicable protected resources. **Protection does not automatically invalidate legitimate non-overlapping reservation intervals** (user explicitly approved). Do not subtract P from `ExpectedStartTime` in the common commercial demand or expand the quota/plate-conflict window.
- Keep ordinary protection, fixed backup, actual occupancy and temporal reservation commitment as independent constraints. No dynamic backup counts or anonymous reservation matching are authorized.

### AV-04 — Occupancy validity timespan [CONFIRMED]

- Effective `OCCUPANCY_VALIDITY_TIMESPAN` (documented default 4 hours / 240 minutes) is a rolling prediction horizon: `projectedOccupiedUntil = evaluatedAt + effectiveOccupancyValidityTimespan`, unless newer authoritative evidence changes the facts earlier.
- Anchor to authoritative evaluation time, not original entry time, selected future target time or last generic slot update. Re-evaluation while a vehicle remains physically present establishes a new rolling horizon. Do not relabel old/stale observations as fresh merely because a new calculation runs.
- An actually occupied slot remains physically occupied now, irrespective of elapsed parking duration. Verified departure or another approved authoritative physical transition is necessary to release it. Never close a session, release a slot, clear a claim or fabricate `ExitTime` because the projection horizon passes.
- **After the horizon, a current visit ordinarily stops blocking projected availability** (user explicitly approved). Preserve actual observed state and other effective reservation/allocation/restriction constraints. Any resulting vacancy is projected, not verified physical departure, and is never a guarantee.
- Current implementation uses `at >= horizon` as its cutoff; preserve the documented half-open approach subject to boundary verification. Review reservation-linked allocations and visits without allocations: their genuine commitments may continue to block availability, but reservation linkage does not itself prove future physical occupancy. No artificial infinite walk-in allocation.
- Current physical scan/entry safety must never use projected vacancy to authorize physical occupation. Separate actual observation evidence, projected occupancy and general/interval availability in result semantics.

### AV-05 — Independent state dimensions and distinct resource accounting [CONFIRMED DIRECTION]

- Maintain separate physical observation, projected occupancy, reservation/protection state, Facility eligibility/restrictions and calculated availability. Reuse existing mutually exclusive reservation/protection overlay vocabulary where supported; internally retain enough separate facts to explain the decision. Preserve actual versus expected slot distinction.
- A resource can be `OCCUPIED + PROTECTED` or `OCCUPIED + RESERVED` without implying the occupant is the reservation holder. Fulfillment requires authoritative linkage. Do not overwrite expected assignment to conceal actual parking elsewhere.
- Union overlapping occupied/protected/allocated/reserved/backup resource coverage. A booking, effective allocation and linked visit are not three independent capacity deductions. Independent occupants and independent claims remain distinct even when they affect the same resource.
- When effective reassignment replaces A with B, use B for that reservation's effective claim during the applicable interval, preserve historical A, and evaluate A independently. A finite allocation tail may legitimately outlast its booking. Resolve actual conflicting evidence conservatively; do not weaken reconciliation just to return a count.
- A quote/review creates no capacity hold. A live pending-payment hold is a real temporary commitment but not confirmed reserved capacity. At exact H, an ordinary unpaid hold no longer blocks by business rule even if durable expiry processing is delayed (SPARK-273 D05a/D07c). Do not resurrect expired, cancelled, invalidated or released entitlements. Establish how pending holds contribute to advance protection before implementing that detail.

### AV-06 — Vehicle type as a required calculation dimension [EXPLICITLY CONFIRMED]

- Support `CAR` and `MOTORCYCLE` availability independently for the requested category. A positive CAR count is not proof of motorcycle availability (and vice versa). Use category-compatible resources and applicable category-specific capacity, quota and restrictions; do not merely filter a combined count after calculating it.
- Preserve tenant/site/resource isolation. Do not ignore actual physical conflicts on a shared named resource because the occupant's vehicle type differs; category compatibility and physical exclusivity are separate checks. Preserve nonoverlapping resource sets and owner-defined sharing rules; do not convert a car space into an assumed number of motorcycle spaces.
- **Do not expand motorcycle reservation creation.** SPARK-273 remains specific-slot CAR booking. Supporting motorcycle discovery/projection does not create a new order, quote, hold or entitlement path. Existing legitimate commitments/history must still be handled where applicable.

### AV-07 — Named-slot and authoritative pooled capacity [EXPLICITLY CONFIRMED]

- Support named slots and authoritative capacity pools as applicable for each vehicle type. Do not assume every car has a named slot or every motorcycle uses a pool; establish actual configured model from owner facts. Named-slot calculation may be reused for either category when evidence permits.
- Named-slot resources have stable actual identities. Evaluate compatible, eligible resource identities, distinct constraints and whole-interval compatibility. Unlocated walk-ins do not create hypothetical named-slot demands or artificial reservation allocations (SPARK-273 D04c). Preserve independent physical/gate capacity safeguards.
- Pool results use real pool identity, authoritative total units, distinct occupied/committed/restricted units and complete scope/correlation evidence. Never fabricate individually addressable motorcycle slots, add overlapping parent/child pools, assume counters are complete, or treat a commercial quota as physical capacity. Unlocated session treatment for pools must be established from actual pool membership/ownership and writer semantics, not copied from the named-slot rule.
- Fixed backup remains separate from dynamic protection. Preserve slot-specific designated backup exclusion under applicable policy. SPARK-273 D04 excludes dynamic backup counts and anonymous spare-capacity demands; pooled support does not reintroduce them. Any pool-specific backup or sharing semantics require authoritative evidence and reviewed rules.
- **Missing Facility evidence is a dependency, not permission to guess.** Produce an exact handoff to Facility teammate; unsupported or incomplete capacity remains unknown rather than fabricated zero or positive count. Implement the supported path without blocking it on an unrelated missing producer if the approved checkpoint allows this. Do not claim complete motorcycle integration until the actual producer/evidence path is established.

### AV-08 — Preserve SPARK-273 reservation and physical invariants [CONFIRMED]

- One concrete compatible CAR slot per accepted quote/hold/reservation; scope selection only discovers/suggests a slot before quote issuance. Immutable QuoteId-only offer; no silent slot substitution/repricing and no reintroduced QuoteVersion/FacilityVersion or cross-service admission token.
- Same effective slot + overlapping accepted buffered interval conflicts. Same canonical plate + same site + overlapping effective commitments conflicts independently of physical sessions; cross-site future overlaps allowed. Adjacent half-open intervals with zero buffer remain permitted under other approved rules. Preserve applicable genuine commercial quota; do not reintroduce arbitrary parent/topology spare-capacity checks or mixed-scope hypothetical assignment.
- Use the accepted buffer, default 0, in effective interval `[start,end+buffer)`. Do not apply it twice if `ClaimEndTime` already includes it. Buffer is not physical occupancy or paid time. Preserve effective allocation precedence and finite tails.
- Final guarded admission/reacquisition uses relevant local facts and first-write-wins. Discovery remains read-only, not a lock or booking guarantee. A valid live paid hold confirms locally without rechecking availability or owner eligibility; ordinary late reacquisition before T reuses the local evaluator with current effective occupancy projection and accepted interval/buffer. At/after T no late unconfirmed entitlement. Preserve zero-deposit immediate confirmation and asynchronous receipt-only linkage. No Payment or Saga redesign.
- Gate arrival is not slot occupation: a valid reservation may enter without allocation; actual physical scan records the observed location, which may differ from expected assignment. No artificial walk-in allocation or `DateTimeOffset.MaxValue` session end. Current physical exclusivity, verified departure, site and authorization safeguards remain independent of the projection horizon.
- Do not silently add protection-based scan rejection that conflicts with the approved explicit/manual/random slot-scan demonstration or unlocated walk-in risk. Trace actual consumers, document the exact approved guard and escalate genuine ambiguity. The physical scan producer and wrong-parking workflow remain outside this task.

### AV-09 — Aggregate and per-resource results from the same calculation [CONFIRMED DIRECTION]

- Build one canonical calculation result, from which site/category aggregate and resource/pool-level projections can be derived. Do not run two different business-rule implementations to calculate a search count and a 3D view.
- Current/future-point named-slot count equals generally available compatible identities for the same facts, policy, target and purpose (when evidence is complete). Interval count may be lower than individually compatible resource count because of applicable commercial quota. Pooled units are not individual slot markers.
- Expose observed physical state separately from estimated target-time occupancy and reservation/protection overlay. Preserve unknown/stale/inconsistent outcomes, reason and observation times; do not leak private actor/plate/session/reservation identities in public output.
- Existing public `GET /api/parking-search` should retain its appropriate aggregate response; do not append every slot to every search result. Resource-level output is an Operations-owned reusable calculation surface; exact existing interface reuse/new integration contract is to be reviewed. No automatic approval of a new endpoint.

### AV-10 — Effective policies and evaluation timestamps [CONFIRMED PRINCIPLE; DETAILS OPEN]

| Policy | Documented default | Responsibility |
|---|---|---|
| `RESERVATION_PROTECTION_WINDOW` | 240 minutes | Upcoming reservation protection |
| `OCCUPANCY_VALIDITY_TIMESPAN` | 240 minutes | Future projection of current occupancy |
| `ALLOCATION_LEAD_TIME` | 60 minutes | Allocation timing, not protection or projection |
| `INTER_BOOKING_BUFFER` | 0 minutes | Commercial commitment separation |
| `PAYMENT_HOLD_DURATION` | 5 minutes | Unpaid positive hold H, capped by T |

- Resolve authoritative Admin defaults/bounds and permitted Owner/site overrides through existing Operations policy authority. No new policy system, implicit default, invented override bounds or conflation of zero and missing. Verify actual seed/default and invalid configuration behavior.
- Accepted transaction terms and applicable policy context are immutable where required. Proposed interpretation: accepted protection context for existing entitlement where authoritative, current effective site occupancy horizon for new general projections, accepted buffer for existing claims. Checkpoint A must prove available persisted evidence and canonical semantics; do not introduce new columns or reservation versioning by implication. For pre-T late reacquisition, current effective occupancy horizon is explicitly required by SPARK-273 D05.
- Use a consistent authoritative `evaluatedAt` for each coherent snapshot, with separate `targetAt` or `[startAt,endAt)` and source observation times. Current point uses evaluation time. Future target must not move the evaluation clock. Snapshot and timestamp details across batches must be made explicit; do not claim cross-service atomicity.

### AV-11 — Batched authoritative retrieval [EXPLICITLY CONFIRMED]

- Replace repeated per-site fact reads where appropriate with bounded batches by trusted site scope and fact family. Use existing PostgreSQL/EF Core infrastructure, no-tracking reads and read-only `RepeatableRead` snapshot handling. Preserve tenant/site attribution and publication/configuration checks.
- Retrieve only relevant fields and time coverage: active sessions, applicable allocations (including genuine tails and their owners), live commitments and future protection-relevant facts, effective policy, quota and owner evidence. Lookahead must account for actual applicable protection durations, not hardcoded 4h; exact query strategy depends on policy evidence. Never load all historical reservations or every session to solve lookahead.
- Use bounded batch sizes and cancellation; no per-slot database calls, unbounded parallelism or concurrent operations on the same EF `DbContext`. Preserve existing five-second public search deadline and owner work limits; report actual SQL/query counts and latency, not idealized estimates.
- Facility and Operations still read independent service-owned snapshots. Preserve freshness, contradictory-evidence behavior, owner authorization and dependency errors. Do not introduce a distributed transaction or read Facility-owned tables directly.

### AV-12 — Request-scoped indexed fact snapshot [EXPLICITLY CONFIRMED]

- Read facts on demand, normalize and index once per calculation request/bounded batch, then discard the derived data after the request. Use ordinary .NET collections keyed by trusted site/resource/category/reservation/session/pool IDs as appropriate. Reuse fact maps across aggregate and per-resource evaluations within the same request.
- Direct temporal predicates for point evaluation; relevant boundary evaluation for complete intervals. Preserve the existing evaluator's useful foundation. Optimize repeated scans or introduce a sweep-line algorithm only when justified by representative measurements and a minimal design. No minute-by-minute simulation.
- No new temporary database tables, in-memory database, durable availability timeline, materialized count table or cache infrastructure is authorized. The existing persisted authoritative records are the inputs, not precomputed calculated status.

### AV-13 — Cross-request caching and performance gates [EXPLICITLY CONFIRMED]

- Cross-request caching requires measured bottleneck evidence and **separate user approval**. Do not introduce `IMemoryCache`, Redis or a persisted calculation projection in this initial refactor.
- If later justified, consider stable Facility configuration facts first, preserving owner version/freshness and invalidation checks. Do not cache final availability as authoritative: protection can begin by time passing, and occupancy horizon is rolling. Volatile operational facts require coherent evidence and safe invalidation before any caching.
- Measure representative MVP query count, fact-read duration, domain calculation duration, total request time, resource/site scale and request-scoped memory. Compare baseline and refactor where feasible. No guaranteed speedup or production-scale claim without evidence.

### AV-14 — Time selection and teammate integration [CONFIRMED]

- Current search and current 3D view must use the same backend calculation semantics and requested vehicle category. Selecting a future time or interval triggers a new backend evaluation from the latest authoritative facts, not a frontend calculation over current colors or cached counts.
- Separate live reads may differ due to changing facts or evaluation timestamps; do not promise identical counts across independent requests. Consistency is the same rules applied to the same snapshot/purpose.
- Facility teammate maps resource results to actual 3D objects. Frontend teammate owns vehicle/time selector, transport, display/labels, reconnect and refresh. Neither independently computes protection or occupancy validity. Do not implement these integrations in the Operations task.
- Time-only boundaries can change a result without a domain event; document this for teammates. SignalR/refresh integration belongs to the responsible owners. A next meaningful boundary hint is optional and not yet approved as a contract. No new scheduler/worker/polling solution as part of this calculation refactor.

### AV-15 — API and evidence semantics [RETAINED BASELINE]

- Preserve canonical `GET /api/parking-search`, public access, filters, prices, distance/price/availability sorting, five-minute bound cursor and ranked digest behavior, known zero versus null, freshness and dependency error semantics. A price-only change does not invalidate otherwise valid availability continuation and vice versa. Relevant changed ranking/membership returns `SEARCH_CHANGED`; expired cursors restart at page one. Do not introduce another search endpoint or duplicate chatbot logic.
- Known zero requires sufficient authoritative evidence or applicable established closure/unsupported-category semantics; missing pooled evidence is not zero. Preserve distinctions between incomplete, stale and contradictory owner evidence and dependency failures. Do not downgrade owner authorization/transport failure to successful empty results. Keep existing publication drift and deadline handling.
- Existing interval search applies actual stay eligibility and buffered local conflict checks; preserve maintenance/buffer boundary semantics unless approved requirements demand a specific correction. Future point resource projection requires owner restriction/eligibility coverage at target, not simply today's eligibility.
- Do not alter prices, historical origin fallback, quote/payment workflow, authentication or existing frontend/chatbot contracts without a demonstrated dependency. Preserve existing guest discovery, authenticated historical-location scope and current behavior of unrelated consumers.

### AV-16 — Approval and verification discipline [CONFIRMED]

- Follow current root/nested `AGENTS.md`, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md`, `docs/07-skills/SmartPark-Coding-Skill-v1.0.md`, applicable user coding instructions and task/session/Git/Postman skills. Load context progressively. One named C# type per file; inspect real callers of shared/legacy code.
- Checkpoint A is read-only. No edits, schema changes, package installation, Git/Jira writes, service changes or broad test execution. A small isolated baseline measurement using existing infrastructure may be proposed; disclose any execution and obtain separate approval if it requires setup, service startup, shared data or materially more work. Never mutate shared development databases.
- Exact file/contract/schema plan, assumptions, alternatives, potential flaws, cross-service impact and regression tests require review before implementation. New material decision or missing owner evidence stops the affected slice. Do not ask again for already approved rules.
- Development-first: remove proven obsolete competing implementations once their actual responsibilities are covered; no speculative compatibility adapters or migration paths for disposable fixtures. Preserve real history, financial obligations and accepted entitlements. Do not silently change unrelated teammate code or reset data.
- No automatic staging, commit, push, merge, rebase, stash or reset. The user owns final approval and manual Postman/frontend/3D acceptance. Report executed tests accurately, distinguish source inspection, agent reports, mocks/in-memory, real PostgreSQL, real broker and live cross-service results. Avoid broad repeated test suites without reason.

## 3. Target calculation flow (approved direction; exact implementation pending)

```text
Search / resource-state consumer / existing guarded reservation consumer
    -> Application establishes trusted tenant/site, requested vehicle type,
       evaluation purpose, evaluation time and target point OR interval
    -> Facility owner supplies complete compatible resource/capacity and
       eligibility/restriction evidence for the applicable time coverage
    -> Operations reads applicable local facts in bounded batches
       (existing guarded writer reads stay guarded; discovery is read-only)
    -> request-scoped indexed fact snapshot
       group by site, resource, reservation, session, category and pool
    -> resolve applicable independent temporal constraints:
       actual occupancy; rolling projected occupancy; live temporary holds;
       advance protection; reservation commitment/buffer; effective allocation;
       Facility eligibility/maintenance; fixed backup; applicable quota
    -> shared pure domain evaluation
       named slots: distinct compatible resource identities
       pools: distinct authoritative units; no invented individual positions
       point: direct evaluation at target
       interval: meaningful boundaries / whole-interval compatibility
    -> canonical result (calculation purpose + evidence quality + timestamps)
       aggregate site/category count and applicable resource/pool state
    -> existing SPARK-272 response assembly OR resource projection read OR
       existing SPARK-273 guarded decision (not a new business workflow)
    -> discard request-scoped derived data; no persistence of calculated status
```

### 3.1 Calculation and result semantics

For general named-slot availability at target time `t` and requested vehicle type `v`, calculate the compatible eligible set `C(v,t)` minus the union of applicable blocking resource identities `U(v,t)`; availability is the cardinality of `C \ U`. Include each blocked slot once even if it is occupied and protected or also designated backup. For a pool, calculate eligible total units minus distinct unavailable units only when owner evidence establishes the complete resource and correlation model. Do not treat a minimum instantaneous aggregate count as proof of one compatible named slot throughout a stay.

| Purpose | Occupancy | Advance protection | Quota / temporal commitment |
|---|---|---|---|
| General current point | Actual observation | Applicable now | Current effective commitments; no advance-booking cap |
| General future point | Projection from evaluation time | Applicable at target | Applicable target constraints; no automatic advance-booking cap |
| Interval bookability | Projection across requested interval | Separate; do not invalidate valid non-overlapping stays | Whole buffered interval; applicable reservation quota |
| Guarded booking/reacquisition | Existing approved applicable projection and guarded evidence | Do not alter commercial overlap rule | Original accepted slot and interval, applicable quota and local first-write-wins |
| Actual physical scan safety | Actual observation only | Exact approved guard to be traced | Do not confuse scan with allocation or reservation admission |

The above is a semantic matrix, not a requirement for five new public endpoints. Checkpoint A must establish precise mode-specific predicates, particularly where holds, allocation precedence, backup or a shared physical resource interacts with protection.

**Conceptual input:** trusted tenant/site, vehicle type, resource scope, evaluation purpose, evaluatedAt, targetAt OR requested interval, authoritative normalized facts and effective policies. **Conceptual output:** site/category identity, evaluation purpose and timestamps, source observation/freshness/completeness, aggregate availability, and resource-level or pool-level calculated states. A named-resource result distinguishes latest observed physical state, projected occupancy at target, reservation/protection state, eligibility, calculated general availability or interval compatibility and evidence quality. A pool result carries actual pool identity and applicable total/occupied/available units; no fake slot IDs. These are not approved field names, DTOs, enum values or wire shapes.

### 3.2 Performance implementation priorities

1. Establish actual baseline query count and timing on representative fixtures where feasible; do not invent measurements.
2. Batch reads by bounded site groups and fact family, retaining scope validation and the existing coherent local snapshot/guard semantics. Avoid a separate transaction and repeated query families for each site where the approved batched path can replace them.
3. Index normalized facts once; avoid scanning all facts separately for every slot. Named-slot point evaluation may approach O(resources + relevant facts) when facts are indexed and predicates are simple; this is a design expectation, not a benchmark.
4. Preserve meaningful interval boundaries (commitment start/end and buffered tails, allocation/scan boundaries, projection horizon, protection and restrictions where applicable). Inspect repeated full scans at each boundary; optimize only where justified while preserving all conflict and evidence rules.
5. Measure SQL counts, elapsed fact retrieval, domain evaluation, full request latency, cancellation/deadline and memory across increasing site/resource counts and repeated future selections. No speculative indexes or cross-request cache; propose separately if evidence supports them.

## 4. Verified source findings and remaining gaps

The reviewer inspected remote SPARK-272 branch files on 28 November 2026. These are static source findings, not newly executed tests or runtime reproduction. Source path base below: `src/Services/OperationService/SmartParking.OperationService.` unless otherwise stated. Branch links are moving references; record actual full HEAD at Checkpoint A. The reviewer did not independently re-query the feature tip's full SHA in the final architecture round.

| Source / method | Observed implementation | Required disposition |
|---|---|---|
| `Domain/Reservations/ReservationAvailability.cs` — `CountAvailable`, `ObserveAt` | Current mode evaluates `[evaluatedAt]`; original claim live only when `booking.Start <= at && at < booking.End`; no advance protection argument | Confirmed protection defect even when upcoming booking is supplied. Extend underlying evaluation, not just the response count |
| Same — `Evaluate`, `Boundaries` | Horizon `evaluatedAt + occupancyProjection`; meaningful boundaries include horizon, bookings, allocations and visits; interval counts retain common free slot set | Correct foundation; preserve whole-interval semantics and review missing boundaries |
| `Domain/Reservations/CapacityVisit.cs` — `LocateAt` | At/after horizon ordinary visit omitted unless active reservation-linked allocation exists; no session/slot mutation | Projection partly implemented. Review linked/unlinked visits and independent allocation/physical observation semantics; expose projected vs actual |
| `Domain/Reservations/CapacityDemand.cs`, `CapacityAllocation.cs`, `SlotAvailabilityAtInstant.cs` | Demand carries category and `Slot ?? TargetSlot`; allocations have effective intervals; instant result has Claimed/Occupied/Uncertain, quota and unlocated flag | Reuse/extend where suitable; preserve precedence, finite tails, uncertainty and existing rejection semantics |
| `Application/Reservations/ReservationAvailabilityFacts.cs` — `BuildInputs` | Demand starts at ExpectedStartTime, ends at ClaimEndTime or ExpectedEndTime; maps allocation/session evidence; `CountAvailableCars` hardcodes CAR quota category; `EvaluatePhysical` shares domain observation | Represent advance protection separately; generalize category without dropping physical conflicts. Inspect physical guards and actual callers |
| `Persistence/Repositories/DiscoveryCapacityReader.cs` — `ReadCarsAsync` | One read-only RepeatableRead transaction per site, database statement timestamp; policy resolved only for explicit interval; only occupancy horizon passed; current mode skips policy and uses null end | Resolve applicable protection, preserve actual current occupancy, batch reads, support category and target mode |
| `Persistence/Repositories/CapacityFactsQuery.cs` — `ReadAsync` | Reads active sessions, allocations within supplied bounds and owner reservations through `ReservationRepository.EffectiveCommitments`; current-mode allocation filter includes only already-active intervals | Protection lookahead not explicitly supplied. Exact partial `EffectiveCommitments` implementation/hold lifecycle and bounded predicate remain to be inspected |
| `Persistence/Repositories/ReservationAvailabilityRepository.cs` | Existing guarded writer reads require site and plate guards; physical read uses current instant | Preserve writer guards; do not substitute stale read snapshots for guarded decisions |
| `Domain/Reservations/ReservationPolicyResolver.cs` | Required keys include protection and occupancy validity; resolves platform/site revisions and validates override bounds | Reuse existing authority; inspect persisted policy context and effective default seed |
| `Application/Discovery/ParkingSearchHandler.cs` | Public filter accepts CAR/MOTORCYCLE, candidate selection and Operations read are CAR-specific; Facility batches then per-site Operations capacity calls; five-second deadline | Generalize evidence and reader path; preserve filter/sort/cursor/error contract and cancellation |
| `Application/Discovery/IDiscoveryCapacityReader.cs` | `ReadCarsAsync` accepts trusted tenant/site and complete candidate identities | Refactor toward requested category/resource representation; exact interface pending |
| Facility `SmartParking.FacilityService.Application/Discovery/ReadDiscoverySlotCandidatesValidator.cs` | `RuleFor(q => q.VehicleType).Equal("CAR")` | Confirmed owner contract dependency for motorcycle |
| Facility `SmartParking.FacilityService.Persistence/DiscoverySlotCandidateReader.cs` | Publication SQL filters `'CAR'=ANY(p.categories)`; selects `eligibility.car`; bounded 2,048 registered slots per batch; owner scope/config version and completeness checks | Cannot produce motorcycle capacity merely by renaming Operations methods. Verify actual model and prepare precise Facility handoff |
| `tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs` | Whole-interval, quota, buffer, current occupancy, projection (including old active visit) and uncertainty tests; no advance-protection case in inspected file | Existing evidence useful, not protection proof. Add focused policy and projection tests |
| `tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacitySnapshotTests.cs` | Current-mode test explicitly expects no policy read; upcoming confirmed reservation about 2h04m away expected available now; read-only PostgreSQL tests with stub policy source | Old assertions are incompatible with approved 4h protection when using that effective value; update fixture policy and expected behavior, preserve read-only and isolation assertions. Do not blindly change tests without verifying actual fixture value |
| `docs/03-design/api/SPARK-272-parking-search.md` | Current CAR instant count; interval occupancy projection/quotas; motorcycle pooled count unknown | Align documentation after approved implementation; do not treat implementation limitation as superseding business requirement |

**Important nuance:** The snapshot test's fake policy repository initializes most values to 1 minute, not 240. Its existing expected current count is a source finding about the previous mode, not a failing test under its actual fixture policy. To demonstrate the approved protection defect, use an explicit effective 240-minute policy and upcoming reservation within it. No new test was executed during architecture review.

### 4.1 Canonical requirement links

- [Policy catalogue — protection and occupancy projection formulas](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/policy-catalogue.md#L14-L18); policy revision conventions at line 3.
- [SRS Reservations & Allocation — FR-BAS-04](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/srs/modules/04-reservations-allocation.md#L278-L285); occupied/protected example around line 50; allocation timing around line 34.
- [Facility Capacity business rules — independent category capacity, distinct blocked resources, backup and protection](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/02-facility-capacity.md).
- [Reservation and Allocation business rules](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/04-reservations-allocation.md).
- [Sessions and Operations business rules](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/05-sessions-operations.md).
- [SRS Discovery & Visualization — FR-CAP-01 and independent model states](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/srs/modules/03-discovery-visualization.md).
- [November 5 reservation first-slice decisions](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/05-project-management/decision-log/2026-11-05-reservation-first-slice.md) and [November 18 amendment](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md); later explicit SPARK-273 decisions supersede older conflicting mechanisms.
- [SPARK-272 API contract](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/03-design/api/SPARK-272-parking-search.md).
- [Shared availability evaluator](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs) and [discovery reader](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityReader.cs).

## 5. Current dependencies and approval gates

| Gate | What Checkpoint A must establish | Stop condition |
|---|---|---|
| G01 Lifecycle/protection | Qualifying statuses, protection end, exact boundary, unpaid hold advance protection, cancelled/expired/no-show handling | Actual ambiguity or conflicting latest approved rule |
| G02 Policy authority | Persisted effective/accepted values, policy changes, site overrides, valid zero/missing behavior, lookahead without hardcoding | Missing accepted evidence requires new persistence or material business rule |
| G03 Effective resources | Reassignment precedence, allocation tails, linked sessions, wrong-location evidence, unlocated visits and existing guards | Cannot safely resolve a shared physical invariant; no ad hoc scan/producer redesign |
| G04 Category and pools | Actual CAR/MOTORCYCLE named/pool schema, occupancy writers, scope, sharing, parent/child overlap and usable contracts | Missing authoritative Facility or Operations facts; unsupported path remains unknown |
| G05 Facility evidence | Compatibility, capacity, pool identity/membership, actual observations, backup, maintenance and completeness/freshness at target | New cross-service contract or producer needed; coordinate teammate and review exact contract first |
| G06 Retrieval and algorithm | Exact partial repository filters, query counts/indexes, bounded grouping, policy batching, read consistency and guarded caller separation | New infrastructure, schema, unsafe concurrent reads or changed invariants |
| G07 Calculation interface | Actual existing consumers, minimum per-resource output, future-point coverage and privacy; retained aggregate route | New API or cross-service wire contract requires explicit approval |
| G08 Performance | Representative baseline and refactor measurements where feasible | Cross-request cache, new index or extra infrastructure requires evidence and separate approval |

For G04/G05, inventory each applicable category/resource model: owner of total units, owner of occupancy, producer/writer and correlation identity, overlap/sharing rules, completeness, ability to prove exact count and whether individual slot projection is meaningful. Existing CAR-only owner read is a confirmed gap; the underlying motorcycle schema and producers are not yet verified. Provide the minimum missing-evidence handoff rather than implementing Facility changes automatically. For G03, the source shows shared physical evaluation without separate advance-protection input; whether actual scan callers already enforce a guard is unverified. Do not certify or change it without the full trace.

## 6. Acceptance examples and minimum verification targets

All examples below are target behavior for the approved rules, not newly executed evidence. Use fixed authoritative evaluation timestamps and effective test policy values. Default P=4h, O=4h, buffer=0 unless stated. Cases explicitly marked pending require documentation/source resolution before fixing assertions.

| Scenario | Expected result |
|---|---|
| Now 12:00, empty slot, confirmed booking 15:00–17:00 | Physically AVAILABLE + PROTECTED; excluded from current general count |
| Now 12:00, empty slot, booking starts 16:01 | Outside default protection; otherwise eligible slot counts available |
| Booking starts exactly 16:00 | Protection starts exactly 12:00; proposed inclusive boundary, verify canonical detailed rule |
| Site override changes P | Use applicable effective policy, not constant 240; existing accepted rights handled per G02 |
| Current occupant A and future protected booking B on same slot | OCCUPIED + PROTECTED; subtract resource once; no fulfillment or displacement |
| A departs while B remains protected | Actual occupancy released only by verified departure; general count still excludes protected slot |
| Active visit entered yesterday; still present now | Physically occupied now, irrespective of elapsed stay |
| Now 12:00, active visit, target 15:59 / 16:00 / 18:00 | Ordinary projected blocker through before 16:00, ordinarily not at/after horizon; other constraints may still block; actual observation unchanged |
| Re-evaluate at 13:00, vehicle still present | New projection horizon 17:00; no invented departure or refresh of stale evidence |
| Projected vacancy beyond horizon, vehicle physically remains | No actual slot release, session closure or permission to physically park in occupied slot |
| Verified departure | New facts remove actual occupancy; independent commitments/protection remain |
| Genuine finite allocation tail after booking | Preserve tail for applicable purpose; not artificial open-ended walk-in allocation |
| Effective R1 reassignment A→B | R1 claims B only during effective interval; A independently evaluated |
| Reservation/allocation/linked visit refer to same resource | Distinct-slot accounting, no triple subtraction |
| Unlocated active walk-in | No speculative named-slot assignment or reservation rejection solely on that basis; pool treatment depends on proven pool model |
| Quote/review only | No capacity hold |
| Live positive hold before H, overlapping requested reservation interval | Real commitment, not confirmed reservation; advance-protection treatment pending G01 |
| Positive unpaid hold at/after H, delayed expiry message | Ordinary unpaid commitment effectively ends at H; do not block due solely to stale PENDING_PAYMENT status |
| Cancelled/invalidated/released commitment | No released capacity claim; independent actual occupancy survives |
| Zero confirmed reservation lacks receipt/order IDs | Entitlement remains; no unpaid expiry |
| Booking A 13:00–14:00; B 16:00–18:00 same slot; P=4h | Advance protection affects general view but does not invalidate legitimate non-overlapping commercial stays |
| Adjacent booking intervals, zero buffer | No overlap conflict under half-open rule |
| Positive buffer and new booking starts before buffered end | Conflict; no double application of accepted buffer |
| Same plate/site overlapping stays across slots | Reject via reservation-only conflict guard |
| Same plate, different sites, future overlap | Not rejected by same-site reservation rule |
| A blocked 10:00–11:00, B blocked 11:00–12:00; request 10:00–12:00 | Neither is available throughout; do not sum instantaneous free counts |
| Applicable category quota zero; named slots physically free | Interval bookable count zero; general current count not capped by advance quota |
| CAR has free capacity; MOTORCYCLE full | CAR positive, motorcycle known zero only with complete evidence |
| MOTORCYCLE has free capacity; CAR full | Independent opposite result |
| Registered compatible motorcycle slots | Evaluate actual slot IDs with same named-resource semantics, if authoritative evidence exists |
| Authoritative motorcycle pool (200 total, 140 distinct unavailable) | 60 available units if complete, nonoverlapping, eligible evidence; no fake individual slot projection |
| Missing pool capacity or occupancy correlation | Unknown, not 0 or assumed positive |
| Parent and child pool overlap | Do not double total or subtract same units twice; require authoritative scope model |
| Shared physical resource, different-category occupant | Actual physical conflict still blocks relevant resource; do not filter it away |
| Fixed backup overlaps occupied/protected slot | Ordinary-use exclusion per policy; union count once; no dynamic backup count |
| Facility maintenance at target or overlapping stay | Exclude according to authoritative eligibility/coverage; no synthetic topology projection |
| Missing/invalid required policy, contradictory owner facts, stale evidence | Existing safe unknown/error semantics; no fallback invented defaults or fabricated count |
| Same fact snapshot and purpose, aggregate and per-resource named calculation | Aggregate equals generally available identities (interval quota may cap bookability) |
| Availability rank changes when protection activates | Re-evaluate rank and relevant cursor digest; preserve existing restart/error rules |
| Different fresh request from search to 3D view | May legitimately differ due to new facts/time; same semantics, not promised snapshot equality |
| Target time changes on future view | New backend evaluation from current facts; no frontend prediction or persisted calculated timeline |
| Batched read across several sites/tenants | No leakage, per-site correct policy, bounded query count and consistent local evidence |
| Dependency timeout/cancellation | Preserve existing deadline and cancellation propagation; no success fabricated |

**Verification levels:** domain tests with controlled time and facts; focused real PostgreSQL persistence tests (scope, lifecycle filters, read-only snapshot, policy resolution, bounded query count); API/handler tests (existing route, filters/ranking/cursor and known/unknown); shared SPARK-273 guarded regression tests; representative performance measurements. Mock owner replies do not prove real cross-service runtime. Preserve existing manual Postman and frontend acceptance ownership; do not launch browsers or full infrastructure suites without need/approval. Add documented manual cases and teammate handoffs only after approved implementation.

## 7. Implementation checkpoints (refactor, not original SPARK-272 A–C)

Use labels **AV-A through AV-F** in future reports to avoid confusion with the already completed original discovery checkpoints and Enhancements A–C. This label convention is introduced for tracking clarity; it does not change approved scope or create new Jira issues.

| Checkpoint | Scope | Exit gate |
|---|---|---|
| AV-A — Source verification and dependency closure | Read-only audit of G01–G08; reuse confirmed findings; exact current baseline and consumers; motorcycle evidence matrix; file-level plan and optional authorized baseline | Architecture review of report and explicit implementation approval for next slice |
| AV-B — Shared domain engine | Refactor existing evaluator; independent protection/occupancy and resource-state calculations; preserve whole-interval and guarded consumer invariants | Focused domain correctness/regression evidence; exact changes reviewed |
| AV-C — Fact reads and snapshots | Policy resolution, bounded protection-aware reads, batched retrieval, indexed request-scoped fact structures | Real persistence/scope/read-only evidence and query-count comparison where feasible |
| AV-D — Category/resource model | Generalize CAR-specific path; support CAR/MOTORCYCLE named and pooled models where owner evidence permits | Verified category isolation, pool correlation/completeness; missing producer handoff rather than fake support |
| AV-E — Application integration | Existing SPARK-272 aggregate search, reusable per-resource current/future/interval calculation output, necessary shared-consumer verification | API contract/consumer regressions, aggregate-resource consistency; no frontend/3D implementation |
| AV-F — Verification and handoff | Focused builds/tests, performance measurement, updated API/Postman/manual guide, Facility and frontend handoff | User review and manual acceptance; proposed staging inventory/commit text only |

Sequence may be refined based on actual dependencies in AV-A. Do not leave a partially refactored production path enabled if it violates accepted invariants. No checkpoint automatically authorizes later checkpoints or material scope changes.

### 7.1 Immediate AV-A coding-agent assignment

Use the latest Checkpoint A prompt from the 28 November architecture review; this section is a self-contained compact execution handoff if that chat is unavailable.

**Read-only task:** Record actual branch, full HEAD, upstream, index/worktree, current instructions and relevant develop differences. Reuse section 4 findings; recheck only materially changed source. Inspect canonical rules and latest SPARK-273 amendments, actual policy seed/context, complete `EffectiveCommitments` partial implementation and all shared evaluator callers. Trace current/future/interval discovery, quote/slot selection, guarded admission and late reacquisition, actual physical scan, existing model state reads, and allocation dependencies without changing them. Audit CAR/MOTORCYCLE schemas, pool/resource membership and authoritative owner/writer paths, existing contracts, backup and maintenance evidence. Investigate per-site query/transaction pattern and indexes, propose bounded batched reader and indexed snapshot. Determine exact minimum reusable resource result and existing interface reuse; do not create wire contracts. Identify source contradictions and stop only affected scope for decisions. No production edits or Git/Jira writes.

**Return report:** (A) executive verdict, (B) actual baseline, (C) approved rule inventory with exact paths/lines, (D) actual source/consumer matrix, (E) category/resource evidence matrix, (F) precise missing Facility dependencies/handoff, (G) proposed minimal engine types/algorithm and purpose-specific rules, (H) bounded retrieval and performance plan, (I) exact files to add/modify/delete by checkpoint and contract/schema impact, (J) focused verification and actual baseline measurements if authorized, (K) assumptions, potential flaws, alternatives, regressions and cross-service impact, (L) only genuine unresolved decisions requiring approval. Stop at the report. Do not begin AV-B without approval.

## 8. Historical baseline and current status (28 November 2026)

### 8.1 Prior accepted SPARK-272 work — do not reopen automatically

Repository continuation context records the following previously verified remote baseline. The latest architecture review inspected branch file contents but did not independently establish a new feature HEAD; recheck before implementation.

| Work | Last recorded evidence/status |
|---|---|
| Original discovery | `f2c4b2551aecfb02f97fcdae27d3cf6d6ed96c3b`, `34f74938a85507d94f563960501e260733043d4d`, `adb92d402da56ba47d19f085c3246f4dc8c07b24`; 109 distinct reported passing tests |
| Enhancement A + B | `a90ef18e71192bb483f378c0d8928b7b8e2c01cf`; keyword, ranking and historical origin; 6 additional tests each, 121 cumulative distinct passes reported |
| Enhancement C | `59742a8714f1aa3cd6b4aacc592e4f151c1b5159`; eight docs/Postman files verified previously, 32 requests; no production code changes or repeated test execution |
| Independent MVP seed | `ac28af9e20a73fd545720e9c9db97231bfb671da` last recorded feature HEAD in continuation; separate seed commit, detailed review pending at that point |
| Develop | `c1343a489ae603ac9d886d8096c4027e1b20c800` last recorded verified baseline; included merged SPARK-273 PR #104 and gate correction; not a claim of today's tip |
| Frontend/chatbot/live acceptance | Frontend integration delegated, chatbot live integration and manual Postman/full runtime pending in prior baseline; recheck only when relevant |
| PR/merge | Not established for current feature tip; do not assume prior absence still holds |

Preserve Enhancement A's normalized facility-name keyword, distance/price/availability sorting and cursor behavior; Enhancement B's authenticated `GET /api/me/discovery/last-booked-location`, current publication resolution, account isolation and absence vs dependency failure; Enhancement C's API/32-request Postman documentation, frontend and chatbot handoffs. Existing chatbot defaults to distance ordering. Existing frontend origin priority is device -> historical booking -> manual, with explicit manual selection overriding late automatic responses. These are context, not new refactor work. Prior 121 passes are historical evidence, not proof of protection, complete motorcycle capacity, new performance strategy or 3D integration.

**Separate work:** MVP seeds and related decision amendments; SPARK-273 maintenance/D08 and allocation; repeat-visit and stale physical release issues; 3D model and slot picker producer; SPARK-392 media fixes. Do not incorporate these merely because the refactor touches an adjacent component.

### 8.2 Availability-refactor status

| Item | Status |
|---|---|
| Protection defect | Confirmed from inspected remote evaluator/reader source |
| Occupancy projection | Rolling horizon and non-mutation partly implemented; completeness/per-resource semantics pending |
| Category-specific support | User approved CAR/MOTORCYCLE, named/pool where supported; current discovery producer confirmed CAR-only |
| Performance strategy | User approved batched retrieval + request-scoped indexed snapshots; measured gain unknown |
| AV-A | Prompt prepared, source verification/dependency report not yet received |
| AV-B–AV-F | Not started/authorized for implementation in this record |
| New tests / runtime verification | None executed during the architecture review or this document creation |
| Repository / Jira writes | None performed by reviewer for this refactor or document creation |

## 9. Revision history and continuation protocol

| Version | Date | Summary |
|---|---|---|
| v0.1 | 2026-11-28 | Consolidate initial source defect review, occupancy validity evaluation, shared current/future/interval engine and explicit user approvals: protection does not invalidate valid non-overlapping stays; future projection does not physically release; vehicle type is mandatory; CAR and MOTORCYCLE named-slot/authoritative pooled support, no motorcycle booking expansion; batched retrieval and request-scoped indexed snapshots, cross-request caching separately approval-gated. Record source evidence, open gates, AV-A prompt and AV-B–F checkpoints. |

**Maintaining this record:** Create the next version (v0.2, v0.3, etc.) when the user approves a new business rule, exact plan, checkpoint or material scope amendment. Retain previous decision IDs and explicitly mark superseded or amended entries; do not silently rewrite history. Record branch/HEAD, exact source evidence, approved implementation scope, test outcomes with verification level, blockers, teammate ownership, accepted limitations and next action. Keep approved decisions separate from agent proposals and unverified reports. Do not promote a reported test/build or committed file into a proven runtime guarantee. Update the active checkpoint and approval state at the top of the record.

**Suggested repository location (not written to Git):** `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.1.md`, or the actual project decision-record convention if different. The user may retain this standalone file and attach it to future chats/agents instead. Do not commit this file automatically.

**New-chat continuation:** Act as architecture reviewer and coding-agent supervisor, not primary implementer. Load this record, latest applicable SPARK-273 decisions and current repository instructions. Use the latest user message to determine immediate work. Do not restart original SPARK-272 or Enhancements A–C. Recheck actual source/HEAD when relevant; preserve this baseline unless explicitly amended. If the AV-A report is supplied, review it against AV-01–16, distinguish confirmed findings from proposals, resolve only genuine open gates and return the smallest file-level AV-B implementation plan for approval. Do not issue implementation instructions for a material unapproved design, modify Git/Jira or automatically proceed through all checkpoints.

**Next action:** Give the local coding agent the AV-A read-only investigation assignment (section 7.1 or previously supplied full Checkpoint A prompt) together with this record and applicable SPARK-273 reference. Await its report for user/architecture review. The reviewer should then reconcile G01–G08, confirm supported resource models and teammate dependencies, finalize exact AV-B scope, and obtain implementation approval. Existing approved business and performance decisions are not up for redundant reapproval.
