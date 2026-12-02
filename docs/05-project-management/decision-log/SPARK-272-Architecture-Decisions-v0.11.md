# SPARK-272 — Consolidated availability architecture and business decisions

> **Successor and closure · 2 December 2026.** A15 accepted AV-E2d.2's four passing PostgreSQL methods, five objectives and two-file closure package. Independent post-push review at [76995626db85bb5d00a5adbafbadf7da45cf95d0](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/76995626db85bb5d00a5adbafbadf7da45cf95d0) verified the publication inventory and historical annex. Earlier pending statements below record the status at preparation. The [availability architecture and integration reference](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) is the canonical successor. DOC-A07 accepted the independently reviewed [published AV-DOC.2a foundation](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/bc108483853e790d87de4cb26eeed1b51256158d). The [completed enhancement session](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) preserves execution evidence. The [active continuation](../../../ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md) tracks the outstanding gates under the DOC-A08/A09 session disposition.

**v0.11 · 1 December 2026 · Lead-confirmed architecture and continuation record**

**A09 accepted AV-E2b.3b, published at `9b309ef7ea33065b4715df0cb0a337ba000d3291`. Independent post-push source review is complete. A11 accepted the A10 isolated PostgreSQL qualification. Independent post-push source and assertion review closed at `1b16fd9a9cb8ab7bb4b4611feff9e4a612f18706`. A13 accepted AV-E2d.1 at published commit `b35575dbcbf4dc9ad535de9e29e1f37a376de512`. Independent post-push review satisfied A14. All four isolated AV-E2d.2 PostgreSQL cases passed. Technical Lead acceptance of .2 is pending.** The independently verified .3a feature commit is `628fc47fe2535154bf6f9e5cca9893e700ee894f`, parent `847ccadc3699d06f491ed816456bac96a6daf69a`. The December 4 demo uses PR #122 exact-only/v2 at the previously verified develop baseline `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` (PR feature baseline `a69d59d1e71f0370e1594fe7f5f05e190b2e05ca`). AV-E2c.2a retains 76 controlled passes, one isolated C02 PostgreSQL pass and 18 repeated evidence captures. The 39 accepted .3a passes and the accepted .3b transport results are recorded separately in §7. E2B-D07–D13/D15–D17 and D18–D20 govern the private contract. AV-30.1, actual Facility integration, activation, installed-service and manual acceptance retain their separate gates. The [active session](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) records the file inventory and commands.

- Repository: https://github.com/Quangthm/Mock-Project-Smart-Parking
- Branch: `feature/SPARK-272-driver-view-parking-information-and-availability` (base `develop`)
- Jira: https://mangamanagement.atlassian.net/browse/SPARK-272; related SPARK-273, SPARK-238/244, SPARK-274–277, SPARK-402 and SPARK-403–409.
- Intended path: `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md`. This downloadable confirmed record is not a repository edit.
- Companion: `SPARK-273-Architecture-Decisions-v0.8.md` and later approved amendments; `../handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md` and its 30 November amendment; `../handoffs/SPARK-244-PR105-Facility-3D-Architecture-Handoff.md`; `../handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`; active `ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md`.

## 1. Authority of this record, scope and roles

Sections 1–9 retain the normative architecture and continuation instructions of v0.10, except for explicitly approved later decisions. AV-30.1 is Lead-confirmed architecture; its exact source-backed implementation inventory and activation remain separately gated. AV-01–21 retain their identities, with direct amendments below. AV-22 is the approved AV-E2b direction revised for the later authority and uncertainty decisions. AV-23–31 are organizational IDs assigned in this consolidation to already approved directions, not independent new approvals. E2B-D07–D13/D15–D17 and D18–D20 are confirmed in §3.5; they supersede conflicting earlier proposals, including E2B-D14. Technical shapes, algorithms, deletion inventories and deployment settings require the review gates indicated here. The observation-first checkpoint sequence is approved; exact implementation inventories remain gated. Historical v0.7 and the amended AV-E2b handoff remain unchanged as source evidence. The historical annex reproduces the v0.7 record verbatim; it is not an alternative specification. Where a companion document or historical example conflicts, the latest explicit lead decision in sections 1–9 controls. Reconcile active normative requirements and tasks after source review; do not rewrite historical test outcomes.

The user is technical lead, business-rule approver, Git owner and manual acceptance owner. ChatGPT acts as architecture/business-rule reviewer and coding-agent supervisor, not primary implementer by default. The repository agent inspects and proposes exact changes, then implements only the specifically approved checkpoint. Before commit, the reviewer evaluates agent reports and requests only material targeted checks; independent source/diff verification is a post-push gate, not a prerequisite to recommending a local commit. Do not ask the lead to reapprove settled rules; escalate concrete unresolved material choices only. On interrupted work, recover the existing state and execution evidence; do not redo accepted work or passing checks unless a subsequent relevant change makes the evidence stale or a specifically required gate has not yet been performed.

| Owner | Binding responsibility |
|---|---|
| Operations (lead scope) | Admitted vehicles, actual recorded location/movement/departure, sessions, reservations, allocations, operational and commercial policies, quota, authoritative availability calculation, local guards and committed operational facts. |
| Facility teammate | Registered infrastructure, site/slot hierarchy, category compatibility, fixed backup, structural eligibility and restrictions, model/mapping, authorized local edits and durable infrastructure facts. Composes Operations output; does not own vehicle occupancy or recalculate G/W/B. |
| Frontend (SPARK-276 and Operator views) | English UI, time/category/filter selection, authorized requests, revision-bound rendering, independent actual/restriction/protection/forecast dimensions and refresh/reconnect. |
| Payment teammate | Prices, orders, authoritative financial execution, settlement/refund disposition and payment evidence. |
| Notification / on-site Operator | Existing notification mechanisms for affected people; Operator handles real-world contact, clearance and physical action. Exact notification integration is a separately reviewed dependency. |
| Chatbot teammate | Consume the canonical public aggregate API, no parallel calculator; update active contract consumers and preserve independent language/ranking scope. |

Scope of SPARK-272: shared read calculation and fact retrieval, aggregate discovery, reusable private resource read, contract/handoff and focused cross-service regression evidence. The operational write-path refactor (scan/claim/release/departure and override), D08 consumer, allocation/reallocation SPARK-402, Facility work SPARK-403–409, notifications, frontend and Payment execution are related but separately owned and separately approval-gated. Do not smuggle these changes into a read-only endpoint. Inspect them now for correctness and activation dependencies. No actual IoT deployment or new financial penalty policy is authorized. Preserve accepted booking and payment semantics.

## 2. Retained and amended AV-01–AV-21

### AV-01 — One reusable engine and service boundaries

Extend/refactor `ReservationAvailability`, normalized facts and the existing bounded reader, not a competing availability calculator. Purpose-specific physical guards, named-slot and future supported pool logic may share facts without identical predicates. One pure deterministic domain calculation, Application orchestration, Persistence/Infrastructure reads, and explicit transport mapping. Facility, FE and chatbot never reconstruct counts from local state/colors. AV-23/24 refine ownership: Operations recorded occupancy; Facility structural facts. Clean Architecture, CQRS/MediatR and one named C# type per file.

### AV-02 — Explicit time-aware evaluation purpose

| Mode | G | W | B |
|---|---|---|---|
| Current | General availability now | Signed current CAR ordinary headroom | Not applicable |
| Future point | Conditional projected G at selected instant | Signed projected CAR headroom (AV-28) | Not applicable |
| Interval | Point G at requested start in the evaluated scope | Not applicable | Whole-stay compatible count under applicable policy/quota |

Current resolves to authoritative Operations DB evaluation time. A future request equal to that stamp remains explicitly future, with forecast semantics; an elapsed future point or interval start degrades rather than silently becoming current. Never move evaluation clock to target. Distinguish explicit purpose from timestamp equality wherever equality legitimately identifies actual observation. No historical reconstruction or implicit stay length for point views. Read limits do not grant booking eligibility. Future-point public query spelling requires revised contract review, not a competing endpoint.

### AV-03 — Accepted reservation protection

Use accepted effective protection P (documented default 240 min); protection starts inclusively at `reservationStart - P`. An empty protected bay is generally unavailable; an occupied protected bay remains occupied, with independent entitlement evidence. Protection is not actual occupation, fulfillment, allocation or displacement. Do not expand protection backward into commercial demand/quota/plate predicates or reject a legitimate nonoverlapping earlier reservation solely due to protection. Resolve applicable accepted context under AV-19, not a client timer, current policy substituted for accepted terms, or new Facility token. AV-20/21 additionally deduct protected occupied obligations in W without creating a named assignment or fixed backup.

### AV-04 — Rolling occupancy forecast

Use `projectedOccupiedUntil = evaluatedAt + effective OCCUPANCY_VALIDITY_TIMESPAN` (documented default 240 min). Refreshing an authoritative evaluation of an active visit rolls the horizon forward; do not anchor to entry, last generic update or target. Half-open cutoff: ordinary visit projection ends at horizon; actual observation/session remains until verified movement or departure. Zero is a legitimate policy. Linked allocation/entitlement and genuine finite tails apply on their own intervals, not artificial infinite walk-in allocation. AV-28 extends the same rolling horizon to independent unlocated projected demand. No forecast can release real occupation or authorize parking on an actually occupied bay. Last scan age alone does not make a valid active recorded location stale; this is recorded state, not independent sensor proof of real-world presence.

### AV-05 — Independent dimensions and deduplication

Actual location, projected occupation, eligibility/restriction, fixed backup, commercial/unpaid commitment, advance protection, effective allocation, fulfillment and calculated availability remain independent. Occupied + protected/reserved/restricted/backup are valid combinations. Do not overwrite actual state with restriction, expected allocation, or expiry. Union distinct blocked resource IDs; one booking/allocation/fulfilling visit is not three deductions. Preserve independently occupied protection obligation R and independently admitted demand U (AV-21). Effective reassignment replaces the relevant claim only during its real applicable interval; retain original history, actual parking location and independent other claims. Quote alone consumes nothing; hold expiry H affects ordinary commercial commitment, not actual session; terminal claims do not resurrect. Localize genuine uncertainty per AV-27.

### AV-06 — Exclusive vehicle categories

Named MVP resources belong to exactly CAR or MOTORCYCLE; no dual-category matching, conversion or cross-category spare stock. Evaluate category and tenant/site isolation before counting, not a filter on combined capacity. Do not hide a genuine physical conflict because an observation category is contradictory. CAR reservation creation only; motorcycle discovery/projection does not authorize motorcycle quote/hold/order. Existing valid commitments/history remain supported. Facility's CAR-only candidate validator and potentially mixed compatibility schema are producer evidence gaps, not license to guess.

### AV-07 — Named and pooled resources

Named slots use actual registered identity, category, eligibility and temporal constraints. No hypothetical named-slot demand for an unlocated walk-in. Fixed backup stays excluded from ordinary inventory and never offsets R. Authorized exceptional use under AV-25 is not ordinary capacity. AV-D1 requires exclusive exhaustive named motorcycle stock and eligibility evidence from Facility, operational presence from Operations; complete empty differs from unknown. AV-D2 is deferred until actual disjoint pool identity, stock, membership, independent occupancy/commitments and release evidence are established. No sum of overlapping parent/child maxima, fake slot ID or arbitrary pool matching.

### AV-08 — SPARK-273 commercial and actual physical invariants

- Specific compatible CAR slot per immutable quote/hold/reservation; floor/zone/site only select the concrete slot before quote. QuoteId only; no silent substitution/repricing, QuoteVersion, FacilityVersion or admission/claim token.
- Same effective slot and same canonical plate/same site overlapping accepted buffered claims conflict; cross-site future overlaps permitted. Half-open `[S,E+buffer)`; use accepted `ClaimEndTime` once; adjacent zero-buffer stays may be valid. Apply genuine optional commercial quota only: missing/inactive row no cap, zero rejects, positive overlap count, invalid fails closed and storage failure retries through existing path. No topology spare-capacity inference.
- Guarded admission/reacquisition remains local first-write-wins. Preserve one-time event-driven Facility eligibility of original stay, immutable quote admission checks, local H and outbox atomicity, zero-deposit immediate confirmation and later receipt link. Verified positive PaymentSucceededV1 timely live hold confirms locally; late before T reacquires the same slot if valid; at/after T no new unconfirmed entitlement. Cancellation/release permanent; preserve genuine money evidence. No distributed lock, second Facility approval or synchronous confirmation recheck.
- Read availability and lower bounds are advisory only. Gate admission is not actual occupation; valid reservation entry does not require allocation or auto-park in expected bay. Record verified actual parking, including wrong parking or exceptional backup use. Preserve physical exclusivity, scope, actor/session identity, authorized lifecycle and verified departure; AV-24/25 explicitly approve target refactor, not its code yet. No new fine/fee or enforcement based on W.

### AV-09 — Canonical exact and minimum projections

One result from one coherent snapshot supports G, W, B and per-resource observations. Equal purpose/facts produce equivalent rules; independent reads need not have equal values. G/B nonnegative, W signed in authorized Operator context. AV-27 allows separate certified minimum per applicable value; never turn it into an exact count. Public current and future point use nonnegative W/Wp; interval uses B. Privacy and mode applicability explicit. Site totals unaffected by display filtering. Commercial quota does not cap G or W. Physical/forecast/overlay distinct; no private correlation identifiers in public/privileged resource result beyond authorized registered resource IDs.

### AV-10 — Policies and times

| Existing policy | Documented default | Purpose |
|---|---:|---|
| RESERVATION_PROTECTION_WINDOW | 240 min | Accepted upcoming entitlement protection |
| OCCUPANCY_VALIDITY_TIMESPAN | 240 min | Rolling physical projection |
| ALLOCATION_LEAD_TIME | 60 min | Allocation timing |
| INTER_BOOKING_BUFFER | 0 min | Commercial separation |
| PAYMENT_HOLD_DURATION | 5 min | Positive unpaid hold H, capped by T |

Use existing Admin defaults/bounds and permitted Owner/site overrides, immutable accepted terms and accepted revisions. Current effective projection policy differs from accepted protection/buffer for prior claims. No new policy system, guessed defaults or conflation of zero and missing. DB `evaluatedAt` authoritative within bounded local snapshot; Facility structural read time and selected target/stay are independent. The internal DB evaluation clock remains mandatory for all canonical temporal rules. Private wire uses only structuralObservedAt for input-age rejection (AV-22 §3.5); no returned evaluation clock or eligibility certificate. Existing public .2a as-of/freshness behavior remains unchanged. Technical input-age limits are not business policies. No cross-service atomicity claim.

#### AV-10.1 — L04: authoritative business values, no hardcoded runtime defaults (lead direction, 30 November)

The default column above describes intended platform configuration, not literal runtime fallback values. Read actual effective authoritative database values at the correct scope and instant. Admin/platform revisions provide defaults and permitted override bounds; authorized Owner/site revisions supply applicable overrides. A site may inherit a platform value only through the existing validated resolver. Do not invent an override, silently substitute a default, treat null as zero, or bypass explicit site requirements. No hardcoded business durations, quota caps or assumed backup counts in production C# calculation, SQL selection, mapper, frontend or chatbot. Numeric constants used solely for units, validation, protocol or technical resource safeguards are not business defaults.

| Value / purpose | Source of truth |
|---|---|
| Existing reservation protection and buffer | Valid immutable accepted resolved terms; exact accepted historical revision recovery when required; accepted `ClaimEndTime` already includes commercial buffer once. No current-policy substitution. |
| Prospective commercial window and buffer | Effective applicable platform/site policy at DB evaluation instant, with valid override bounds. Facility original stay remains independent. |
| Occupancy validity | Current applicable effective policy; rolling DB-evaluation horizon, valid zero distinct from missing. |
| New positive payment hold and allocation timing | Applicable effective policy via existing guarded workflow; preserve accepted deadline and existing lifecycle guards. Existing hold uses persisted `HoldExpiresAt`, not recomputation from a new policy. |
| Commercial quota | Active applicable category-scoped DB configuration; exhaustive absence/inactive is uncapped, zero is genuine cap, positive applies overlapping claims, invalid/ambiguous evidence is not absence; storage errors remain failures. |
| Structural backup/eligibility, pricing | Facility-owned registered evidence and Payment-owned tariff/estimate respectively; no Operations, FE or chatbot guessed defaults. |

Pinned source inspection at `cc35d493` established the intended resolution mechanism: `DiscoveryCapacityPolicies.Duration/EffectiveStay/Accepted`, `ReservationPolicyRepository.ToRevision`, and `ReservationPolicyResolver.ResolveValue` read/convert authoritative values, validate bounds, and recover exact historical revisions. This is static source evidence, not confirmation of installed database seed values, Owner UI writes, or every production call path. Missing material evidence remains unknown for advisory reads; independent proofs survive. Guarded writers retain their existing fail-closed/retry behavior. The accepted isolated PostgreSQL closure exercised nondefault persisted values (§7.1). Installed configuration and Owner publication remain separate integration checks.

Acceptance examples (fixtures, not measured outcomes): accepted 4h protection remains after current site policy becomes 2h; an otherwise equivalent reservation accepted at 2h protects at its own boundary. Nondefault occupancy validity moves the rolling horizon without inventing departure; 15m commercial buffer blocks overlap until exclusive end while valid zero permits adjacency; missing/invalid/ambiguous policies never invoke guessed defaults. Test no quota, zero, positive and invalid evidence separately; persisted existing H survives current policy change. Report exact source-to-calculation trace and any unrelated policy gaps for separate review.

### AV-11 — Bounded authoritative retrieval

Read applicable sessions (including relevant categories and locations outside ordinary stock), allocations/tails and owners, live holds, protection-relevant claims, accepted policy revisions, applicable quota, trusted site scope and known restriction fences. Batch by tenant/site and relevant family, read-only PostgreSQL RepeatableRead and one database stamp per batch; do not load unlimited history. Lookahead follows accepted effective protection, not fixed 4h. Existing internal bounds: up to 100 sites, 2,048 candidate/registered IDs per relevant bounded batch and 2,048 main fact rows per site/family with 2,049 sentinel; verify actual scope in source. Overflow is not proof a prefix is complete; no partial exact or unsafe lower bound. Maintain cancellation, no per-slot SQL, no concurrent queries on one EF context and no cross-service DB access. Facility supplies structural membership/eligibility only, not a duplicate occupancy manifest. Preserve five-second public search budget and independently bounded private call.

#### AV-11.1 — L01: technical limits are not parking business policies (lead direction)

Keep technical read/execution limits named, centralized by meaning and replaceable within Clean Architecture. They bound resource use, not a site's legal or physical capacity, entitlement or booking eligibility. They are system/deployment concerns, not Owner/site reservation-policy overrides. Driver inputs (radius, time selection, sort, page size) are separate again. Future typed, validated system configuration may be exposed to authorized Admins after review; keep the domain pure, pass validated limits/evidence through Application/Persistence, and keep producer/consumer compatible limits coordinated. Do not introduce an Admin DB/API, schema, runtime configuration provider, new dependency or infrastructure now. Preserve MVP values; no speculative abstractions. Eliminate duplicate independent constants for the same operational advisory limit within the approved inventory (`DiscoveryFactBatchQuery.SiteFactLimit` may reference `ReservationAvailability.AdvisoryFactLimit`; sentinel derived as limit + 1). This is an interim reuse choice, not the permanent Admin configuration design. Different semantic limits must remain independently named even if numerically equal.

| Technical limit at reviewed baseline | MVP value / boundary |
|---|---|
| Main operational facts per site/family | 2,048 trusted rows; 2,049 sentinel, never an admission cap |
| Registered resource IDs per bounded batch | 2,048; Facility currently bounds all examined registered slots, including incompatible ones; verify scope separately from Operations resource union |
| Site batch / catalogue | Up to 100 sites per batch; 1,000 total catalogue candidates in current public handler |
| Public execution budget | 5 seconds, existing linked cancellation |
| Public request bounds | Radius >0 and <=50 km; page size 1–50; paired stay <=24h and start <=7 days ahead; technical bounds do not replace effective booking policies |
| Private read safeguards | AV-22 §3.3, separate future contract and review |

At source pin `cc35d493`, Domain and Persistence both independently declare 2,048 for operational facts; `ParkingSearchHandler` contains the public validation, batch, catalogue and deadline bounds; Facility `DiscoverySlotCandidateReader` enforces its independent registered-slot cap. Avoid new duplicated magic values. If cleaner extraction requires changes outside the approved twelve-file inventory, document and defer the broader refactor; retain safe bounded behavior. Increasing a limit requires measured database/CPU/memory/latency and cancellation evidence, not only changing a number.

#### AV-11.2 — L02: localized exhaustion and independent completeness (approved implementation direction)

The AV-E2c.1b reader must select relevant reservation owners using correlated SQL `EXISTS` over Operations-owned allocation/session tables within the same local read-only `RepeatableRead` snapshot, not owner arrays derived from already truncated materialized rows. This is SQL in C# Persistence through EF Core/Npgsql, not an inter-service query message, cross-service database access or bypass of Application/Domain. Select the temporal/protection and owner-witness union once, then apply its own family sentinel. Preserve exact tenant/site/owner and matching allocation predicates, relevant tails, live/indeterminate holds, qualifying unlocated admission/released-owner relationships. Finding an owner does not prove effective allocation. No guarded behavior change.

| Condition | Required current behavior |
|---|---|
| Family <=2,048 and scope/identity/predicates exhaustive | Certify that family (including complete empty); material dependencies must independently be established. |
| Family returns sentinel 2,049 | Invalidate that population and material dependencies; no truncated prefix as exhaustive, no unsafe positive lower bound. Preserve other independent facts/blocks and healthy sites. |
| Visits overflow | Visits and derived Admissions incomplete; valid named commercial/protection blocker can survive if Reservations and Allocations independently complete. |
| Allocations overflow | Effective assignment proof incomplete; reservation selection can still be exhaustive through same-snapshot SQL witnesses; do not infer released original bay or proven replacement. |
| Reservation union overflows | Reservations incomplete even if each separate selection branch would fit. |
| Missing effective interval policy | Point G may remain independently known; no positive B from point-only query; known zero quota/structural or other independently proven impossibility may establish B=0. |
| Site count not established | Unknown is not zero; retain site if ordinary search and other filters pass. Current wire maps exact W (nonnegative projection) or B; min-only/unknown null, `availableOnly` excludes them until AV-29 cutover. |
| SQL/transport/transaction failure, cancellation, unbindable scope | Existing error/cancellation path; never successful empty. Attributable invalid families may degrade only when safe; no cross-tenant leakage or hiding integrity errors. |

Use independent PointStock/StayStock/Visits/Admissions/Reservations/Allocations/Quota certificates. Legacy interval candidate membership proves only original-stay stock, not exhaustive point stock. Remove obsolete `PhysicallyOccupied` / `ExcludedWithPossibleOccupants` inputs and corresponding vetoes only with authoritative replacement and fresh DB closure. Keep structural state/edit-hold and legitimate identity and applicable existing public freshness/private input-age fences. Do not claim Facility's current contract already supplies the stronger AV-22 evidence.

#### AV-11.3 — L03: priority and graceful search scaling (approved direction; broader work deferred)

Prefer useful results first when a Driver expands radius or time. Prioritize independent **site calculations**, never truncate a site's relevant fact family according to proximity, insertion order or other arbitrary ranking and certify it complete. For distance search, nearest-to-farthest with deterministic SiteId tie-break is the intended scheduling priority. Apply inexpensive safe category/lot/radius/keyword filters before expensive reads when possible. Retain full scope validation, correct final ordering, freshness, cursor/digest, price/filter and dependency behavior. Price ranking requires authoritative prices; availability ranking requires authoritative counts/quality across the relevant population. Closest-first evaluation alone cannot establish cheapest or highest-availability results.

At the reviewed baseline, catalogue pages arrive in SiteId order, keyword filtering precedes enrichment, candidate/pricing batches precede final radius/category/lot filters and ranking. Facility throws `CATALOGUE_UNAVAILABLE` on aggregate registered-slot overflow; Operations validates its batch resource bounds and fails catalogue overflow; the public five-second deadline yields `504 DEPENDENCY_TIMEOUT`. These whole-request behaviors are not solved merely by site-local fact overflow handling. Do not silently truncate catalogue, return a false exhaustive ranking, or reinterpret unevaluated sites as full. Keep existing errors where safe partial-response support is unavailable.

AV-E2c.1b retained the existing scheduling. Low-cost early filtering and distance scheduling remain deferred under L03. Full graceful search exhaustion is a future separately reviewed extension: explicit complete/partial result and not-evaluated semantics, bounded budget-aware site batching, compatible Facility limits and possible adaptive splitting, truthful sort/rank and continuations, deterministic ordering and coordinated FE/chatbot interpretation. No new cache, worker, queue, scheduler, retry storm or infrastructure authorized. Technical configuration and these search improvements remain future work unless explicitly approved after measurement.

### AV-12 — Request-scoped indexed facts only

Normalize/index once per request or separately approved bounded reconciliation-triggered evaluation (AV-30.1) by trusted site/category/resource/session/reservation/allocation/pool identities and discard derived facts after use; no durable calculated-state projection. Direct point predicates, meaningful temporal interval boundaries, one resource compatible throughout the relevant stay and commercial constraints; no minute-by-minute simulation. No persistent availability table, new temporary DB, stored lower bound, cross-request cache or scheduler. The Operations DB read snapshot is not the withdrawn Facility topology/occupancy snapshot.

### AV-13 — Performance and caching gate

Measure actual SQL counts, rows, domain duration, memory, end-to-end latency, p95, max manifest and cancellation/overload under representative load. Sparse historical six-SELECT evidence is not a production SLA. New cache/index/infra needs measured need and separate approval; no Redis/IMemoryCache or stale authoritative count fallback. No independent speculative availability worker. The approved AV-30.1 bounded reconciliation-triggered recalculation is a specific event-driven exception to request-only invocation, not a periodic worker or cross-request cache.

### AV-14 — Time selection and integration

User selects time/category; backend evaluates authoritative facts supplied for that purpose when invoked. FE/Facility join actual registered SlotId and proven model mapping; no local recalculation. Use event-driven invalidations and authorized refresh (AV-30), current versus projected labels, no frontend polling or network boundary timer. Time may change protection/hold/restriction/forecast without a write; existing public as-of remains, but no mandatory private evaluation timestamp or response-age coordination. Refresh on user action/activation/reconnect/relevant event. Accept transient advisory lag; no promise of instant time-only updates. Reuse actual existing Facility maintenance activation events for affected evaluation and refresh (AV-30.1); no new boundary scheduler/hint without approval.

### AV-15 — Public API and evidence

Preserve `GET /api/parking-search`, anonymous discovery, keyword with Vietnamese accent folding including đ/d, location/radius/category filters, independent prices, distance/price/availability sort, bound 5-minute cursor/digest and 409 SEARCH_CHANGED on relevant drift. Preserve `GET /api/me/discovery/last-booked-location` for authenticated Driver, latest eligible confirmed/allocated/parking/completed site, GPS→history→manual with explicit manual override. Do not add per-resource arrays to public search. AV-29 changes exact/minimum/quality and positive filtering/ranking; update active FE/chatbot consumers together. Distinguish dependency failure, known closure, exact zero, zero lower bound, unknown and mode-inapplicable. Do not invent known zero from missing stock or unsupported motorcycle evidence. Earlier/stay eligibility is original `[S,E)`; local commercial buffer independent (AV-22 D05). Preserve unrelated pricing/auth/payment contracts.

### AV-16 — Approval discipline

Read root/nested AGENTS.md, ai/AGENTS.md, ai/rule.md, ai/architecture-reference.md, applicable user instructions and latest SmartPark Coding Skill (v1.0 plus amendments or newer). Exact files to add/modify/delete, replacement rationale, dependencies, risks, alternatives, contracts/schema/infra and focused test plan require review. One named type/file, no speculative abstractions. No automatic stage, commit, push, pull/merge, rebase, stash/reset or branch change. No unapproved packages, infrastructure or shared DB mutation. Distinguish static source, agent-reported test, controlled synthetic, real PostgreSQL, real broker, deployed and manual acceptance. AV-31 supersedes default migration/compatibility requirements.

### AV-17–19 — Lifecycle and evidence

AV-17: independent flags; PROTECTED for applicable advance protection; usable effective assignment may display RESERVED while later protection remains present; no fulfillment from color, allocation lead or claimant coincidence. Preserve actual/forecast and finite allocation tails. Confirmed 10:15–12:15 with P=4h protects from 06:15 inclusive; earlier 07:00–09:00 or zero-buffer adjacent valid if other constraints allow.

AV-18: reviewed quote consumes none; positive live unpaid hold blocks relevant commercial overlaps while live, no confirmed advance protection, ordinary effect ends at H regardless of delayed durable expiry; zero-deposit confirmation independent of receipt linkage. Terminal entitlement releases do not erase occupation.

AV-19: accepted resolved valid protection duration first, exact recoverable authoritative accepted revision second. Missing/invalid material evidence never guessed; use localized bounds only if proven. Malformed H gives no indefinite right. Preserve actual historical financial and policy evidence; no speculative backfill. Current/future/interval policies selected by purpose; don't block an independent value on unrelated missing policy.

### AV-20–21 — Ordinary headroom and advisory gate

Retain exact canonical signed `W = G - R - U` for complete consistent current CAR facts. G = distinct generally available ordinary compatible resources; R = at most one additional ordinary accommodation obligation per independently occupied effective bay with unfulfilled applicable protection (temporally compatible successive reservations deduplicate); U = independently admitted compatible vehicles not already represented by actual consumption or applicable effective entitlement. Do not offset R with fixed backup, fabricate a spare assignment, double charge correlated claim/session, or turn unresolved demand into invented release. Actual located vehicle in an excluded bay is not automatically ordinary demand, but independent unfulfilled ordinary entitlement may still matter. An unlocated vehicle is a normal countable obligation, not inherently unknown. Apply resource-local uncertainty and bound proof per AV-27 if exact cannot be established.

| Five eligible ordinary CAR bays; otherwise complete evidence | G | R | U | W |
|---|---:|---:|---:|---:|
| Empty/unrestricted | 5 | 0 | 0 | 5 |
| S1 empty, protected | 4 | 0 | 0 | 4 |
| S1 occupied by unrelated A, unfulfilled protected B | 4 | 1 | 0 | 3 |
| B fulfills current S1; compatible later C/D protect S1 | 4 | 1 | 0 | 3 |
| One other bay designated fixed backup in previous scenario | 3 | 1 | 0 | 2 |
| Add sixth fixed backup to original five-bay occupied/protected fixture | 4 | 1 | 0 | 3 |
| A remains S1; B genuinely reassigned to empty S2, no other S1 claim | 3 | 0 | 0 | 3 |
| Five empty ordinary; one independent unlocated admission | 5 | 0 | 1 | 4 |
| Same vehicle observed on S1 | 4 | 0 | 0 | 4 |
| Same vehicle verified departed | 5 | 0 | 0 | 5 |
| A on protected S1 and three independent unlocated | 4 | 1 | 3 | 0 |
| Fourth independent unlocated (advisory gate) | 4 | 1 | 4 | -1 |
| Five occupied ordinary plus two independent unlocated | 0 | 0 | 2 | -2 |

The lead approved nonnegative public projection `max(0,W)` for known exact W; Operator signed deficit remains. Unknown is not zero; a deficit is against ordinary budget, not necessarily physical stall overcapacity. A known independent closure/policy zero has its legitimate scope. No mandatory W gate rejection or extra admission lock. Operator may admit despite zero/negative/unknown; preserve all genuine scope/identity/concurrency safeguards. AV-E1b mandatory enforcement withdrawn. AV-25 permits exceptional parking override; no automatic fine, no assumed free turnaround or new fee/settlement rule. AV-28 supersedes earlier future W inapplicability.

## 3. AV-22 — Revised private resource read and Facility composition (D01–D06)

The earlier AV-E2b architecture remains approved with these explicit amendments. Historical physical manifests, excluded-occupancy attestations, occupied-set equality, physical age/coverage gates, and exact-only/current-W-only response examples are withdrawn. Do not implement their JSON unchanged. The simpler wire/evidence and authorization directions in §3.5 are Lead-confirmed; exact revised wire spelling and validation inventory are next review deliverables.

| Decision | Binding direction |
|---|---|
| D01 | One advisory `POST /internal/discovery/v1/resource-availability:read` per explicit authorized site/category/time evaluation. One existing canonical batch reader invocation and bounded local DB snapshot. No reverse Facility call, remote mutation, reservation token or per-slot fan-out. |
| D02 | Dedicated scoped short-lived Facility RS256 JWT; exact capability `discovery:resource-availability:read`, trusted Facility issuer/subject/sender `SmartParking.FacilityService`, exact audience `SmartParking.OperationService`, signed nonempty tenantId/siteId. Validate before facts; scope from trusted original Operator authorization. No browser bearer, shared-key fallback, shared private key or broad prefix bypass. |
| D03 | Operator-first: Facility validates user JWT, established Operator role, assigned-site relationship and tenant/site scope, independently of mutation permission. No SLOT_OVERRIDE/monitoring permission/account-permission matrix check for this read. Redact last. Signed W only for authorized scope. No hidden/private IDs, plate, account, reservation/session/allocation identity, payment or policy snapshot/correlation data in read result. Driver/public use sanitized aggregate; Driver 3D privilege expansion separate. |
| D04 | Bind structural owner evidence to publication/configuration UUID, immutable asset/mapping revisions, exact site/category/purpose and eligibility for the requested selection. Retain only structuralObservedAt as private wire evidence time for simple configured input-age validation. Operations DB evaluation time remains internal. No private eligibility validity interval, returned DB timestamp or response-delivery requalification. No Facility occupancy clock. Preserve bounded transport, scope, failure and quality. See §3.5. |
| D05 | Facility eligibility covers original half-open stay `[S,E)`; Operations alone applies commercial `[S,E+buffer)` and accepted claim ends once. Maintenance/restriction, occupation, financial effects and physical clearance independent (AV-26). |
| D06 | Exclusive named CAR first. Localized unknown and certified minimum; preserve independent geometry and trustworthy facts; no fallback Facility count. AV-D1 named motorcycle evidence gate remains; AV-D2 pools deferred. |

### 3.1 Three independent read / write paths

```mermaid
flowchart TD
  D[Driver or chatbot] --> S[Operations public parking search]
  S --> F[Facility catalogue and structural eligibility read]
  S --> P[Payment pricing read]
  S --> E[Shared Operations evaluator]
  O[Authorized Operator 3D] --> L[Facility operational layout]
  L --> M[Authorized registered model and structural evidence]
  M --> Q[One private Operations read]
  Q --> E
  E --> J[Facility joins authorized results by SlotId]
  J --> O
  R[Driver reservation] --> A[Independent Operations quote and admission]
  A --> B[One-time Facility original-stay eligibility via broker]
  A --> C[Local guarded commitment and Payment coordination]
```

No reverse callback from Q. Facility closes its read transaction before making the private call. Public search does not call the private Facility-consumption endpoint or require 3D model evidence. Facility read-only structural snapshot/manifest is a request-local owner read, not persistent Operations hierarchy replica (SPARK-273 D09 withdrawn) or occupancy attestation. Retain approved one-time broker reservation check; exact reuse for slot scan is subject to AV-24 review.

### 3.2 Revised evidence/result concept (not final DTO)

Request: trusted tenant/site/configuration UUID; immutable asset and registered mapping revisions (opaque strings max 128 characters); category; explicit current/futurePoint/interval discriminator; structuralObservedAt (sole private wire evidence timestamp; configured input-age check); whole-site registered category membership with separate known/unknown eligibility and fixed backup; independent authorized visible population and completeness. Complete inventory is not the same as all slots eligible. A known restricted, inactive or fixed-backup registered CAR is not missing stock. If a visible ID is independently established as registered CAR, omission from an applicable complete registered CAR population is contradictory regardless of ordinary eligibility or backup designation. Point/stay completeness is separate from known attributes; private validator enforces stronger membership without gratuitously changing shared callers. Include enough registered scope to preserve actual occupancy for authorized visible backup/restricted/otherwise excluded slots. Visible filtering must never define site totals. A complete empty list is distinct from omission/partial. Validate duplicates, scope, contradictory identity, category, cross-population binding, union bounds before SQL. No Facility occupied IDs, possible-excluded-occupant attestation, ordinary physical coverage, physical freshness or `ExcludedOccupantCoverageUnknown` compatibility flag. Do not infer vacancy from a missing local record or synthesize IDs; Operations reads authoritative recorded sessions and correlation evidence.

Response: bounded success envelope with server trace and necessary echoed scope/selection/revision bindings (not Facility timestamp echoes or returned DB evaluation stamp), independent completeness/quality, sanitized reason, exact/minimum/inapplicable G/W/B, actual and projected operational facts. Provide actual and target occupation for authorized visible IDs independently of calculation membership, from the same canonical evaluation and trusted facts; separate observation output does not enter stock, change G/W/B/R/U, add SQL or invoke a second evaluator. Visible-only rows return calculation:null; vacancy is not calculated availability or absence of a commercial claim. Restricted/backup registered CAR members retain canonical calculation rows. Preserve physical cross-category observations; no motorcycle capacity activation. Final row fields/intersection, excluded rows and historical removed occupied identities require exact mapping/privacy review. No synthetic mesh for retired slot; Operator can identify active occupant through separately authorized operational/session interface. Return only allowlisted fields and registered IDs authorized for the view; no hidden IDs or private correlation in errors/logs. Facility checks necessary binding, revision and existing view generation before joining, not response temporal validity; mismatched models neutral. Geometry remains available when dependency unavailable, but operation status unknown rather than local cached/inferred availability. No domain-record serialization.

### 3.3 Technical defaults and security acceptance (T01/T02 approved provisionally)

| Setting | Approved development/test direction |
|---|---|
| Trust | Dedicated named Facility bearer/policy, RS256 public verification key file (no private key), minimum 2,048-bit RSA proposed and reviewed; production issuance/TTL/rotation and signer authority unresolved |
| Feature | Disabled by default; bounded 503 DEPENDENCY_UNAVAILABLE if unavailable, preserving unrelated service startup/authentication |
| Scope | One site/category; union max 2,048 registered IDs; bounded fact families separately |
| Request/response | 1 MiB actual request bytes; 768 KiB uncompressed UTF-8 response provisional, remeasure revised maximal DTO; no truncation |
| Selection | Up to 24h stay and seven days ahead for point/start, UTC; enforce authoritative DB boundary, not a booking policy |
| Local budget | Operations 1,500 ms from entry through body read, validation, DB, evaluation and response preparation |
| Dependency | Facility 2,000 ms max capped by outer remaining budget; margin not guarantee |
| Concurrency | 16 private evaluations per instance, separate public limiter; zero queue, zero inline retry |
| Structural input age/skew | Retain provisional configured 30s maximum structural input age, 5s positive clock skew for timestamp sanity only; reject expired input through bounded timeout path before calculation. No private result-age limit, eligibility validity certificate or delivery-time temporal checks. |

Proposed config prefix `Discovery:ResourceAvailability`, `Enabled=false`, `FacilityPublicKeyPath` (exact implemented keys to document). Dedicated scheme/policy names previously proposed `FacilityDiscoveryService` / `FacilityResourceAvailabilityRead`. Route exception and default bearer forwarding require selected action metadata, exact canonical POST path/method, real host routing order. Reject aliases independently; do not weaken other `/internal`, pass-plan or consumer routes or trigger browser JWKS for canonical Facility request. Named authorization independent of forwarding, validate algorithm, issuer/audience/sub/sender, exact capability, signed scope, unambiguous token/claims, expiration, issuance and bounded lifetime. Actual key distribution/rotation and role/assigned-site authorization proven before activation; ephemeral keys for isolated tests only. Disabled invalid trust fails closed without taking down unrelated routes. Body and signed scope match before reader. Presence-sensitive JSON, duplicate keys/IDs, bounded depth/lists/bytes including chunked, no unsupported encoding, no unbounded allocation; separate limiter before expensive processing, cancellation through DB and serialization. Bounded errors `success:false`, `code`, generic message, `errors:[]`, trace; no-store throughout. Proposed 400 validation/unsupported, 413 overflow, 401/403 auth/scope, 429 overload, 503 dependency, 504 timeout; exact precedence and reason vocabulary reviewed with DTO. Keep DB evaluation time internal; never invent an evaluation or attach its timestamp to the private response. Preserve existing public provenance. A valid degraded result differs from request failure. No implementation of old physical-coverage reason required.

The input-age check is a simple request admission safeguard, not an eligibility guarantee or business policy. Check structuralObservedAt against the server clock before canonical fact retrieval; use the configured limit and bounded existing timeout/error vocabulary. Do not repeat the check at response delivery, re-read Facility, derive validity intervals, time out a previously evaluated result due to its age, or track client application time. Existing execution deadline remains separate. Age does not apply to an individual scan, unchanged active visit or idle bay. Internal DB time still anchors all canonical business projections. Existing public .2a delivery checks remain intact under D19. Document actual keys/defaults/units, measured maximum payload and p95, cancellation/limits/failure semantics and production qualification separately. No production measurement claimed.

### 3.4 D05 acceptance boundary

Reservation A 09:00–11:00, accepted buffer 15 min; maintenance 11:05–12:00. A remains eligible on original stay; 11:14 next booking conflicts commercially, 11:15 passes buffer but fails maintenance. Maintenance at 10:59 overlaps A; at 11:00/11:05/11:15 it does not. If A remains at 11:05/11:15, show occupied and restricted; no synthetic release. A restriction's end removes only that restriction. Verified movement or departure changes actual occupancy, independently of all closures. Buffer grants no free/paid time, guaranteed exit or maintenance exclusion. Apply AV-26 for occupant communication and physical clearance. No cancellation/reallocation solely from buffer-only overlap.

### 3.5 Lead-confirmed private contract simplification and authorization (1 December, v0.11)

| Decision | Binding disposition |
|---|---|
| E2B-D07 | Private contract direction accepted subject to P01–P08 as narrowed below. |
| E2B-D08 / D15 | Extend the same canonical evaluation with a separate authorized visible occupation collection; one snapshot, one evaluation, no additional SQL or changes to calculation population/totals. |
| E2B-D09 | Visible-only resource returns actual/target occupation and calculation:null. No inferred calculated availability. |
| E2B-D10 | Preserve independent valid facts when other material evidence is missing; no new eligibility certificates or response-validity coordination. |
| E2B-D11 | Retain provisional technical limits except superseded private temporal checks. |
| E2B-D12 | Observation-first delivery: .3a canonical extension, .3b private JWT transport, .3c isolated PostgreSQL/technical qualification, .4 actual integration. |
| E2B-D13 | Targeted read-only contract/plan revision before implementation. |
| E2B-D14 | Earlier echo/timestamp proposal superseded by D18 Option B. |
| E2B-D16 | End-user authorization uses valid JWT, established role and applicable resource assignment/tenant/site scope; no granular user permission checks or new permission matrix. |
| E2B-D17 | Dedicated Facility service JWT, exact service capability and signed tenant/site scope retained. Capability is not an end-user permission. JWT is the forward-looking authorization standard for new authorized HTTP/service calls; current SPARK-273 reservation saga is the explicit exception. Preserve its existing approved broker eligibility/payment flow and existing event trust; no user JWT on every event or broad legacy authentication rewrite authorized. Anonymous public search remains anonymous. |
| D18 | Option B explicitly approved: only structuralObservedAt on the private wire; configured maximum input age, bounded timeout if exceeded. Remove eligibilityValidFrom/Until, response evaluatedAt and echoed structural timestamps, private response-age/known-boundary delivery qualification. Preserve internal authoritative DB evaluation clock and target/stay semantics. |
| D19 | Preserve existing implemented public .2a DTO, asOf, provenance, delivery freshness, published service-window and cursor/filter/ranking behavior. Simplify upcoming .2b structural producer contract (no new validity certificates) and private AV-22 only; no retrospective public implementation rewrite. |
| D20 | Reuse existing Facility maintenance activation events and realtime paths; if missing, report dependency for separate review. No new scheduler/worker without approval. |

**P01–P08 review disposition:** P01 stronger registered identity vs eligibility validation; P02 localized independent evidence degradation (no certificate-expiry matrix, response-age fence or timestamp coordination); P03 shared occupation projection including cross-category, forecast horizon, coverage and unchanged existing callers; P04 reconciliation indicator advisory only, retain only if concrete consumer needs it; P05 exact selected-route security pipeline, dedicated JWT and isolation from consumer JWKS/legacy key; P06 real bounded request deadline and cancellation; P07 minimal existing error vocabulary; P08 exact per-slice add/modify/delete and test inventory. The private response carries necessary bindings, measures, observations and quality only; structuralObservedAt belongs to input. Time selection is still required; business policy times are not removed. Structural membership/scope, actual evidence completeness, privacy, genuine restrictions, and independent proof remain mandatory. A valid degraded read is distinct from timeout or invalid binding. Do not introduce a new field-level temporal validity protocol.

**Example:** five vacant ordinary CAR bays S1–S5 and a visible occupied MOTORCYCLE S6, no independent obligations: G=W=5, B inapplicable in current mode. S6 receives actuallyOccupied:true, occupiedAtTarget:true, calculation:null. A vacant S6 yields false/false where established, not motorcycle availability. Changing visible floor does not change site totals. An occupied registered restricted/backup CAR remains a registered member and retains its canonical row; exclusion from ordinary stock is not exclusion from visibility. No modification of arithmetic, guarded writers or motorcycle booking/availability scope is authorized.

## 4. AV-23–AV-26 — Ownership, operational writes and real-world scope

### AV-23 — Facility authority, durable one-way facts

Facility locally authorizes and commits structure, registration, compatibility, backup, maintenance/emergency and site state, local audit and required authoritative fact atomically. Result determined by local commit; no Operations approval, acceptance token, synchronous hold/impact veto, completion receipt dependency or confirmation that reconciliation succeeded. A future schedule is published at commit, not deferred until activation. Reuse an existing actual maintenance activation event, if present, for affected recalculation and refresh (D20); no new activation scheduler by default. Required domain capture independent of optional layout switches/no-op publishers. Broker outage after commit delays delivery, not reverses Facility success; staging failure rolls back the local change. Durable subscription established before activation, stable event/change identity, scoped business ordering/revision, explicit affected IDs including old/new membership and removal identities, effective interval or open end, actual amendment/cancel/release and idempotent processing. Actual required facts and delivery are not obsolete worker polling. Exact event contract, existing producer/subscriber inventory and bounds require review. No Operations hierarchy replica or new topology synchronization under D09. Facility resolves affected IDs; no bare unit/empty site set silently treated as full scope.

Operations reacts under its own guards to affected commercial entitlements. Restriction-first: retain minimal local authoritative restriction/removal fence or demonstrably equivalent guard, not whole Facility hierarchy. Entitlement-first: reconcile affected effective claims against original stay, preserve accepted rights/history, actual occupation and independent payment evidence. Both orderings and settlement races must be verified; late invalidated entitlement must not resurrect. Future unfulfilled holds/confirmed reservations/effective allocations use D08 and SPARK-402 policy for recovery/cancellation, Payment for genuine financial disposition. Active physically present occupant is governed by AV-26; no automatic movement, reassignment of that occupant or session closure triggered by infrastructure event. Do not confuse a later independent unfulfilled reservation with an active occupant. Accepted propagation window is not distributed atomicity or instant emergency physical clearance. AV-30.1 requires an explicit bounded availability evaluation after applicable Operations reconciliation commits, followed by scoped view invalidation; this does not require Facility acknowledgement or make advisory calculation success a condition of durable business reconciliation. No new schema or event design authorized yet; required live safety/recovery evidence preserved, no elaborate development-only bootstrap/drain by default (AV-31).

### AV-24 — Operations occupancy authority and candidate deletion

Operations owns committed admission, actual `CurrentSlotId` / `LocationScannedAt`, verified exit, movement and operational allocation. Facility and FE react to Operations committed facts or compose the authoritative read. No independent Facility occupancy certification, duplicate write, acceptance, release or compensation dependency. Target: Operator/scanner reports observation → establish authorization and registered-resource binding using minimum read-only Facility eligibility evidence where necessary → existing Operations-local vehicle/site/slot guards and transaction → record genuine actual location/appropriate fulfillment, stage required operational facts → commit, return local result, publish post-commit invalidation. No Facility transaction/remote occupancy mutation. Departure from established location needs no new Facility read to release; verified actual departure distinct from financial settlement. Preserve historical identity even when active registration is removed.

Read-only owner verification is legitimate: slot identity, tenant/site, category, structural eligibility/restriction facts. Prefer existing one-time owner eligibility mechanism when suitable; exact transport/reuse and timing under local guard require source-backed plan. No trust in browser-selected identity, no persistent complete inventory projection. Eligibility verification informs authorization and exceptions; it must not veto a valid actual observation merely because the bay is restricted. Do not remove independent safeguards until replacement proven. Any inability to validate an actual observation (unknown/foreign ID, contradiction) requires authorized correction, not fabricated move. An already recorded historical location remains valid evidence even after registration retirement. Facility event propagation does not substitute for physical safety.

**Pinned source inspection (not deletion authorization):** at `ad9add9a12f155eeda0bab9dbadb3c7a62456e38`, `ScanParkingSessionCommandHandler` invokes `GateSlotOccupancy` and remote `IOperatorGateSlotClaims.ClaimAvailableAsync`; `ParkingGateSlotClient` uses Facility claim/release with compensating lease; Facility `OperatorGateSlotRepository` independently writes OCCUPIED/AVAILABLE; `SimulatePaidGateDepartureCommandHandler` / `GateDeparture` include remote release; `OccupancyProjectionRepository` and `OccupancyProjectionWorker` also project Operations occupancy; `OperationsConcurrency` supplies local site/vehicle guards. Current source is not proof of final sufficiency. Inspect real current callers and PostgreSQL constraints.

| Removal candidate | Replacement/condition to prove before deletion |
|---|---|
| IOperatorGateSlotClaims, IOperatorGateSlotLease, ParkingGateSlotClient remote claim/release/compensation | Local Operations physical guard, atomic movement/departure and idempotence; retain any independently necessary read-only owner methods |
| GateSlotOccupancy, ScanParkingSessionCommandHandler, GateDeparture and demo paid departure | Refactor only relevant remote mutation duties; keep genuine session/authorization/financial safeguards and observation semantics |
| Facility claim/release commands, handlers, routes, DI, repository and associated physical guards | Inventory all active callers; retire only replaced remote occupancy responsibilities; preserve structural validity, owner mutation safety and required consumers |
| Facility duplicate occupancy projection, release ledger/watermarks, workers/handlers and local availability math | Target direct read composition; preserve only specifically justified independent active use until replacement; no new passive replica by default |
| DiscoveryCapacityScope.PhysicallyOccupied and ExcludedWithPossibleOccupants, occupied-set equality branch, old coverage/watermark DTO | Replace with explicit structural evidence + authoritative Operations facts; inspect all active public/guarded readers, remove obsolete representations together rather than permanent compatibility flag |
| Facility structure snapshot/acquire/release, impact veto, acceptance metadata and redundant workers | SPARK-405 separate owner-local facts + Operations D08 guard; exact live dependencies and genuine rights/financial effects must survive |

Keep Operations durable committed fact publication (including existing occupancy outbox where still needed), not automatically delete all workers. No new worker solely for calculation or UI. AV-30.1 uses the existing infrastructure fact consumer/reconciliation path, with no separate availability worker. Inspect legacy checkout, reentry, reservation/check-in, movement, manual/random demo, backup, pass-plan/Payment and audit paths, SQL constraints and failure ordering. Prove same slot concurrent claims cannot commit twice, same vehicle/session/site consistency, atomic move releases prior actual location, repeat scan idempotent, rollback no invalidation, verified departure/no payment-induced departure, valid wrong parking, no false release. Do not substitute advisory read result for actual guarded writer.

### AV-25 — Operator discretion, observation versus authorization

The lead approved exceptional authorized entry and parking override, including fixed backup and restricted bays in exceptional circumstances when physically possible/safe (e.g. emergency vehicle). Ordinary eligibility/W is advisory, not a hard rejection of all exceptional use. No override of tenant/site/actor identity, registered-resource binding, genuine physical exclusivity, actual unsafe/nonexistent space or duplicate active sessions. Preserve restriction/backup designation while occupied; do not convert to ordinary stock, remove closure, or erase an entitlement. Use existing authorization and audit mechanism where possible; explicit exceptional authorization/reason and precise UI/command semantics are review items, not new audit subsystem or mandatory W acknowledgement. Category exclusivity remains; no cross-category matching policy inferred from exceptional override. If an exceptional category conflict is genuinely needed, report rather than silently expand MVP.

| Journey | Required interpretation |
|---|---|
| Real-life | Operator authorizes check-in; Driver actually parks; a scanner/IoT reports verified location; Operations processes actual fact. No real device integration in this MVP task. |
| MVP | Manual/random/explicit slot picker after check-in simulates actual observation; authorized Operator can represent exceptional backup/restricted use and wrong parking. Inspect whether existing demo action is assignment, observation or both; separate responsibilities without unnecessary duplicate paths. |
| Expected/allocated slot | Check-in does not auto-occupy or assign expected slot. Actual scan at allocated slot can establish genuine fulfillment; actual scan elsewhere preserves expected entitlement and violation evidence. |
| Restricted observation | Record verified actual presence independently of permission to use; retain restriction, flag issue. Operator may exceptionally authorize safe use; system never declares unsafe physical work permissible. |
| Conflicting claim | Reject conflicting assignment, retain verified facts and require authorized correction; no double physical occupation. Invalid/foreign identity rejected. |
| Backup example | Five vacant ordinary CAR bays plus S6 fixed backup occupied by a verified emergency vehicle, no independent ordinary obligations: G=W=5. S6 remains OCCUPIED + BACKUP. Before location is established, independent unlocated admission may consume U; do not assume backup use from intent. |

Availability never implements a fine, automatic fee waiver, payment settlement, physical movement or new entitlement. Exact wrong-parking causation, violation and penalty workflow stays separately approved; preserve existing evidence. No new physical hardware or new demo-only duplicate business engine.

### AV-26 — Configuration authority versus real-world clearance

Owner may schedule, close, restrict or logically remove an occupied registered resource through Facility's authorized local edit. The system records the fact and notifies affected occupant and responsible Operator using existing supported channels (Operations resolves occupant identity; exact NotificationService integration/audience/idempotence to inspect). It does not automatically relocate or reallocate the already physically present vehicle, close its session, release actual occupation, invent replacement location, impose fine, settle payment or guarantee clearance. On-site Operator contacts Driver, prepares and verifies safe physical work area; actual demolition/work outside automatic software authority. An optional informational Operations read can assist without becoming an approval handshake. Only genuine subsequent movement/exit through normal scan/departure workflow changes actual location/occupation. Keep active occupant and historical registered SlotId addressable even when current layout no longer includes that mesh. No invented mesh or slot. Preserve history and accepted rights; any active occupant entitlement issue requiring more than recording/notification awaits actual operational action or separately authorized workflow. Future independent unfulfilled holds/reservations/allocations still follow D08 recovery (AV-23); commercial assignment is not actual movement.

Example: S1 occupied of five ordinary bays, no other constraints; G=4 before removal. Facility removes S1 from active inventory; G=4 among remaining four, session still at historical S1. Driver later genuinely moves to S2 → G=3, same active session; verified departure → G=4. These are controlled complete-fact examples, not proof W in an arbitrary linked entitlement case. Current physical location may remain on retired ID until actual movement; do not treat that as invalid unlocated session or delete real history. A change in geometry or restriction is not evidence of actual clearance. A new future booking cannot use removed/ineligible bay. Separate active physical occupant handling from future commercial recovery and financial disposition.

## 5. AV-27–AV-29 — Local uncertainty, certified minimum and public experience

### AV-27 — Shared exact/minimum calculation

The lead rejected whole-site suppression caused solely by one local disagreement and selected Option B certified minimum (not interval range and not estimated exact). Remove Facility-Operations occupied-ID equality as an availability precondition; a lagging display replica no longer independently vetoes Operations-owned occupation. Separate complete membership from per-resource eligibility, occupation and evidence quality. Known restricted/backup is deterministically excluded; unknown eligibility for a bounded resource doesn't imply all membership is missing. Genuine uncertain Operation facts or unresolved entitlement relationships must be localized to affected resources and possible obligations; do not treat uncertain bays as vacant. Use the same normalized fact indexes/evaluator for exact and minimum, not a parallel calculator. Preserve independently provable values and rows. If all admissible interpretations agree, exact may be known despite a local missing dimension; otherwise return separately certified minimum if supported, else unknown. Inapplicable is distinct.

**Proof obligation:** a certified minimum must be no greater than the applicable canonical result for every fact interpretation consistent with the trustworthy inputs and bounded uncertainties. Derive bounds from real identity/scope/correlation evidence; no guessing. A useful conservative (not necessarily tight) candidate is `G_min - R_max - U_max` for signed W, where G_min counts provably generally available ordinary resources and R_max/U_max are proven upper bounds on all additional deductions. Deduplicate exact correlated obligations; if using deliberately loose upper bounds, document conservatism and ensure safe coverage. Never claim bound just by counting green/free bays; unresolved allocation may affect multiple possible resources, missing accepted policy may affect protection, unlocated/linked visits may affect R/U. Exact G does not prove exact W; preserve independently known B. Use only provably whole-stay compatible resources for B_min, capped by proven applicable remaining quota lower bound (`min(C_min,Q_min)` if quota exists). No quota row/active cap is different from invalid/missing evidence; known policy zero retains legitimate scope. No speculative recovery demand, new assignment, or invented historical policy.

| Condition | Intended treatment |
|---|---|
| Facility projection lag alone | No degradation of authoritative Operations calculation |
| 100 ordinary bays, 19 known blocked, one genuinely uncertain, 80 proven free | G_min=80; W_min=80 only if R/U proven zero. With R_max=2/U_max=3, signed W_min=75. Exact may be null. |
| No relevant unlocated CAR or proven fully correlated linked admission | Missing immaterial dimension need not degrade W |
| Normal admission→scan→move→departure, independent unlocated demand | Count once, not unknown by default |
| Unknown protection/assignment evidence limited to known resource/obligation set | Exclude possible affected resources, bound additional deductions if defensible |
| Incomplete site/fact family, untrusted identities, global invalid policy, unbounded material obligations | No unsafe positive bound, no prefix treated complete; unknown where not independently established; genuine dependency failures remain errors |
| Floor/zone/display population incomplete | May affect rows only; never reduce independently known site counts |
| Exact signed W negative vs minimum negative/zero | Different quality; no clamping inside canonical engine. Public nonnegative projection cannot turn zero minimum into known full. |

Minimum zero may be mathematically valid but unhelpful, not proof of full/closed. Exact zero, lower-bound zero, unknown and inapplicable are separate. If no defensible signed bound exists, don't manufacture one. Bounds are advisory, not safety/admission permission, guarantee or policy enforcement. Need formal proof/controlled counterexamples and regression tests before implementation acceptance. Use actual fact population completeness and bounded per-family sentinel; no invented limits on obligations to get a positive number.

### AV-28 — Projected future-point W

Lead approved future point CAR headroom as a forecast with same conceptual accounting: `Wp(t)=G(t)-Rp(t)-Up(t)`. G uses projected occupation and applicable target-time claims/restriction; Rp accounts for projected independent occupation of protected bays and unfulfilled entitlement, dedup by effective resource; Up accounts for already admitted independent vehicles whose projected demand remains at target, correlated with known actual/effective claim evidence. Carry independent unlocated ordinary demand through rolling occupancy horizon under AV-04; independently effective reservation/allocation obligations (including tails) continue on own intervals. At forecast expiry actual session/location remains unchanged. Re-evaluation while active rolls horizon forward. No prediction of new walk-ins/unknown future reservations, no guarantee of future arrival vacancy; exact/minimum quality is conditional on the evaluated projection model. No implicit duration for future point. Explicit mode at equality; no merely deleting timestamp guard. A12 applies this rule to canonical and private point reads. Domain and Persistence share the exclusive, saturating ordinary-demand cutoff. Missing or invalid duration retains admission-owner selection where demand is possible. Resource observations retain actual occupation and independently effective assignments. Public future selection is to be designed on existing aggregate route; no invented API spelling. Current and future W applicable only CAR until additional category scope approval; interval W remains inapplicable.

### AV-29 — Exact/minimum public and English UI contract

Approved semantic extension, field names proposed: `availableCount` exact nonnegative public count or null; `minimumAvailableCount` separately proven nonnegative lower bound or null; `countQuality` (`exact | lowerBound | unknown`); as-of/selection/forecast context and sanitized reason as appropriate. An exact count may also return same minimum. Signed exact/minimum W internal/authorized Operator, nonnegative public projection for current/future, interval B nonnegative. Do not silently substitute minimum in exact field. Example exact `{ "availableCount":49, "minimumAvailableCount":49, "countQuality":"exact" }`; bounded `{ "availableCount":null, "minimumAvailableCount":48, "countQuality":"lowerBound" }`; unknown both null. A signed lower bound may floor to public 0 without proving exact 0. Define private G/W/B qualities and explicit mode-inapplicability in revised contract; no raw private causes/identity exposure. Existing pricing/history/auth independent.

`availableOnly=true` includes positive exact or positive certified minimum; excludes exact zero, zero lower bound and unknown. Availability sort uses confirmed count (exact else minimum), known evidence ahead of unknown, deterministic ties and digest/cursor changes consistent with ranked population. Exact ordering/ties/quality digest details in plan. Unknown remains discoverable without filter; filter-empty is no confirmed availability, not parking shortage. Failed dependency is not successful empty. Do not disable independent reservation review merely because advisory current count unknown. Update public FE/chatbot and active consumers together; no unnecessary compatibility adapters. All frontend representations **English**, including Driver, Operator, chatbot UI labels, legends and error/empty states:

| State | Example label |
|---|---|
| Exact positive | `12 spaces available` |
| Certified positive minimum | `At least 12 spaces available` |
| Known exact zero | `No spaces available` |
| Zero lower bound or unknown | `Availability unknown` / `No positive availability confirmed` (not full) |
| Future projection | `Estimated: at least 12 spaces` (or exact projected number, explicitly estimated) |
| Filtered empty | `No confirmed available parking found` and allow clear filter |
| Dependency failure | `Unable to load parking information` |

Expose as-of and forecast context; preserve independently valid price/geometry; no manual count from colors, no old `IsBookable` fallback as authoritative. Model status must show occupied plus protection/restriction/backup independently; signed site headroom is not another colored slot. Operator status of removed occupant remains in authorized operational interface even if mesh gone. Availability is not a capacity guarantee. No public privileged IDs or backup details by inference; final allowlists/redaction reviewed.

#### AV-29.1 — E2C2-D01–D09: approved 1 December public and structural design direction

| Decision | Disposition |
|---|---|
| E2C2-D01 | Public six-field Availability DTO: kind, availableCount, minimumAvailableCount, countQuality, asOf, reason. Both counts explicit nullable; exact populates both, lower bound never populates exact. |
| E2C2-D02 | Freshness independent of quality; one final delivery timestamp; known published closure boundaries checked locally; Facility-only closure asOf is the actual window observation and sourceAsOf.operations is null when no Operations evaluation supports it. Preserve truthful canonical DB provenance, stale withdrawal of both counts. |
| E2C2-D03 | Confirmed count sort, distance/SiteId ties, availability digest covers all ordered matches (SiteId, rank, distance, quality); exclude timestamp noise. Existing price and distance semantics; v3 cursor purpose, old v2 invalid, existing expiry and SEARCH_CHANGED. |
| E2C2-D04 / D08 | Retain existing Facility candidate endpoint and request; propose structural-only site membership completeness, nullable eligibility and fixed backup, genuine identity/category/scope, structural observation provenance; D18–D19 remove proposed current eligibility validity certificates. Approved for teammate contract alignment/source reconciliation only; exact .2b implementation separately gated. |
| E2C2-D05 | Controlled .2a only; keep exact-only official demo release until actual Facility/FE/chatbot compatible activation. No default dual contract or runtime feature flag. |
| E2C2-D06 | Three production files: Application/Discovery/Availability.cs, Application/Discovery/ParkingSearchHandler.cs, API/DiscoveryCursors.cs (under SmartParking.OperationService.*); six existing controlled HTTP tests/fixtures and existing public API doc, as in reviewed plan. Preserve canonical engine and reader. |
| E2C2-D07 / D09 | Accept temporary advisory lag from independent commits; retain implemented public .2a known service-window and freshness checks; private and upcoming producer do not add structural validity certificates or delivery-time coordination, repeated owner reads, locks, or synchronization infrastructure. AV-30.1 requires proactive recalculation upon actual infrastructure fact consumption, not elimination of all lag. |

C01: .2a corrects existing published service-window transitions and evidence freshness only, not per-resource structural validity. C02: update the database-gated 57-bay protection regression for source-derived expected minimum 56 (exact null, fresh lowerBound, included by availableOnly) after accepted protection evidence is removed, assuming the reviewed fixture conditions hold; the separately authorized C02 PostgreSQL run verified that expectation. Keep a truly unknown control. C03: controlled changes only, no Git/infra/activation. Current .2a controlled test inventory: ParkingSearchProtectionTests.cs, ParkingSearchEnhancementTests.cs, ParkingSearchHttpTests.cs, SearchTestCapacity.cs, SearchTestOwners.cs, SearchTestHost.cs under tests/Services/SmartParking.UserService.Tests; docs/03-design/api/SPARK-272-parking-search.md. These limits applied to .2a. Reconciliation remains separately gated.

For .2b propose `POST /internal/discovery/v1/slot-candidates:read` with existing site/configuration request, CAR and point/original stay; retain outer asOf/at/startAt/endAt/items (existing structural observation provenance; reuse rather than duplicate timestamp). Each item carries siteId, tenantId, configurationVersion, registeredMembershipComplete, slots; each slot carries slotId, nullable eligible and nullable fixedBackup. Explicit null distinct from omission. Exclusive registered category membership separate from eligibility; known restricted and backup resources remain members; trusted subset only with incomplete membership; no truncated or contradictory evidence certified. Facility evaluates structural eligibility for the requested point/original [S,E); Operations alone applies commercial buffer. D18/D19 withdraw eligibilityValidFrom/Until and certificate derivation from this upcoming producer contract; preserve existing public .2a behavior, existing asOf and published service-window checks, and do not add delivery-time per-resource temporal coordination. Exact category proof, shared selected-slot predicate/404A, source-backed compatible mapping and 512 KiB actual response proof remain joint review items. No Facility occupancy fields or model/asset binding in public candidate API; private AV-22 separate.

## 6. AV-30–AV-31 — Realtime and development-first cleanup

### AV-30 — Committed invalidation and refresh

Operations-originated occupancy/reservation/allocation changes directly invalidate applicable authorized frontend views after local commit. Facility-originated infrastructure commits have their own post-commit fact/invalidation path; Operations consumes required domain facts independently of optional UI relay. No mandatory Operations→Facility occupancy projector→Facility layout hint→Operations relay round trip. Reuse existing SignalR mechanisms and durable committed publication as appropriate; signals are hints, not calculated counts/authority. Facility composes one read on authorized refresh, not per mesh. Verify actual direct/relay consumers, flags and subscriptions under SPARK-409; delete unnecessary hop only after proving relevant events still reach active views (including bookings-only changes). No polling, periodic client requests, automatic retries or boundary-only worker for availability. Refresh on manual action, selection/category/site change, active view/resume, relevant committed invalidation and reconnect; coalesce bursts, ignore superseded generations, recover lost/duplicate/reordered hints by fresh authorized read. Idle clock boundaries may change advisory values without network request; private result does not need a delivery validity protocol. No instant idle guarantee. Scoped authorization/revocation and no sensitive identities in hints. Shared Owner/Driver hub R09 deferred absent separate approved need.

Facility maintenance/emergency finite ends are evaluated by time `[start,end)`, open end explicit; publish actual amendments, cancellation, release, formal termination, not a new fact solely because a known end arrived. Reuse existing maintenance activation events where available (D20); report missing producers separately, without adding a scheduler. Remove only effective restriction, never auto-restore occupied state or independently unavailable bay. Inspect ticker's expiry audit and notification effects and actual consumers; retire obsolete boundary worker after proving temporal predicate parity and agreeing audit disposition. If real autonomous obligation exists, propose smallest separately approved durable mechanism, not new polling. Existing required outbox delivery is different from periodic business-time recalculation. Do not automatically delete genuinely used outbox workers.

#### AV-30.1 — Proactive availability recalculation after infrastructure reconciliation (Lead-confirmed AV30-D01–D06, 1 December 2026)

The Lead explicitly requests that a material Facility change, once received by Operations, proactively trigger the affected availability calculation within the Operations reconciliation workflow, then an event enabling frontend/3D refresh. The Lead confirmed the following detailed interpretation. It supplements AV-23/26/30 and E2C2-D07/D09. Exact implementation contracts and source changes remain separately gated.

| Decision | Confirmed direction |
|---|---|
| AV30-D01 | Material committed Facility fact triggers proactive affected availability recalculation within Operations reconciliation. |
| AV30-D02 | Execute after applicable local commits or a successfully processed no-op; no affected booking is required. |
| AV30-D03 | Bounded current evaluation for affected supported site/category scope; other selections refresh on demand. |
| AV30-D04 | Existing scoped SignalR invalidation; no new persistent availability projection. |
| AV30-D05 | Advisory calculation failure cannot undo committed reconciliation or duplicate business effects. |
| AV30-D06 | Separate D08/AV-30.1 integration and verification; not part of AV-E2c.2a. |

**Workflow and authority:**

1. Facility authorizes and locally commits the structural change, audit and required durable authoritative fact atomically, then publishes using the existing approved broker/outbox path. The message is a committed fact initiating Operations reconciliation, not a remote command requiring Facility to wait for a result. A newly scheduled future restriction is published at commit so future selections can use it. When an existing Facility activation workflow fires a material event, Facility publishes the effective structural maintenance state and independently notifies Operations via existing event path; UI may display maintenance immediately without waiting for Operations. Do not require frontend render acknowledgement or synchronous Operations approval. Missing activation event is a dependency to report, not authority to create a scheduler.
2. Operations validates trusted tenant/site/change identity and affected resource scope, processes the fact idempotently using the existing/proposed D08 reconciliation path, and commits any applicable local fence, reservation/allocation recovery or cancellation under the approved guards. Preserve actual occupied sessions, financial evidence and outstanding rights; notification and recovery follow their existing separately reviewed rules. A capacity-affecting change with no local entitlement mutation still requires the refresh path. Do not wait for physical clearance, asynchronous Payment execution or unresolved longer-lived recovery to finish before an advisory refresh can occur; evaluate actual committed facts and uncertainty; subsequent material commits invalidate again.
3. After the applicable local reconciliation commit (or successfully established no-op), proactively invoke the same canonical availability reader/evaluator once for the affected bounded site/category scope, using a fresh applicable structural observation through the existing approved Facility read contract and committed Operations facts. Do not do network calls under local write locks or a write transaction. Reuse trustworthy material evidence already available if sufficient; a single owner read if needed is not a synchronization retry. Do not compute counts from event deltas, old UI state or a duplicate calculator. Default approved eager calculation is current mode for affected supported categories; whole-site totals include independent obligations, not only affected slots. Do not eagerly enumerate every future point, arbitrary interval, filter, page, user or view. Site removal/closure, missing or uncertain evidence must retain applicable known zero/unknown/error semantics, not invent stock. The exact callable path, category/scope handling and existing read dependencies require source-backed review.
4. On completion, publish a scoped post-reconciliation availability invalidation/refresh hint through existing supported SignalR integration. Required domain facts and optional advisory recalculation/notification are distinct: failure or cancellation of advisory evaluation must not roll back successful reconciliation or trigger duplicate cancellation/refund/financial effects. Log the actual degraded outcome using existing mechanisms; issue an invalidation where possible even if evaluation fails so the next authorized read can establish the result. Never publish a stale number as a fresh successful calculation. No new durable recalculation queue or retry worker. Required business-fact delivery retains its existing durability/idempotence rules.
5. Relevant authorized active frontend/3D views react to the hint using their existing refresh path, coalescing bursts and ignoring superseded in-flight view generations. Facility composes its own current authorized model/revision and one private Operations read per selected site/category/time when that integration is ready. Selected future point or interval must be re-evaluated for its own selection, never overwritten by a current result. Reuse existing compatible sanitized current-result delivery if available (D20); otherwise use the approved refresh hint. Exact transport remains separately reviewed; the default is a scoped invalidation, not a new push DTO or authoritative result store. Eager evaluation and a later authorized view read may both run the same engine; accept this limited cost rather than introducing a cache or push-projection authority. Public search/Driver realtime coverage remains subject to actual supported authorization/subscriptions; no new shared Owner/Driver hub or chatbot push requirement under this amendment.

**Consistency boundary:** A correct observation may become outdated immediately after either owner commits or before it reaches a client. Accept this transient lag; no synchronous Facility acknowledgement, distributed transaction, version chase, second owner validation before delivery, locks, leases, persistent calculated state, cache, periodic retry/polling, boundary scheduler, or per-mesh recalculation. Preserve implemented public .2a local checks. Private read uses only the simple structural input-age check; no eligibility certificate or response-age checks, no requirement to track frontend application. An unexpected later commit is handled by subsequent events/requests, not coordination at delivery. The existing quote/admission/physical guards and durable reconciliation remain independent and mandatory. An invalidation may arrive before an older response; reuse existing view-generation fencing rather than build a new ordering infrastructure. Lost/disconnected hints recover on ordinary authorized refresh/reconnect. No universal delivery-latency or idle-view guarantee.

**Illustrative outcomes (not executed evidence):**

| Situation | Expected behavior |
|---|---|
| 48 ordinary CAR bays, 8 occupied, no additional R/U; Facility restricts 5 free bays after a calculation of W=40 | Older 40 may be delivered. After receiving and reconciling the fact, a fresh bounded evaluation gives W=35 under unchanged remaining facts. Notify active authorized views to refresh. |
| Add/remove eligible slots without affected bookings | No fictitious reservation mutation; still perform the affected evaluation and issue refresh hint after successful processing. |
| Restriction affects an occupied bay and an independent future entitlement | Preserve actual location/session, reconcile future entitlement separately, calculate from committed facts (exact/minimum/unknown as supported); no automatic physical relocation. |
| Duplicate/reordered fact | Existing durable idempotence and scoped ordering prevent repeated financial/recovery effects. Do not require exactly-once UI hints; use scoped refresh and existing coalescing. |
| Calculation or owner read fails after local reconciliation commits | Keep committed business outcome, record failure and invalidate where possible; next authorized read may succeed. No fabricated count or repeated business reconciliation just to send a hint. |
| Future restriction scheduled now; time later crosses known boundary without another write | Publish schedule commit now; selected interval evaluates restriction. Reuse actual existing maintenance activation event when fired, reconcile/recalculate and notify views. If none exists, report dependency; no new activation/expiry scheduler solely for availability. |
| Active 3D view has a different time/category selection or old model revision | Refresh that exact selection using authorized composition; never apply the current aggregate as per-resource state. |

**Scope and gate:** This is a separately reviewed Operations D08/AV-30 integration requirement, coordinated with SPARK-403/405/407/409 and AV-E2b.4/AV-F. It is not part of the three-file AV-E2c.2a implementation, .2b producer or private route code approval. Review actual durable consumer, commit/ack ordering, reusable evaluator invocation, scope resolution, existing event/broadcast path and active FE subscriptions; propose exact file inventory, failure behavior and focused tests before implementation. Prefer existing paths; no new infra, schemas, event types or contracts automatically authorized. Controlled .2a development does not wait for this work. Live cutover requires the actual applicable producer, reconciliation and consumer prerequisites. The Lead subsequently accepted the English handoffs and bounded .2a implementation at their recorded evidence levels.

### AV-31 — Six updated coding rules (binding)

1. Delete obsolete or incorrect implementations when the approved replacement makes them unnecessary, including redundant workers, handlers, tokens, registrations, and associated code.
2. No legacy migration plan by default. Do not introduce compatibility adapters, dual execution paths, old-message draining procedures, or elaborate recovery mechanisms for development-only data.
3. Preserve genuinely working functionality. Do not remove unrelated code, shared contracts, or behavior still required by active services merely because it is old.
4. Maintain financial and concurrency correctness. Development-stage cleanup does not justify losing genuine payment evidence, introducing duplicate financial effects, or breaking capacity guards.
5. Regression testing remains mandatory. Verify affected workflows and relevant cross-service dependencies after changes.
6. Approval remains mandatory. The agent must explain what it intends to delete, why, what replaces it, and the regression risks before modifying anything. No automatic commits.

Supersede old default drain/dual-path/backfill/bootstrap-for-legacy-fixtures plans in the 29 November handoff. Preserve genuine outstanding rights, actual historical payment/operation evidence and active consumer requirements. No assumption that every installed record is disposable; any reset or schema/data change separately authorized. Required durable active fact capture, ordering, idempotence and safe startup/activation are not optional legacy migration. Do not build a speculative recovery infrastructure, but don't lose real committed effects. Existing Quartz reservation expiry previously approved for that purpose does not authorize a new availability scheduler. Preserve no polling, one named type/file, minimal reuse and user Git/manual acceptance.

## 7. Implementation status, dependencies and next gate

### 7.1 Verification ledger (recorded evidence, not fresh execution)

| Work | Accepted status and limits |
|---|---|
| Original SPARK-272 + Enhancements A–C | Backend discovery accepted: keyword, three sorts, digest cursor, last booked location, 32-request Postman handoff. Historical 109 baseline and subsequent 121 distinct passes recorded in v0.7; no new rerun. |
| AV-A/B/C | Source verification, shared evaluator, both AV-B corrections, accepted protection policy evidence, bounded fact batch and PostgreSQL gate accepted. Historical details in v0.7 annex. |
| AV-E1 | Public CAR current/whole-stay integration; real Operations PostgreSQL with synthetic owner HTTP fixture: 57→56 on protection; earlier/adjacent stays 57, one-minute overlap 56, missing evidence null. |
| AV-E1a / AV-E1a.1 | Signed W, deduplicated protection, independent unlocated accounting. Reported focused closure: 15 real disposable PostgreSQL tests, zero fail/skip (14 Operations + 1 public HTTP); disposable instance removed. Public 57→56→55→56; guarded plate/buffer and late entitlement controls as recorded in session. Sparse 6 SELECTs per batch for 1/10/100 sites; no loaded SLA. |
| AV-E2a | Accepted internal independent ordinary/visible membership. Pinned `ad9add9a12f155eeda0bab9dbadb3c7a62456e38`; agent reported 64 Operations + 2 HTTP focused passes, no new live PostgreSQL gate. Eight visible registered / five calculated CAR, G=4/W=3; narrower view same totals. AV-E2c.1b subsequently removed the physical-set contract and equality veto. |
| AV-E2b and Facility authority | D01–D06 and D05 B approved; amended contract and subsequent 30 November authority/minimum/future W/override decisions now consolidated. No production endpoint implementation. |
| AV-E2b.1 original plan | Agent read-only report identified local docs commit `ecd6dbdf16830f057c16a4155712cfe924ddfc91`, parent `ad9add9a12f155eeda0bab9dbadb3c7a62456e38`. Reported committed handoff blob `ebd09786008c110dda5afee54b8ff39d45f8e73a`, clean worktree, 1 ahead/0 behind live configured upstream. Reviewer verified uploaded older handoff blob and inspected parent source; remote docs publication not independently established. Latest amended upload may not be committed. Recheck all state; do not assume push failed or current remote is unchanged. Original .2 prompt withdrawn pending revised plan. |
| AV-E2b.1R | Read-only revised source audit accepted. Supersedes old AV-E2b.1 plan; no private transport authorization. |
| AV-E2c.1a | Canonical evaluator commit `df0c06423bdc4118163aeb760e6dbd49c147b7ee`; separate correction `cc35d49392b02ce0320b2ea60f07c343983d55da` independently source/diff-reviewed (+106/-7, three modified files). Advisory-only correction preserves independent named blockers with missing Visits, uncertainty for disputed assignments and guarded defaults. Agent reported 130 passed, 0 failed/skipped, solution 0 errors/37 warnings; reviewer verified assertions, not execution or warning delta. |
| AV-E2c.1b controlled implementation | Accepted at `b24f64e54e7a7b64894df14fb517fd7e4d96eaec`. Agent reported 136 required and 47 additional public search cases passed (183 distinct, zero failures or skips), solution build 0 errors and 36 warnings. Independent GitHub review verified production source and key assertions. The reviewer did not rerun the suites. |
| AV-E2c.1b PostgreSQL closure | Accepted at reported execution level. Fresh isolated PostgreSQL 16 exercised 14 reader/public, five guarded and four additional cases (23 distinct, 25 passing executions, zero failures or skips). Cleanup verified. Public HTTP used real Operations PostgreSQL and synthetic owner responses. |
| AV-E2c.2a | Accepted controlled implementation and C02 verification: 76 distinct controlled cases plus one isolated PostgreSQL test (77 distinct, 95 passing executions including 18 repeats), zero failures/skips reported. C02 actual DB facts supported minimum 56 after localized uncertainty, unknown/stale controls, positive filter and matching provenance. Earlier seven lifecycle checks asserted availableCount only; exact mapping separately controlled. No full C02 response captures/literal timestamps. PostgreSQL 16.15 disposable cleanup reported; NU1900 remains. Agent reports published commit `847ccadc3699d06f491ed816456bac96a6daf69a`, clean worktree, upstream 0/0; preceding reviewer independently retrieved relevant source at pin, not a full published diff audit or rerun. |
| AV-E2b.2 plan | Final targeted plan accepted and closed. The Lead approved A04–A07 and C01–C04 for the canonical observation extension. |
| AV-E2b.3a controlled evidence | Local worktree at `847ccadc3699d06f491ed816456bac96a6daf69a`. One new domain value type, five modified production files and two modified controlled-test files. Five empty ordinary CAR bays retained exact G=W=5 with an occupied or vacant visible-only motorcycle bay. All three modes retained their existing calculated rows and measures across view changes. The exclusive forecast horizon, evidence gaps, guard decisions and validated union were exercised. The 12 new cases, 20 Operations regressions and seven controlled public HTTP cases all passed, zero failed/skipped. SQL shape was checked without a connection. The [active session](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) records exact files, commands, startup limitations and results. Pending independent Lead review. |
| AV-E2b.3a publication and A08 | Lead accepted .3a. Independent review of published commit `628fc47fe2535154bf6f9e5cca9893e700ee894f` confirmed its ten-file inventory and reviewed production source and controlled assertions. |
| AV-E2b.3b published transport | Nine production files added, two host/middleware files modified, three controlled-test files added and two checkpoint records updated. The exact private POST checks the dedicated Facility JWT and input age, invokes the canonical reader once and joins authorized observations to registered calculations. Under `Discovery:ResourceAvailability`, `Enabled` defaults to false, `FacilityPublicKeyPath` requires a public RSA PEM, `MaxInputAgeSeconds` defaults to 30 (1–30), and `MaxResponseBytes` defaults to 786,432 (1–786,432). Fixed bounds are 1 MiB input, 2,048 distinct IDs, 1,500 ms and 16 concurrent requests with zero queue or retries. |
| AV-E2b.3b controlled evidence | T01–T12 covered both consumer-auth configurations with zero consumer JWKS calls on canonical requests. All 29 distinct cases passed at final disposition, zero skipped. The initial alias failure passed on its single targeted rerun. The 2,048-row interval fixture measured 704,701 uncompressed UTF-8 bytes. A 704,700-byte cap returned 503 before a success response. The .3c entry below records real database command counts and bounded performance. Deployed trust, actual Facility composition and the maintenance event chain retain separate gates. |
| AV-E2b.3c A10 evidence | One new Operations test file and two checkpoint records, zero production changes or deletions. PostgreSQL 16.15 on isolated loopback tmpfs, real OperationHost and scoped reader. PG01–PG10 passed at the levels recorded in the active session. Current SELECTs were 6/6/6/6/6 across no view, empty, one, 64 and 2,048 visible IDs. Snapshot and deadline/disconnect checks passed; all 16 permits served real reads after cancellation. For each main family, 2,055 applicable facts returned the 2,049 sentinel. The 2,048-row current HTTP response was 701,045 bytes. Across 96 sequential/concurrent measurements, the largest latency was 282.66 ms with zero timeouts or overloads. Both run containers were removed with zero remaining clients and matching infrastructure inventories. Thirteen distinct cases passed at final disposition over sixteen executions, including one corrected fixture assertion. A11 accepted these results. Independent review of the published qualification assertions is complete. |
| AV-D1 | Accepted investigation (Case B), production named motorcycle blocked on exclusive complete Facility inventory/eligibility; actual occupation owned by Operations. No motorcycle reservation activation. |
| AV-D2 | Deferred pooled capacity; no sufficient disjoint stock/membership/unit/correlation evidence. |
| AV-E1b | Mandatory headroom gate enforcement withdrawn; no mandatory acknowledgement. |
| AV-F | Pending real installed-service/broker/DB, frontend/3D, chatbot, Postman, representative performance and user manual acceptance. |

PR #105 historical review pin: `2df801ae27601e48bd2fc20aa87bd40237d49af0` against `cbcd29d8a94c6eef748ba321a6e96d313d151309`, reported open/unmerged 154 files. Recheck relevant current source, actual consumers and PR before scope changes; this does not authorize merge. Earlier SPARK-244 handoff and teammate alignment response are historical source evidence. No claim of fresh remote tip or present installed state. Earlier test suites overlap; do not sum historical counts as distinct or treat controlled fixtures as deployed acceptance.

### 7.2 Checkpoint order and proposed delivery milestone

| Checkpoint | Scope and exit gate |
|---|---|
| AV-E2b.1R | Accepted read-only audit. |
| AV-E2c.1a | Accepted source-reviewed domain evaluator and correction. |
| AV-E2c.1b | Accepted bounded reader and controlled regressions. See §7.1. |
| AV-E2c.1b PostgreSQL closure | Accepted isolated owner selection, sentinel, snapshot, persisted policy, replica-lag replacement and guarded regression evidence. |
| Develop merge — complete | M01 accumulated scope merged in PR #122 at previously verified official `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a`. Historical combined checks and MR-I01 accepted; installed/manual acceptance pending. |
| AV-E2c.2 handoff alignment — complete | The Lead accepted the English Facility, frontend and chatbot handoffs and distribution manifest. Vietnamese search and chatbot localization remain supported. |
| AV-E2c.2a — accepted and published | 77 distinct passes at reported levels; isolated C02 complete; feature commit 847ccadc3699d06f491ed816456bac96a6daf69a reported published. Preserve demo baseline. |
| AV-E2c.2b | Joint structural candidate contract/producer/consumer alignment; teammate design handoff only; exact implementation separate. |
| AV-E2c.2c | Actual compatible Facility/public FE/chatbot/QA delivery, coordinated activation. Exact-only December 4 demo baseline retained until acceptance. |
| AV-E2b.2 | Final read-only contract and plan accepted and closed. |
| AV-E2b.3a | A08 accepted. Published feature commit 628fc47f independently reviewed. |
| AV-E2b.3b | Accepted under A09 at the controlled host level, published at `9b309ef7ea33065b4715df0cb0a337ba000d3291` and independently source-reviewed after publication. |
| AV-E2b.3c | A11 accepted the A10 qualification. Published source independently reviewed. |
| AV-E2d.1 | A13 accepted the A12 controlled implementation, published at `b35575dbcbf4dc9ad535de9e29e1f37a376de512`. Five production, seven test and two checkpoint files modified. The canonical CAR point evaluator and bounded owner query share the resolved exclusive projection cutoff. Private future W accepts signed exact/minimum and unknown, with partial evidence mapped consistently across point modes. V01–V12 and R01–R04 passed at controlled level. Final filters passed 30 Operations projection/contract cases, 14 guarded cases and 12 public cases. Of 56 distinct cases, 13 are new. All 44 repeated case executions passed. Three initial testhost connection failures occurred before discovery. The independent post-push review confirmed the fourteen-file inventory, production changes, assertions and checkpoint records. |
| AV-E2d.2 | A14 executed all four published cases once on isolated PostgreSQL 16.15. All passed, zero skipped. Full and motorcycle-only future views used seven SELECTs, eight for historical recovery. At +2h the 4h site returned 2,049 rows including the linked owner and unknown G/W. The 1h site returned 2,048 excluding its owner and exact 0/0. The healthy site returned 1/1. PG04 confirmed half-open buffered B=4/3 and exclusive cutoff G/W=0/0, 1/1, 1/1. The active session records scope, UUIDs, commands, preflight retry and verified cleanup. Independent review and Lead acceptance of .2 are pending. |
| AV-E2b.4 / AV-F | Joint actual consumer/security/broker/FE/performance/QA closure, docs and manual handoff. Keep evidence levels distinct. |
| Separate Operations write refactor | Inventory and propose local occupancy scan/movement/departure replacement and exceptional override path. Explicit delete/retain inventory and guard proof before code. Necessary trustworthy writer/producer changes gate live authority cutover, not controlled evaluator development. No automatic coupling to AV-E2 read. |
| Separate D08/Facility/realtime work | SPARK-403–409 and Operations consumer/recovery/notification coordination; approved AV-30.1 proactive affected evaluation and post-reconciliation invalidation. Source-backed exact plans and implementation separately approved; no dependency for controlled .2a. |

Ordering labels are tracking conventions; agent may propose a smaller safe order after auditing real dependencies. Do not force all D08 recovery/Facility work to finish before controlled read development, but do not activate live replacement where genuine active writer/consumer prerequisites are unproven. No independent partially insecure route, duplicated authority, or dual execution path to bridge milestones. Source review may identify existing genuinely usable paths; preserve them. No previous disposable DB/container permission carries forward.

### 7.3 Jira routing (existing issues; amendments proposed, not applied here)

Seven tasks SPARK-403–409 were previously created for Facility teammate. Earlier comments on 393–395, 399, 402 remain historical; this revision must be communicated before implementation. Verify live tasks and exact owner scope before any authorized Jira writes. Do not duplicate old issues or assign estimates/sprint changes without approval.

| Jira | Revised responsibility / handoff |
|---|---|
| SPARK-403 (High) | Facility durable authoritative maintenance/material infrastructure facts; no remote acknowledgement. Separate capture from optional layout flags; reuse existing activation events under D20, report missing producer. |
| SPARK-404 (High) | Separate restriction/infrastructure from Operations-owned occupation; retire duplicate occupancy mutation/projection once active dependencies safely replaced. No independent occupancy freshness attestation. |
| SPARK-405 (High) | Owner-local structural change; remove synchronous acquire/release and impact veto, unnecessary tokens/worker. Preserve real local integrity, active site state and financial effects; no default legacy drain. SPARK-393 runtime defect remains independent. |
| SPARK-406 (Medium) | Temporal restriction readers and ticker retirement, audit disposition and no synthetic release. |
| SPARK-407 (Medium) | Exclusive category structural evidence, revision-bound visible/ordinary scope, JWT/role/assigned-site authorized one-call CAR composition, simple input age only, visible-only occupation, no occupancy certification or local G/W/B math. |
| SPARK-408 (Medium) | Exclusive named motorcycle stock/eligibility, no duplicate occupancy calculator, separate activation; AV-D2 deferred. |
| SPARK-409 (Medium) | Direct Operations-originated invalidation; committed Facility-originated hints/facts; coordinate approved AV-30.1 post-reconciliation affected evaluation/refresh with Operations D08; reuse existing maintenance activation/refresh paths, no new scheduler; remove needless round trip; verify broker/DB/reconnect/privacy. |
| SPARK-393/394/395/399 | AddUnit dependency bug, slot search, zone filter, SITE/UNIT/SLOT maintenance scope respectively. Preserve evidence, independent regression and stable PR extraction. No claimed bug fix without test. |
| SPARK-272 / 274 / 275 / 276 / 277 | Discovery story/API/Operations/FE/QA; exact/minimum, projected W, revised private contract, active consumer coordination. |
| SPARK-402 | Allocation/recovery; preserve future commercial entitlement handling, not automatic relocation/reallocation of active physical occupant. Full D08 consumer separately scoped, including approved AV-30.1 availability refresh association; no new financial rules. |
| New Operations write-path package (proposed, no issue created) | Local scan/movement/departure guards, exception/observation flow, remote claims/leases deletion, active caller and notification dependency coordination. Separate from advisory read. |

Historical R01–R09 mapping: R01 no maintenance acceptance, R02 durable emergency facts/D08 consumer, R03 independent restriction/occupation, R04 owner-local structure, R05 temporal expiry, R06 shared AV-22, R07 exclusive named motorcycle/pool gates, R08 direct committed invalidation, R09 shared hub deferred. Keep independently stable PR fixes separable. Preserve genuine pass-plan/Payment owner-site/layout read use without introducing circular private availability calls. No Jira mutations in document creation.

### 7.4 Accepted reader scope and develop handoff

Historical pre-merge review evidence below (not current branch status). The accepted source review used feature `b24f64e54e7a7b64894df14fb517fd7e4d96eaec`. The subsequent published feature merge `51413d60f96d217175b5baf84da8fa18dc04b21d` incorporates develop `5934ea0401a9790fd139f493d32e1750056b6144` as its second parent. Develop still lacks the feature. At this check PR #103 was open and draft at `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`. D11 requires official develop integration. D12 assigns the shared booking entry to Booking FE. D13 gates enhanced search on privacy. See the [chatbot handoff](../handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md).

Approved production inventory (paths under `src/Services/OperationService/SmartParking.OperationService.`):

- `Application/Discovery/DiscoveryCapacityScope.cs`
- `Application/Discovery/ParkingSearchHandler.cs`
- `Application/Reservations/ReservationAvailabilityFacts.cs`
- `Persistence/Repositories/DiscoveryCapacityBatchReader.cs`
- `Persistence/Repositories/DiscoveryCapacitySnapshot.cs`
- `Persistence/Repositories/DiscoveryFactBatchQuery.cs`

Approved test inventory (under `tests/Services/`):

- `SmartParking.OperationService.Tests/CertifiedAvailabilityProofTests.cs`
- `SmartParking.OperationService.Tests/DiscoveryCapacityBatchTests.cs`
- `SmartParking.OperationService.Tests/DiscoveryCapacitySnapshotTests.cs`
- `SmartParking.OperationService.Tests/DiscoveryCapacityVerificationTests.cs`
- `SmartParking.UserService.Tests/ParkingSearchProtectionTests.cs`
- `SmartParking.UserService.Tests/SearchTestCapacity.cs`

The reader implementation and closure modified these twelve existing files (+883/−226). The Lead commit also added this decision record, bringing the committed diff to 13 files (+2,245/−226). Its production and test inventory includes the bounded reader and the isolated closure fixtures. Retain existing canonical Domain, guarded normalization/writers, policy resolver, DI, Facility producer and public wire. Advisory orphan pin whose session exists but reservation owner is unestablished must retain unresolved owner evidence, not invent entitlement or resurrect proven released owner; deduplicate pin/obligation. C01: same-scope owner selection independent of prefixes; never assume PostgreSQL LIMIT insertion ordering; verify omitted witness or expected owner union, matching predicate, foreign-scope and own overflow. C02: incomplete prospective policy cannot certify positive whole-stay B with point-only query; preserve independent proven results. C03: unchanged SELECT count is not performance evidence; theoretical 409,600 historical revision references before dedup across 100 sites at 2,048 trusted reservations/site; measure actual rows/parameters/results/plans/memory/cancellation, sparse/populated 1/10/100 sites as recorded below. C04: retire occupancy vetoes with replacement proof including both directions of replica lag, all relevant off-stock sessions, genuine structural unknown/stale and exact-only public mapping. No private endpoint or public min fields, no projected W, no Facility/writer/D08/Payment/FE/chatbot code changes, no new infrastructure.

**Combined-source verification.** The backend and frontend builds passed, along with 124 selected .NET cases, 33 frontend cases and four setup harness groups. At independently reviewed head `23c7b507d96a825b5a85ddf052d9a13af9fc666f`, MR-S01 passed the fixed-time offline preview (131 reservations, 113 parking sessions) and eight caller checks. Revised M02 assigns availability the consumption and provisioning of valid persisted policy. MR-PMIN required no production policy change. The publication defect remains open with the policy teammate under the committed [MR-PH handoff](../handoffs/SPARK-272-owner-policy-consistency-handoff.md).

**MR-I01 at that head.** Four guarded Operations settlement cases and one Payment collection/outbox atomicity case passed on disposable PostgreSQL. The paired case passed through the actual RabbitMQ payment-success exchange, durable queue and Operations consumer. Database readback showed two confirmed reservations and two order bindings, one paid collection and one zero receipt. All six selected cases executed with zero failures or skips. The provider callback was synthetic. The disposable databases, broker and network were removed.

[PR #122](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/122) was open, draft and mergeable against `5934ea0401a9790fd139f493d32e1750056b6144`, with both GitHub checks successful. That historical merge-readiness gate has since completed: PR #122 merged at previously verified official develop `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a`. Installed configuration, genuine provider acceptance, performance qualification, manual acceptance and D12–D13 activation gates remain separate. D11 official develop ancestry was previously verified on PR #103 at `e44aa655b6a881de15ea4460dcf84f81cc93bb40`; current head not refreshed here.

Measurements on the isolated database observed 6/7/8 SELECTs for current/future/interval, with one additional SELECT for historical recovery. Populated 100-site reader times were 56.68/72.12/67.20 ms. The sparse 100-site current read took 2,012.88 ms and its cause remains open. A blocked read unwound in 57 ms after cancellation. Combined theoretical bounds and production p95 remain unqualified.

## 8. Required acceptance and technical deliverables

These are target tests and review gates, not executed results. Existing source/fixtures may be reused with actual approved semantics, not blindly changed assertions.

| Group | Minimum acceptance |
|---|---|
| Exact current and uncertainty | All AV-21 five-bay cases, 57→56→55→56, genuine effective reassignment, held/paid/zero-deposit/H, multiple compatible protection, 0/−1/−2 vs unknown. Idle unchanged active/empty location remains known from valid authoritative Operations facts. Facility projection lag never invalidates calculation. Bounded local unknown preserves independent rows and min, unbounded/site-wide error does not invent a positive count. |
| Minimum proof | Controlled exhaustive small fact alternatives verify reported lower bound ≤ each valid canonical result (G/W/B); exact only when established. Correlated vs independent sessions, excluded backup/restricted/removed location, conflicting IDs/owners/claims, missing protection, local/global scope and fact-family sentinel, signed lower bounds, zero min not exact full. No double deduction or hidden unbounded obligation. Whole-stay compatible same resource; applicable remaining quota min. |
| Time and policy | Protection equality, original stay/15m buffer/maintenance matrix in §3.4, earlier/adjacent/overlap, pending H, policy zero vs missing, accepted revisions, rolling horizon/finite tails, current/future equality, elapsed target, projected unlocated U and projected protected R inside/at/after horizon; no real departure from projection. |
| Write-path separate gate | Same-slot concurrent claims, actor/tenant/site/category validation, atomic move and repeat scan, local rollback/no ghost projection, no remote claim/release or lease, check-in unlocated, wrong parking preserves entitlement, safe Operator exceptional backup/restricted use, genuine departure after payment, re-entry, invalid foreign slot, duplicate active session. Preserve settlement and accepted guards. No real IoT needed. |
| Infrastructure and actual occupant | Atomic Facility change + required fact, downstream outage local result, both D08 orderings, future hold/confirmed recovery and settlement race idempotence; occupied resource logically removed/restricted remains actual historical location/session, affected people notified, no automatic move/reallocation of occupant or closure; verified later move/exit, physical clearance separate. Known finite restriction expires without manufactured AVAILABLE; overlapping restrictions independent. |
| Public search and active consumers | Exact/min/unknown/nonnegative projection, positive min included by availableOnly, min zero excluded without full claim, ranking and deterministic cursor digest, 409 changed population, pricing/keyword/location history retained, English frontend/chatbot, correct filtered-empty vs outage, independent reservation action. Existing guarded quote/admission/late-paid and payment regression. |
| Private host/security | Real OperationHost middleware order, exact canonical POST selected metadata, alias/other method rejection, scoped JWT wrong issuer/audience/sender/service capability/scope/algorithm/key/expiry/claims, missing and invalid config, no browser JWKS/shared-key fallback, zero fact reads on denial, unrelated routes unchanged, disabled endpoint no successful eval. Valid current/future/stay only after completed reader. |
| Bounded transport and snapshot | Presence/duplicate JSON and IDs, UTC, 128 char revisions, 2,048 vs 2,049 union/fact sentinel, 1 MiB declared/actual incl chunked and loopback Kestrel, 768 KiB actual maximal response after revised DTO remeasurement, capped serialization before success bytes, deadline/cancellation/429/503/504, no-store, one canonical read and read-only repeatable snapshot, scope isolation, configured structural input-age timeout before fact retrieval, no private certificate/result-age/delivery-time qualification, no per-slot SQL/callback, hidden ID and log marker privacy. |
| Facility 3D and realtime | Valid user JWT, established Operator role and assigned-site/tenant scope without granular user permission lookup; invalid/revoked/foreign denied. Real registered mapping with complete/empty/partial inventory, floor/zone site totals unchanged, visible excluded occupation preserved where authorized without changing totals; no calculated row for visible-only resources, changed asset/revision neutral, no fallback count, one read/explicit view not service list/probe, commit/rollback hints, Operations-only bookings changes, Facility facts, reconnect/duplicates/reorder, stale-generation discard; no polling. |
| AV-30.1 reconciliation refresh | Committed structural fact → idempotent local reconciliation/no-op → bounded canonical current evaluation → scoped invalidation; actual material changes with no affected bookings still refresh. Verify old response may be delivered, subsequent active view refresh uses latest facts, duplicate/reordered input does not duplicate business effects, failure does not undo commit or fabricate success, future selection/revision retained, reuse actual existing maintenance activation event where available; no new worker/poll/cache. Actual broker/DB/SignalR and authorized FE/3D gate separately reviewed; no fresh execution evidence. |
| Cross-service and performance | Focused actual PostgreSQL gate with zero skips after fresh infra approval; real broker/database/service evidence for durable active fact delivery, actual FE/manual acceptance separately. Measure query/row counts, payload, cancellation, typical/max latency/p95/memory and overload; record exact/lower-bound/unknown by applicable mode/category and reason, mismatch duration, resolution-to-read, filtered-empty and dependency failures. Normal fully evidenced entry/scan/departure/protection/hold/restriction expiry must remain calculable. Persistent healthy CAR unknown is defect/unresolved dependency, not accepted normal behavior. No new monitoring infra; use existing logs/test instrumentation. |

Expected API/handoff documentation: update canonical `docs/03-design/api/SPARK-272-parking-search.md`, create/update `SPARK-272-resource-availability.md` with final reviewed request/response examples for all modes, min/unknown/errors, actual keys/defaults and measured settings; active SPARK-272 session; existing AV-E2b/Facility/FE/QA/chatbot handoffs and Postman as appropriate. Update normative SRS/business-rule clauses only with scoped approved plan; preserve original historical evidence. Record actual test commands/pass/fail/skip counts, fresh versus historical runs, exact source SHAs and genuine activation blockers. No claims of live producer, security or performance from synthetic tests.

## 9. Supersession map and immediate continuation instruction

| Historical direction | Current binding replacement |
|---|---|
| Facility physical slot-state authority, independent coverage/watermark, occupied-set equality and `ExcludedOccupantCoverageUnknown` | AV-23/24 Operations authoritative recorded occupancy; structural-only Facility evidence, no duplicate occupancy certification or proposed compatibility flag. |
| Exact-only/null site-wide suppression for local disagreement | AV-27 certified minimum with proof and local uncertainty; exact if established, unknown where necessary. |
| Public unchanged exact-only wire and strict positive exact-only filter | AV-29 target separate min/quality, positive certified minimum qualifies, rank by confirmed capacity. Until .2 cutover, preserve exact-only mapping and positive-exact filter in .1b. |
| Future-point W=null | AV-02/28 projected W approved, separate reviewed implementation. |
| Earlier conditional buffered Facility eligibility | AV-22 D05 B original stay only; Operations buffer once. |
| Mandatory headroom gate rejection, restricted scan always rejected | AV-21/25 advisory and authorized safe exception/actual observation. |
| Facility claim/release lease, occupancy replica as authority, Operations hierarchy replica | AV-24 deletion targets; retain only necessary read-only structural evidence and local physical guards. |
| Structure/maintenance acceptance handshake and automatic active occupant relocation | AV-23/26 Facility local commit, Operations future entitlement recovery separately, actual occupants notified and await genuine movement. |
| Mandatory old-message drain, dual-path compatibility, default migration | AV-31 development-first cleanup; genuine live effects and history preserved. |
| Facility occupancy relay prerequisite for Operations invalidation, ticker for finite ends | AV-30 direct post-commit invalidation and temporal predicates; inspect actual necessary audit/subscribers. |
| Original AV-E2b.2 implementation prompt and old JSON | AV-E2b.1R audit accepted; revised transport contract still requires separate review. |
| Earlier planning and interrupted-work instructions | AV-E2b.1R, AV-E2c.1a/.1b and PR #122 merge completed. The English handoffs and controlled AV-E2c.2a verification are complete. See the current continuation below. |
| Invalidation alone following Facility infrastructure reconciliation; request-only availability evaluation in all circumstances | AV-30.1: event-triggered affected current recalculation after local reconciliation followed by scoped refresh hint. No continuous synchronization, cache, or new worker. Architecture confirmed; separate implementation review and authorization remain required. |
| Independent duplicate technical fact limits / hypothetical hardcoded business defaults | L01–L04: named distinct technical limits, authoritative DB business policy resolution, accepted terms, no runtime guessed defaults; future Admin configuration and partial-search scaling separately reviewed. |
| Private eligibility validity interval, response DB timestamp and delivery-age qualification | D18 Option B: structuralObservedAt input-age check only; internal DB time retained. D19 preserves implemented public .2a and removes proposed certificates from upcoming structural producer. |
| Granular Operator monitoring/mutation permission lookup | E2B-D16/D17 JWT role and assigned-site scope; dedicated service JWT capability is not end-user permission; current reservation saga preserved. |
| Transport-first private implementation | E2B-D12 observation-first .3a, then .3b/.3c/.4. |
| Mandatory maintenance boundary coordination | D20 reuse actual existing maintenance activation events, accept advisory lag, report missing producer; no new scheduler. |

**Immediate continuation.** Submit the AV-E2d.2 qualification for independent architecture review and explicit Technical Lead acceptance. The [active session](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) records the four A14 results, isolated instance identity and cleanup. Historical .3c performance evidence is recorded separately. AV-E2b.4, public producer/cutover, D08 and AV-30.1 retain their separate gates. The official December 4 demo stays on PR #122 exact-only/v2. The English teammate handoffs remain subject to a separate documentation alignment checkpoint.

### Revision provenance

v0.1–v0.7 historical chronology retained below. v0.8 incorporates AV-E1a.1/AV-E2a accepted reports, AV-22 and its 29/30 November amendments, approved T01/T02 and explicit mode direction, U01 revised/U02–07, O01–05 with final exceptional parking and active occupant clarifications, updated coding rules and revised checkpoint routing. Sources: supplied `SPARK-272-Architecture-Decisions-v0.7.md`; supplied `SPARK-272-AV-E2b-facility-operations-consumption-contract-amended-20261130.md` (binding §0 and historical source trace); latest explicit lead confirmations and reviewed agent reports in the project conversation. v0.9 adds the lead's 30 November policy-value and scalable-limit direction (L01–L04), distinguishes current MVP behavior from future extensions, records approved .1b scope and C01–C04, accepted .1a correction and interrupted .1b evidence, updates stale status/continuation and records the proposed early develop delivery milestone without granting merge permission. Sources: uploaded v0.8, reviewed .1b plan and approved implementation/supplementary prompts, prior pinned GitHub source/branch checks, latest lead messages and two supplied screenshots. The initial v0.9 update used screenshots as interim evidence. This checkpoint updates the normative status with the Lead-accepted reports, subsequent independent source review and current branch comparison. The complete v0.7 historical annex remains byte-for-byte unchanged. Future field spellings, performance qualification, full partial-search contract, Admin configuration, actual private transport, writer/producer/notification and activation remain separately reviewed.


**v0.10 confirmed revision provenance (1 December).** Derived from the uploaded v0.9 record, prior reviewed merged-source baseline and AV-E2c.2 planning report, explicit Lead D01–D06 approvals and acceptance of D07–D09 design direction, and the latest Lead request for proactive recalculation during Operations reconciliation. The Lead confirmed AV30-D01–D06, including current affected scope, post-commit placement, hint rather than new push DTO, graceful advisory failure and existing authorized refresh, and directed that the next agent prompt prioritize handoff updates and teammate instructions before coding. No exact new broker/SignalR contract or implementation inventory approved. No new source verification, tests or repository/Jira/infra changes. Historical pre-merge statements in §7.4 remain historical evidence. The historical annex below is unchanged byte-for-byte.

**v0.11 confirmed revision provenance (1 December).** Based on uploaded v0.10(3), reviewed AV-E2b.2 plan, preceding pinned Operations source inspection and explicit Lead confirmation of D18 Option B, D19 preserve implemented public .2a/simplify private and future structural contract, D20 reuse existing maintenance events/no new scheduler, plus explicit visible-only and remaining E2B decision approval and JWT role-based direction with reservation saga exception. Prior P01–P08 narrowed as recorded in §3.5. No fresh source verification, execution, repository/Jira/infra changes or implementation authorization. Historical annex preserved byte-for-byte.

---

## Historical annex — complete v0.7 (verbatim)

**READ AS HISTORY ONLY.** The complete prior record is retained below for source links, historical commands, verification, and prior approvals. Its status, normative wording, old ownership/evidence contracts, future W inapplicability, proposed next actions and instructions are superseded wherever sections 1–9 above differ. Do not execute historical prompts or infer current implementation authorization from them. No historical test result is modified.

# SPARK-272 — Consolidated availability architecture and business decisions

**v0.7 · 29 November 2026 · Current authoritative continuation record**

**Status:** Original discovery and Enhancements A–C complete. AV-A, AV-B and both corrective slices, AV-C including PostgreSQL gate, AV-E1, and AV-E1a accepted at their recorded verification levels. AV-D1 investigation accepted (Case B); named motorcycle production integration blocked; AV-D2 blocked. AV-E1a is committed at reported HEAD `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`. AV-E2 design investigation delivered; its implementation and external contract remain unapproved. **AV-21 approved: refine current protection headroom, account for admitted unlocated vehicles once, preserve signed deficit, exclusive category MVP, advisory-only gate. Next: targeted AV-E1a follow-up, then review AV-E2a internal output against corrected semantics.** Mandatory AV-E1b enforcement proposal withdrawn. No gate/scan/allocation/payment/fine workflow implementation authorized. AV-F pending.

**Repository:** https://github.com/Quangthm/Mock-Project-Smart-Parking  
**Branch:** `feature/SPARK-272-driver-view-parking-information-and-availability` (base `develop`)  
**Jira:** https://mangamanagement.atlassian.net/browse/SPARK-272 · Related SPARK-273, SPARK-244, SPARK-276.  
**Companion:** `SPARK-273-Architecture-Decisions-v0.8.md` and later approved amendments (historical implementation status, not current status).  
**Suggested location:** `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.7.md`.

This file updates the consolidated v0.6 record (v0.1–v0.5 historical evidence retained) with AV-E1a delivery, the AV-E2 source-review report, and the latest explicit lead decisions AV-21. Current decisions and checkpoint state are in sections 1–6; appendices retain historical source evidence, commands, staging inventories and past statuses for audit only. Latest explicit lead decisions override conflicting earlier clauses. Historical prompts, pending checks, and old staging inventories do not grant current authorization. Exact material implementation/contract/infra changes remain approval-gated. No repository/Jira mutations were made in producing this file.

## 1. Context, roles and boundaries

The user is the project lead and retains business-rule approval, code review, Git control and manual functional acceptance. ChatGPT acts as architecture reviewer, technical advisor, business-rule reviewer and coding-agent supervisor. The implementation agent works in the local repository, subject to checkpoint approval. Neither reviewer nor implementation agent should reopen accepted work without a concrete regression or a new user request.

**Scope:** OperationService's reusable calculation engine and necessary fact reads, SPARK-272 aggregate discovery integration, backend resource-level results suitable for teammate integration, shared SPARK-273 regression verification, and focused documentation/Postman handoffs. Preserve delivered AV-20 protection/headroom and refine its calculation under AV-21 before AV-E2 implementation. Gate availability is advisory-only for MVP; no gate workflow redesign or admission enforcement is authorized.

| Owner | Responsibility |
|---|---|
| Operations (user scope) | Reservations, local commitments, allocations, parking-session facts, policies, quotas, authoritative availability and resource-state calculation |
| Facility teammate | Parking structure, compatibility, registered resources, configured capacity pools, backup designations, eligibility/maintenance evidence, physical slot-state authority, mapping calculated data to 3D model objects |
| Frontend teammate (SPARK-276 and relevant UI scope) | Time and vehicle-type selection, API integration, labels/legends, refresh/reconnect behavior and rendering |
| Payment teammate | Authoritative prices, orders and financial settlement; no new responsibilities for this engine |
| Chatbot teammate | Existing search integration; new language parsing or ranking behavior only under separate task |

**Excluded:** Actual allocation/reallocation algorithm and scheduling, physical scan producer redesign, gate/check-in/check-out workflow redesign, wrong-parking fines, maintenance reconciliation D08, frontend/3D implementation, historical reconstruction, motorcycle reservation creation, new distributed coordination, and broad legacy cleanup. Identify dependencies or defects in these areas; do not silently fix them within this scope. Narrow changes needed to preserve shared calculation correctness must appear in the exact reviewed plan.

## 2. Current approved decisions (AV-01–AV-21)

AV-01–16 retain their original IDs. AV-17–19 are carried forward from v0.2. AV-20 records the earlier 29 November approval; AV-21 records the subsequent clarifications and supersedes conflicting AV-20 clauses and proposals. Earlier decisions remain binding otherwise. Detailed API/type shapes and material implementation changes remain approval-gated.

### AV-01 — Ownership and one reusable engine [CONFIRMED DIRECTION]

- Extend/refactor existing `ReservationAvailability` and related fact/query types rather than create another competing availability calculator. Keep pure deterministic domain calculation separate from Application orchestration and Persistence/Infrastructure reads.
- All supported consumers use the same underlying normalized facts and constraint semantics. The engine may have purpose-specific operations or internal named-slot/pool logic; "one engine" does not mean identical predicates for general availability, booking admission and physical safety.
- Do not duplicate calculations in Facility, frontend, 3D model or chatbot. Facility remains authority for its own facts, not the owner of reservation protection or occupancy projection rules.
- Preserve existing dependency direction and single named C# type per file; avoid speculative interfaces or classes for each diagram box.

### AV-02 — Time-aware evaluation modes [CONFIRMED DIRECTION]

- **Current point:** target equals authoritative evaluation time. Use actual current occupancy and currently applicable protection, commitment, backup and eligibility facts. Advance-booking quota does not reduce distinct general current availability. Current public discovery reports the separate AV-20 walk-in headroom, not the distinct resource count.
- **Future point:** target is later than evaluation time. Calculate resource state and general availability at the selected time using current authoritative facts and projected occupancy. Do not treat target as the time of observation. Do not automatically apply advance-booking quota to general future-point availability.
- **Interval:** evaluate the entire requested half-open stay and applicable buffered commitment. Determine whether one compatible named resource remains suitable throughout; apply applicable category-specific reservation quota and existing booking-window rules. Distinguish interval bookability from point-in-time general availability.
- Existing admission/reacquisition and physical guard consumers retain their approved purpose-specific semantics (AV-08). Do not introduce an implicit default stay duration for current/future-point views. Historical reconstruction from current facts is not supported.
- Target/time validation and owner evidence coverage must be explicit. Reuse existing search limits for existing interval API; any new point-query contract/limits require source-backed review rather than fabricated intervals or client-clock authority.

### AV-03 — Reservation protection window [CONFIRMED]

- Effective `RESERVATION_PROTECTION_WINDOW` (documented default 4 hours / 240 minutes) is a business policy, distinct from distributed claim/token mechanisms removed in SPARK-273.
- `protectionStart = reservationStart - effectiveProtectionWindow`. A physically empty slot with an applicable upcoming reservation whose protection is active does not contribute to ordinary general availability. Example: at 12:00, reservation 15:00–17:00, P=4h -> slot is physically AVAILABLE + PROTECTED, generally unavailable.
- Protection does not establish actual occupancy, allocation, entitlement fulfillment or an exact-slot guarantee. It can coexist with another vehicle's actual occupancy; never displace the occupant. Verified departure may leave an empty but still protected slot.
- Calculate protection from authoritative applicable claims and policy, not a client timer, mutable synthetic status or hardcoded constant. Include future reservation facts whose protection intersects the requested target. Protection-start equality is inclusive (verified in AV-C/AV-E1); use AV-17–19 for lifecycle, hold and accepted evidence semantics.
- General availability excludes applicable protected resources. **Protection does not automatically invalidate legitimate non-overlapping reservation intervals** (user explicitly approved). Do not subtract P from `ExpectedStartTime` in the common commercial demand or expand the quota/plate-conflict window.
- Keep ordinary protection, fixed backup, actual occupancy and temporal reservation commitment as independent constraints. No dynamic backup counts or anonymous reservation matching are authorized for reservation admission. AV-20 separately permits a conservative walk-in headroom deduction, without assigning a backup or anonymous reservation claim.

### AV-04 — Occupancy validity timespan [CONFIRMED]

- Effective `OCCUPANCY_VALIDITY_TIMESPAN` (documented default 4 hours / 240 minutes) is a rolling prediction horizon: `projectedOccupiedUntil = evaluatedAt + effectiveOccupancyValidityTimespan`, unless newer authoritative evidence changes the facts earlier.
- Anchor to authoritative evaluation time, not original entry time, selected future target time or last generic slot update. Re-evaluation while a vehicle remains physically present establishes a new rolling horizon. Do not relabel old/stale observations as fresh merely because a new calculation runs.
- An actually occupied slot remains physically occupied now, irrespective of elapsed parking duration. Verified departure or another approved authoritative physical transition is necessary to release it. Never close a session, release a slot, clear a claim or fabricate `ExitTime` because the projection horizon passes.
- **After the horizon, a current visit ordinarily stops blocking projected availability** (user explicitly approved). Preserve actual observed state and other effective reservation/allocation/restriction constraints. Any resulting vacancy is projected, not verified physical departure, and is never a guarantee.
- Current implementation uses `at >= horizon` as its cutoff; preserve the documented half-open approach subject to boundary verification. Review reservation-linked allocations and visits without allocations: their genuine commitments may continue to block availability, but reservation linkage does not itself prove future physical occupancy. No artificial infinite walk-in allocation.
- Current physical scan/entry safety must never use projected vacancy to authorize physical occupation. Separate actual observation evidence, projected occupancy and general/interval availability in result semantics.

### AV-05 — Independent state dimensions and distinct resource accounting [CONFIRMED; AMENDED BY AV-20]

- Maintain separate physical observation, projected occupancy, reservation/protection state, Facility eligibility/restrictions and calculated availability. Reuse existing mutually exclusive reservation/protection overlay vocabulary where supported; internally retain enough separate facts to explain the decision. Preserve actual versus expected slot distinction.
- A resource can be `OCCUPIED + PROTECTED` or `OCCUPIED + RESERVED` without implying the occupant is the reservation holder. Fulfillment requires authoritative linkage. Do not overwrite expected assignment to conceal actual parking elsewhere.
- Union overlapping occupied/protected/allocated/reserved/backup resource coverage. A booking, effective allocation and linked visit are not three independent capacity deductions. Independent occupants and independent claims remain distinct even when they affect the same resource. This union rule remains binding for physical resource accounting; AV-20 adds a separate walk-in headroom deduction for an independently occupied protected resource with an unfulfilled entitlement.
- When effective reassignment replaces A with B, use B for that reservation's effective claim during the applicable interval, preserve historical A, and evaluate A independently. A finite allocation tail may legitimately outlast its booking. Resolve actual conflicting evidence conservatively; do not weaken reconciliation just to return a count.
- A quote/review creates no capacity hold. A live pending-payment hold is a real temporary commitment but not confirmed reserved capacity. At exact H, an ordinary unpaid hold no longer blocks by business rule even if durable expiry processing is delayed (SPARK-273 D05a/D07c). Do not resurrect expired, cancelled, invalidated or released entitlements. AV-18 resolves pending holds: no confirmed advance protection.

### AV-06 — Vehicle type as a required calculation dimension [EXPLICITLY CONFIRMED]

- Support `CAR` and `MOTORCYCLE` availability independently for the requested category. A positive CAR count is not proof of motorcycle availability (and vice versa). Use category-compatible resources and applicable category-specific capacity, quota and restrictions; do not merely filter a combined count after calculating it.
- Preserve tenant/site/resource isolation. **MVP uses exclusive slot category: a registered slot belongs to CAR or MOTORCYCLE, never both (AV-21).** No cross-category spare-capacity matching or dual compatibility design in MVP. Do not assume the current Facility producer already enforces this invariant; contradictory or mixed evidence requires owner clarification, not invented conversion or omission of actual physical occupation. Prior generic shared-resource support is retained as historical evidence, not an MVP requirement.
- **Do not expand motorcycle reservation creation.** SPARK-273 remains specific-slot CAR booking. Supporting motorcycle discovery/projection does not create a new order, quote, hold or entitlement path. Existing legitimate commitments/history must still be handled where applicable.

### AV-07 — Named-slot and authoritative pooled capacity [EXPLICITLY CONFIRMED]

- Support named slots and authoritative capacity pools as applicable for each vehicle type. Do not assume every car has a named slot or every motorcycle uses a pool; establish actual configured model from owner facts. Named-slot calculation may be reused for either category when evidence permits.
- Named-slot resources have stable actual identities. Evaluate compatible, eligible resource identities, distinct constraints and whole-interval compatibility. Unlocated walk-ins do not create hypothetical named-slot demands or artificial reservation allocations (SPARK-273 D04c). Preserve independent physical safety, identity, authorization and closure safeguards; ordinary walk-in headroom itself is advisory (AV-21).
- Pool results use real pool identity, authoritative total units, distinct occupied/committed/restricted units and complete scope/correlation evidence. Never fabricate individually addressable motorcycle slots, add overlapping parent/child pools, assume counters are complete, or treat a commercial quota as physical capacity. Unlocated session treatment for pools must be established from actual pool membership/ownership and writer semantics, not copied from the named-slot rule.
- Fixed backup remains separate from dynamic protection. Preserve slot-specific designated backup exclusion under applicable policy. SPARK-273 D04 excludes dynamic backup counts and anonymous spare-capacity demands in reservation admission; pooled support does not reintroduce them. AV-20 is a narrow walk-in safeguard and does not designate additional fixed backup or create a reservation demand. Any pool-specific backup or membership semantics require authoritative evidence and reviewed rules. Cross-category sharing is out of MVP scope.
- **Missing Facility evidence is a dependency, not permission to guess.** Produce an exact handoff to Facility teammate; unsupported or incomplete capacity remains unknown rather than fabricated zero or positive count. Implement the supported path without blocking it on an unrelated missing producer if the approved checkpoint allows this. Do not claim complete motorcycle integration until the actual producer/evidence path is established.

### AV-08 — Preserve SPARK-273 reservation and physical invariants [CONFIRMED]

- One concrete compatible CAR slot per accepted quote/hold/reservation; scope selection only discovers/suggests a slot before quote issuance. Immutable QuoteId-only offer; no silent slot substitution/repricing and no reintroduced QuoteVersion/FacilityVersion or cross-service admission token.
- Same effective slot + overlapping accepted buffered interval conflicts. Same canonical plate + same site + overlapping effective commitments conflicts independently of physical sessions; cross-site future overlaps allowed. Adjacent half-open intervals with zero buffer remain permitted under other approved rules. Preserve applicable genuine commercial quota; do not reintroduce arbitrary parent/topology spare-capacity checks or mixed-scope hypothetical assignment.
- Use the accepted buffer, default 0, in effective interval `[start,end+buffer)`. Do not apply it twice if `ClaimEndTime` already includes it. Buffer is not physical occupancy or paid time. Preserve effective allocation precedence and finite tails.
- Final guarded admission/reacquisition uses relevant local facts and first-write-wins. Discovery remains read-only, not a lock or booking guarantee. A valid live paid hold confirms locally without rechecking availability or owner eligibility; ordinary late reacquisition before T reuses the local evaluator with current effective occupancy projection and accepted interval/buffer. At/after T no late unconfirmed entitlement. Preserve zero-deposit immediate confirmation and asynchronous receipt-only linkage. No Payment or Saga redesign.
- Gate arrival is not slot occupation: a valid reservation may enter without allocation; actual physical scan records the observed location, which may differ from expected assignment. No artificial walk-in allocation or `DateTimeOffset.MaxValue` session end. Current physical exclusivity, verified departure, site and authorization safeguards remain independent of the projection horizon. Gate entry may be accepted under operator discretion without ordinary parking accommodation; see AV-21. Do not impose mandatory headroom-based rejection.
- Do not silently add protection-based scan rejection that conflicts with the approved explicit/manual/random slot-scan demonstration or unlocated walk-in risk. Trace actual consumers, document the exact approved guard and escalate genuine ambiguity. The physical scan producer and wrong-parking workflow remain outside this task.

### AV-09 — Aggregate and per-resource results from the same calculation [CONFIRMED; AMENDED BY AV-20]

- Build one canonical calculation result, from which site/category aggregate and resource/pool-level projections can be derived. Do not run two different business-rule implementations to calculate a search count and a 3D view.
- The internal distinct current/future-point named-slot count equals generally available compatible identities for the same facts, policy, target and purpose (when evidence is complete). Public current search reports the ordinary-use headroom projection under AV-20/21; it may be lower than the count of green/available bays. Preserve the signed calculated deficit for Operator consumption; negative public exposure is not explicitly settled (see AV-21). The frontend must not reconstruct headroom from colors. Interval count may be lower than individually compatible resource count because of applicable commercial quota. Pooled units are not individual slot markers.
- Expose observed physical state separately from estimated target-time occupancy and reservation/protection overlay. Preserve unknown/stale/inconsistent outcomes, reason and observation times; do not leak private actor/plate/session/reservation identities in public output.
- Existing public `GET /api/parking-search` should retain its appropriate aggregate response; do not append every slot to every search result. Resource-level output is an Operations-owned reusable calculation surface; exact existing interface reuse/new integration contract is to be reviewed. No automatic approval of a new endpoint.

### AV-10 — Effective policies and evaluation timestamps [CONFIRMED; AV-19 EVIDENCE RESOLUTION]

| Policy | Documented default | Responsibility |
|---|---|---|
| `RESERVATION_PROTECTION_WINDOW` | 240 minutes | Upcoming reservation protection |
| `OCCUPANCY_VALIDITY_TIMESPAN` | 240 minutes | Future projection of current occupancy |
| `ALLOCATION_LEAD_TIME` | 60 minutes | Allocation timing, not protection or projection |
| `INTER_BOOKING_BUFFER` | 0 minutes | Commercial commitment separation |
| `PAYMENT_HOLD_DURATION` | 5 minutes | Unpaid positive hold H, capped by T |

- Resolve authoritative Admin defaults/bounds and permitted Owner/site overrides through existing Operations policy authority. No new policy system, implicit default, invented override bounds or conflation of zero and missing. Verify actual seed/default and invalid configuration behavior.
- Accepted transaction terms and applicable policy context are immutable where required. Use accepted protection context for existing entitlement, current effective site occupancy horizon for new general projections and accepted buffer for existing claims. AV-19 and AV-C establish the accepted evidence recovery path; do not introduce new columns or reservation versioning by implication. For pre-T late reacquisition, current effective occupancy horizon is explicitly required by SPARK-273 D05.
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
- Do not alter prices, historical origin fallback, quote/payment workflow, authentication or existing frontend/chatbot contracts without a demonstrated dependency. Preserve existing guest discovery, authenticated historical-location scope and current behavior of unrelated consumers. AV-20 explicitly changes the meaning of the existing current availability count; retain the wire shape, update the contract/consumer handoffs, and keep interval semantics unchanged.

### AV-16 — Approval and verification discipline [CONFIRMED]

- Follow current root/nested `AGENTS.md`, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md`, `docs/07-skills/SmartPark-Coding-Skill-v1.0.md`, applicable user coding instructions and task/session/Git/Postman skills. Load context progressively. One named C# type per file; inspect real callers of shared/legacy code.
- The historical AV-A investigation was read-only. Any new design-only investigation is also read-only. No edits, schema changes, package installation, Git/Jira writes, service changes or broad test execution. A small isolated baseline measurement using existing infrastructure may be proposed; disclose any execution and obtain separate approval if it requires setup, service startup, shared data or materially more work. Never mutate shared development databases.
- Exact file/contract/schema plan, assumptions, alternatives, potential flaws, cross-service impact and regression tests require review before implementation. New material decision or missing owner evidence stops the affected slice. Do not ask again for already approved rules.
- Development-first: remove proven obsolete competing implementations once their actual responsibilities are covered; no speculative compatibility adapters or migration paths for disposable fixtures. Preserve real history, financial obligations and accepted entitlements. Do not silently change unrelated teammate code or reset data.
- No automatic staging, commit, push, merge, rebase, stash or reset. The user owns final approval and manual Postman/frontend/3D acceptance. Report executed tests accurately, distinguish source inspection, agent reports, mocks/in-memory, real PostgreSQL, real broker and live cross-service results. Avoid broad repeated test suites without reason.

### AV-17 through AV-19 — accepted lifecycle, overlay and evidence amendments

- **AV-17.** Preserve actual and projected occupancy, effective commercial commitment, live unpaid hold, advance protection, allocation, fixed backup and eligibility separately. Deduplicate physical resources when counting distinct resources; AV-20 defines separate walk-in headroom. Active protection displays PROTECTED. An effective usable assignment can display RESERVED while a later protection remains present. When that assignment ends the later protection still applies. An unrelated occupant or reaching the allocation lead does not prove usability. Preserve October 27 protection-first behavior. A confirmed 10:15–12:15 stay with four-hour accepted protection first blocks ordinary use at 06:15. A 07:00–09:00 stay and zero-buffer adjacency at 10:15 remain commercially compatible. Check positive buffers once.
- **AV-18.** Reviewed quotes consume nothing. A positive pending hold blocks incompatible commercial stays while live at decision time and has no confirmed advance overlay. At H its ordinary effect ends even before persisted expiry. Confirmed positive and confirmed zero-deposit entitlements qualify immediately independently of financial receipt linkage. Respect effective ALLOCATED/PARKING entitlement facts and release terminal claims.
- **AV-19.** Prefer the valid accepted resolved protection value, then recoverable authoritative accepted revision. Missing material evidence yields unknown. A malformed or missing positive H creates no indefinite right. Preserve guarded legacy behavior. No backfill, assumed duration or deadline. Historical revision reads belong in AV-C.

Actual scan corroboration of effective replacement survives forecast expiry. Finite assignment tails retain their own interval. Ordinary occupancy projection ends at evaluation time plus effective validity, including zero. Evaluation never releases physical occupancy. Preserve conflicting and orphan evidence. Keep the commercial overlap and plate guard predicates independent of advance protection. Select policies by purpose and avoid blocking a general read on unrelated booking policies.

### AV-20 — Walk-in reservation-protection headroom [IMPLEMENTED IN AV-E1a AT REPORTED VERIFICATION LEVEL; AMENDED BY AV-21]

**Approval record.** The lead explicitly approved all three directions in the architecture review: (1) apply the additional deduction regardless of fixed backup availability; (2) protect not only the named bay but also retain additional compatible capacity when an unrelated vehicle occupies a bay with an upcoming protected entitlement; (3) publish the reduced headroom in current parking search (3, not 4, in the five-slot example). AV-E1a subsequently implemented the canonical cases; see section 4.1. AV-21 extends this direction without authorizing new interfaces, persistence or workflow redesign.

**Binding business behavior**

- Keep distinct resource availability, walk-in admission headroom, and whole-stay reservation compatibility as separate results of the same Operations engine. Ordinary prospective walk-ins must not be directed to an empty protected bay. An occupied protected bay remains occupied; do not displace its occupant, fabricate a departure or falsely fulfill the future booking.
- When a protected bay is occupied by an unrelated vehicle and the protected entitlement is still unfulfilled, consume the physical bay once in distinct resource accounting and deduct an additional ordinary-compatible unit from walk-in headroom. This is a site/category aggregate safeguard, not a second physical state, slot assignment, allocation, dynamic fixed-backup designation or commercial reservation claim. Do not offset this additional deduction because fixed backup exists, even when backup could serve recovery. Existing fixed-backup exclusion remains unchanged.
- If the unrelated vehicle departs, protection remains while applicable; the extra deduction attributable to its occupation ends when verified facts support that change. When the relevant entitlement is released/cancelled, its protection and associated extra deduction end without erasing occupancy. A booking, its allocation and its genuinely fulfilling linked visit must not be charged separately as though unrelated. Do not infer fulfillment from colors, slot ID or plate/account coincidence alone. A linked visit fulfilling an earlier booking is not automatically fulfillment of a later entitlement.
- Public `GET /api/parking-search` with no requested stay reports the reduced walk-in headroom in the existing availability field; availability ranking, `availableOnly`, cursor/digest and chatbot semantics must use that same value. No new public route or required wire field is approved. A stay query still reports existing `BookableCount`, not headroom. An earlier non-overlapping booking can be valid despite protection/headroom, but actual/projected occupancy, buffer, quota, maintenance, allocation, eligibility and all other existing interval constraints still apply.
- Use authoritative effective identities, accepted protection evidence, scope, actual occupancy and fulfillment correlation. Missing material evidence must not manufacture positive headroom or a known zero; preserve independently established closure/zero where justified. Distinct resource and interval bookability counts remain nonnegative; signed current headroom is allowed under AV-21. Do not expand a confirmed entitlement's protection backward into commercial overlap predicates. No new polling, scheduling, cache, projection, or schema for this derived calculation.
- This is an advisory ordinary-use safeguard, not a mandatory gate admission condition (AV-21). Do not count an unlocated admitted vehicle twice when its location becomes known, or turn it into hypothetical named-slot reservation demand. Preserve actual scan recording and existing independent physical safety/authorization guards.

**Conceptual calculation (implementation proposal, not approved field names).** Let `G` be the existing distinct generally available compatible bay count and `R` the additional ordinary-compatible protection headroom deduction justified by independently occupied, unfulfilled protected entitlement evidence. The historical AV-E1a formula was `W = max(0, G - R)` in the simple complete named-resource case. AV-21 supersedes the clamp and adds deduplicated unlocated vehicles to the signed current result. `GenerallyAvailableCount` currently represents G; retain that meaning internally or an equivalent explicit distinct-resource count. `WalkInAdmissibleCount` is a provisional name for W. `BookableCount` remains independent. Do not implement `total - all occupied - all protected` without correlation. Unknowns and admitted-but-unlocated vehicles may require additional evidence; the simple formula is not a complete gate admission algorithm.

| At 07:00; five eligible CAR bays, no backup/maintenance, B booked S1 10:15–12:15, accepted P=4h | Distinct G | Extra R | Public current W |
|---|---:|---:|---:|
| S1 empty, protected | 4 | 0 | 4 |
| A occupying S1, unrelated to B | 4 | 1 | 3 |
| A verified departed; B still protected | 4 | 0 | 4 |
| B protection released/cancelled; A still occupies S1 | 4 | 0 | 4 |
| Neither occupation nor protection | 5 | 0 | 5 |

If a sixth, fixed-backup bay is added to the same fixture and already excluded from G, W remains 3 while A and B conflict. In a five-slot fixture where one of the four other bays is fixed backup, G=3 and W=2. No backup offset. Do not label an arbitrary second ordinary bay PROTECTED solely to make a visualization count match W. A valid 07:00–09:00 request for empty S1 remains compatible, but not when A's actual/projected occupancy blocks that interval. Zero-buffer adjacency at 10:15 is allowed if all other rules hold.

**Remaining details after AV-21.** Multiple compatible protected bookings, unlocated sessions, gate discretion, effective reassignment and MVP category exclusivity now have lead-approved direction. The exact correlation of unlocated vehicles to physical observations or existing effective entitlements must still be verified from source; unknown remains material when it changes the signed result. Excluded or maintenance-restricted active claims must use authoritative allocation/release facts, not an invented recovery obligation. AV-21 does not decide new arithmetic for reserved-but-unfulfilled claims outside applicable protection or for unsupported pools, nor approve future-point headroom or new public negative-count exposure. Named motorcycle/pool support remains blocked on AV-D1/D2.

**Supersession map.** AV-05/17 physical deduplication remains valid, but must not be used to prohibit AV-20's independent extra walk-in deduction. AV-02/03/09/14/15 point-result/public semantics are amended: distinct current resource count and public current headroom can differ, while equal-purpose results use the same snapshot and rules. SPARK-273 D04/D04c's ban on speculative anonymous reservation matching and dynamic backup counts remains intact for booking; AV-20 is a narrowly approved walk-in safeguard. Canonical Facility Capacity rules and FR-CAP-01/05 currently specify union accounting; amend current discovery/headroom and applicable gate requirement text explicitly, retaining distinct accounting and existing gate safety. Do not rewrite historical SPARK-273 decisions or claim that gate enforcement has shipped.

### AV-21 — Current headroom refinement and operational advisory boundary [EXPLICIT LEAD APPROVAL, 29 NOVEMBER 2026; FOLLOW-UP IMPLEMENTATION PENDING]

The lead confirmed the following refinements in response to the AV-E1a review and AV-E2 design report. These decisions amend AV-20 and earlier conflicting MVP/gate proposals; they do not authorize workflow changes outside availability.

1. **Multiple temporally compatible protected reservations on one occupied bay:** one physical deduction plus at most one additional protection deduction per affected effective bay, not one per future booking. At 10:30, in a five-bay example, B's 10:15–12:15 stay is in progress and B occupies S1 (assume authoritatively linked fulfillment); C's 12:15–14:15 and D's 14:15–16:15 reservations have active four-hour protection windows on S1. B consumes S1 once, and C/D together incur one additional unit because neither is fulfilled by B. G=4, R=1, W=3 (total deduction two, not two extra). If instead A is an unrelated occupant and B is unfulfilled too, still deduplicate qualifying protected claims on that bay when their actual stays are temporally compatible. Do not collapse genuinely contradictory overlapping commercial commitments into a falsely determinate answer. Current reservation time alone does not prove fulfillment. A prior claimant does not fulfill a later claimant's reservation. Preserve the no-fixed-backup-offset rule.
2. **Effective reassignment:** account for the current authoritative effective resource and actual fulfillment. When B's claim genuinely moves from occupied S1 to empty eligible S2, G=3/R=0/W=3 (other assumptions unchanged). Preserve A's occupancy, any independent later claims on S1, and finite allocation tails. A proposed replacement is not a completed reassignment. No allocation side effect in the calculation.
3. **Maintenance or insufficient space:** Facility reports restrictions; the separate allocation/reallocation workflow resolves affected entitlements through successful reassignment or cancellation when no suitable space exists, under its approved policies. Availability consumes the resulting authoritative facts only; it does not run allocation, predict its outcome, initiate cancellation, fabricate an alternate bay or introduce a speculative extra recovery demand. Known maintenance excludes the physical bay. Until resolution, preserve the active entitlement and return unknown for affected headroom if the unresolved facts prevent an exact answer; do not manufacture release. After effective reassignment evaluate the replacement; after authoritative cancellation/release remove that claim while preserving actual occupation. No new maintenance or recovery workflow is authorized here.
4. **Exclusive category MVP:** each slot is CAR-only or MOTORCYCLE-only. No dual-compatible slot, cross-category capacity sharing, conversion, priority or mixed matching in MVP. Keep the category-aware evaluator and evidence validation. Missing, inconsistent or mixed producer declarations are not proof of exclusive inventory. Do not implement Facility schema/producer changes, remove generic historical defensive logic, enable motorcycle reservation creation, or unblock AV-D1/D2 merely because this direction is simpler.
5. **Active unlocated vehicles:** a verified admitted vehicle inside the lot, including a turnaround vehicle, consumes one compatible ordinary headroom unit until verified departure or authoritative correlation establishes that its consumption is already accounted for. This is a normal operational state, not intrinsically unknown. Count the same admitted vehicle once across gate entry, observation/scan and departure; a reservation-linked session may already be accommodated by an applicable effective claim and must not be blindly deducted again. Do not treat a missing slot as proof that no physical observation exists: establish identity, category, scope, session state and relationship to any already-counted physical occupancy or effective entitlement. If the available evidence cannot establish that correlation and it materially changes the result, preserve unknown. Do not manufacture named allocations or impose an unlocated-session reservation admission demand. Turnaround or physical presence is not payment or reservation entitlement.
6. **Signed ordinary current headroom:** for complete, consistent named-category facts use `W = G - R - U`, where G is the unchanged distinct available-bay count, R is the deduplicated independently occupied protected-bay deduction, U is independently admitted compatible vehicles not already represented by applicable capacity consumption. No clamp of canonical W. Negative W is legitimate Operator information that the ordinary capacity budget is oversubscribed; its magnitude is the deficit against that budget, not necessarily the number of vehicles beyond physical stall capacity. G and B remain nonnegative. Zero, negative and unknown are different. A known upper bound of zero does not prove exact signed zero. Do not turn unknown into zero solely because certain deductions exhaust G. A closed site's public ordinary-use availability can independently be zero; signed operational deficit still needs appropriate actual facts. `availableOnly` means strictly positive. Preserve public positive headroom behavior. **Public negative wire/display policy is not explicitly approved:** the reviewer recommends retaining a nonnegative public Driver discovery projection (`max(0,W)` when W is known), and exposing signed W to authorized Operator telemetry. This is a provisional compatibility recommendation, not a new lead-approved rule or permission to change public DTOs. Preserve existing public nonnegative behavior during the internal correction where feasible, report the exact mapping and request approval if a material public contract change is required. No negative clamping inside the canonical engine or Operator output. Preserve null and independently established closure. Do not conflate signed zero and unknown. Future-point W is not approved.
7. **Gate policy — advisory only for MVP:** the Operator may view G, W, occupancy and uncertainty and exercise existing authorized admission discretion even when W is zero/negative/unknown or no ordinary bay is available, e.g. vehicle turnaround. No mandatory headroom rejection, new override/acknowledgement requirement, admission-time headroom lock, extra transaction or synchronous Facility dependency is required solely to enforce W. Preserve existing independent physical safety, emergency/closure, authorization, identity, duplicate-session and lifecycle guards. Future warning with explicit acknowledgement/override is a separately scoped design consideration, not an MVP requirement. Withdraw the proposed AV-E1b mandatory-enforcement checkpoint. Do not change gate writers in this task. Advisory result does not guarantee accommodation or prevent over-admission.
8. **Future operational workflows:** exceptional entry may create an active session without a located/allocated bay or advance entitlement. A vehicle may turn around and leave, or remain and be observed parking. Record actual occupation even when wrong; do not invent a successful allocation. Allocation/recovery may accommodate the affected reservation or cancel according to its own approved rules. Wrong parking into a protected/reserved bay that causes an actual fulfillment conflict and failed recovery may be subject to a fine, but exact fine criteria, causation, legitimate earlier stays, charges, grace-period/turnaround fees, checkout and settlement are future implementation decisions. Availability reports facts only; it neither charges nor fines nor performs enforcement. Do not infer automatically free turnaround or automatic fine. The lead agreed with the workflow direction, not an exact financial or penalty contract.

#### AV-21 acceptance examples (target behavior, not executed evidence)

All examples assume complete evidence and one exclusive category unless explicitly stated. Use actual current time and accepted protection windows. `W` is signed canonical/Operator headroom.

| Scenario | G | R | U | W |
|---|---:|---:|---:|---:|
| Five bays empty/unrestricted | 5 | 0 | 0 | 5 |
| B fulfills current S1 stay; C and D successively protect S1 | 4 | 1 | 0 | 3 |
| A unrelated on S1; multiple compatible active protections there | 4 | 1 | 0 | 3 |
| Same S1 case, one other fixed backup | 3 | 1 | 0 | 2 |
| A occupies S1; protected B genuinely moves to empty S2, no other S1 claim | 3 | 0 | 0 | 3 |
| Five empty ordinary bays; one admitted unlocated walk-in | 5 | 0 | 1 | 4 |
| Same vehicle observed on S1, no other constraint | 4 | 0 | 0 | 4 |
| Same vehicle verified departed | 5 | 0 | 0 | 5 |
| Five bays, three independently admitted unlocated vehicles, A occupying protected S1 | 4 | 1 | 3 | 0 |
| Fourth independently admitted unlocated vehicle (advisory gate permits) | 4 | 1 | 4 | -1 |
| All five bays generally unavailable due to distinct known occupation; two more independently admitted unlocated vehicles | 0 | 0 | 2 | -2 |
| Unknown material overlap of unlocated vehicle and existing counted occupancy/entitlement | as evidenced | as evidenced | unknown | unknown |

For maintenance: verify the restriction and preserved entitlement, unresolved evidence (null where material), effective alternative, and definitive cancellation using input facts only. Test signed negative vs exact zero vs null, including the old early-zero shortcut. Verify that a signed deficit never becomes a negative physical bay count or a commercial booking rejection. The earlier 57→56/55/56 and valid earlier interval examples remain unchanged where no additional unlocated vehicle exists.

## 3. Current calculation and integration model

| Purpose | Authoritative calculation |
|---|---|
| Distinct current resource availability (G) | Actual occupancy; applicable effective commitment, allocation, protection, eligibility and backup; deduplicate slot identities. No commercial quota. |
| Current public ordinary-use availability (W) | AV-20/21 canonical signed W from G, deduplicated protection conflict R and independent unlocated vehicle U; no backup offset. Public Driver negative policy remains a review item. |
| Future-point resource availability | Current authoritative facts projected to target with rolling occupancy horizon, independent actual observation and applicable eligibility/protection. Future headroom contract is not yet approved. |
| Whole-stay reservation compatibility and bookable count | Same compatible named resource throughout the buffered stay; apply existing applicable commercial quota; no AV-20 headroom rejection. |
| Guarded reservation admission / late reacquisition | Existing local transactional predicate and accepted named-slot/interval, quota, plate and payment invariants. |
| Actual walk-in gate admission | Advisory only; Operator may choose exceptional entry; existing independent gate safety/authorization/lifecycle rules retained. No new enforcement workflow in SPARK-272. |
| Physical scan safety | Actual evidence only; no forecast-based physical release; record actual observed location and maintain existing safeguards. |

Facility authoritative evidence → Operations bounded local facts and request-scoped indexes → shared `ReservationAvailability` evaluation → distinct per-resource state, G, W (AV-E1a delivered; AV-21 refinement pending), interval compatibility and BookableCount → purpose-specific application mapping. No parallel engine, persistent calculated state, or scheduled recalculation. Discovery remains advisory, not permission to enter or a guaranteed reservation. Public search stays aggregate; AV-E2 must review the minimum resource contract and full visible model coverage independently.

### 3.1 Source review for AV-20

At independently inspected commit `11c5882d9485c82e3175875acc643c34126ea140` (not a claim of current tip):

- [ResourceAvailability.cs L3–6](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ResourceAvailability.cs#L3-L6) exposes independent actual/target occupancy, commercial/unpaid commitment, protection, allocation, backup, eligibility, reconciliation, overlay, generally available and interval-compatible facts. The flattened row does not by itself prove claimant/occupant relationship for every entitlement; inspect normalized facts and effective-resource resolution before calculating R.
- [SlotAvailabilityAtInstant.cs L28–60](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/SlotAvailabilityAtInstant.cs#L28-L60) separates protection from stay compatibility and derives general availability/overlay.
- [ReservationAvailability.cs L106–111](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs#L106-L111) counts distinct rows with `GenerallyAvailable == true`. No extra deduction; `AvailabilityCalculation` has G and BookableCount only. AV-E1 maps current G to the existing public field. The previous behavior was intentional under the old union rule, not evidence of an implementation bug against that old rule.
- [Existing linked/independent observation regression](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/tests/Services/SmartParking.OperationService.Tests/DiscoveryAvailabilityTests.cs#L215-L242) is source evidence, not newly executed tests.
- [Facility Capacity business rules L23–25](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/docs/01-requirements/business-rules/02-facility-capacity.md#L23-L25) and [SRS Facility Capacity](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/docs/01-requirements/srs/modules/02-facility-capacity.md#L106) require unioned physical coverage. [SRS reservations L50](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/11c5882d9485c82e3175875acc643c34126ea140/docs/01-requirements/srs/modules/04-reservations-allocation.md#L50) explicitly permits unrelated occupant + protection without fulfillment/displacement. Reconcile with AV-20 in current normative docs; no historical falsification.

## 4. Current checkpoint and dependency ledger

| Checkpoint | Current disposition |
|---|---|
| AV-A | Accepted source verification; historical baseline 6745319901b637eb938e06d3b58973c22748fb60. |
| AV-B | Accepted shared engine, commit a095d3720598804eb687f83456b97d173c0ffa43; both corrective slices accepted. |
| AV-C | Accepted; prior PostgreSQL skips resolved in AV-E1 gate. |
| AV-E1 | Accepted public CAR integration; present at 11c5882d9485c82e3175875acc643c34126ea140. AV-20 requires a narrow follow-up, not reversal of accepted work. |
| AV-D1 | Investigation accepted; production named motorcycle integration blocked on Facility category-bound complete inventory. Documentation committed at 416f243a73a8df9aaba68f17c1348abd0934a6e0 (independently compared previously). |
| AV-D2 | Blocked; no authoritative independently countable pooled stock, membership, occupancy/correlation, overlap or release evidence. |
| AV-E1a — AV-20 | Accepted at agent-reported verification level, committed at reported e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2. |
| AV-E1a follow-up (provisional AV-E1a.1) | Apply AV-21 refinements to existing calculation and associated consumer compatibility; next targeted checkpoint. |
| AV-E1b | Mandatory enforcement proposal withdrawn; future advisory UX/optional acknowledgement outside availability. |
| AV-E2 | Source design report delivered; conditional architecture recommendation for internal AV-E2a only after AV-21 correction review. Exact external contracts and owner implementation still unapproved. |
| AV-F | Final verification/handoffs pending; installed MVP, manual Postman, live chatbot, frontend/3D, loaded latency/peak memory outstanding. |

AV-D1 handoff: `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`. Facility must certify complete named coverage for tenant/site/publication and requested category, actual observations, exclusive category, maintenance, backup and freshness. Complete empty stock can establish zero; partial/mixed/unknown coverage cannot. A fresh published closure can establish zero independently. Do not activate motorcycle `BookableCount` without clarifying resource compatibility versus CAR-only reservation permission. No Facility producer changes are authorized. AV-D2 needs disjoint pool membership/rollup, unit and correlation evidence, writer/release chain; no invented slot IDs or sums of overlapping parent/child stock.

AV-E2 review must establish actual consumer, reusable existing endpoint/boundary, excluded-bay model coverage, per-resource physical/projection/eligibility/overlay uncertainty, privacy, scope, revision identity and source freshness. Distinguish null overlay from proven unreserved. Preserve earlier reservations, separate current physical observations from forecast, and explain why current W can be lower than individually available resource IDs; never choose arbitrary extra protected bays to force equality. No frontend/3D implementation in Operations checkpoint.

### 4.1 AV-E1a delivery and independent review evidence

Agent report: public current named CAR discovery maps `WalkInAdmissibleCount`; requested stay maps `BookableCount`. Five-bay G/W outcomes: before protection 4/4, at equality and 07:00 4/3, after departure 4/4, cancelled protection 4/4, one other backup 3/2, added sixth fixed backup 4/3. Actual fulfillment distinguished by entitlement/session/effective-resource evidence. The 57-bay HTTP fixture used real Operations PostgreSQL with synthetic Facility and Payment owners; 56→55→56, earlier and adjacent stay 57, overlap 56. Focused reported passes: Operations 58, public HTTP 49, Facility-hosted evaluator/gate 49, chatbot 9 (not additive distinct totals); zero reported failures/skips. All 50 Postman scripts parsed; diff check passed; temporary PostgreSQL removed. No additional SQL/owner calls reported. Offline MVP-04 G=43, W unknown due to admitted unlocated session, B=0; re-evaluate under AV-21, do not assume W=42 without correlation. Installed-data/manual acceptance, loaded latency and peak memory outstanding. Reported local HEAD during implementation 416f243a73a8df9aaba68f17c1348abd0934a6e0, 20 modifications and 2 additions, empty index. Later AV-E2 report records committed HEAD and upstream `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`, clean worktree and tracked v0.6. Local status and test executions remain agent-reported.

Independent reviewer source inspection at exact e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2 (not a fresh local test or claim of latest branch tip):
- `Domain/Reservations/WalkInProtectionHeadroom.cs`: constructor receives `hasUnlocatedVisit`, making headroom indeterminate; repeated `affected.Add(slot)` failure makes it indeterminate; `Count` returns zero early when distinct available <= certain deductions. These are concrete AV-21 correction targets. Early zero is no longer proof of an exact signed result. Scope-excluded protected bays currently become indeterminate; preserve uncertainty when material, consume authoritative recovery facts, not invented demands.
- `Domain/Reservations/ReservationAvailability.cs` L61–65 constructs the current named CAR headroom helper from `visits.Any(v => v.Slot is null)` (not a category-aware count or identity correlation). L108–113 retains distinct count and interval bookability independently. L216–228 supplies protected-bay correlation to the helper. Use existing normalized facts, not flattened display flags, for U and R.
- `Persistence/Repositories/DiscoveryCapacitySnapshot.cs` L25–28 reconciles occupied IDs against located sessions in supplied candidates, not necessarily all visible/excluded bays. Do not infer full physical inventory or exact U from that subset. `CapacityVisit.cs` retains session ID, reservation ID, observed slot, category and allocation witnesses.
- `Application/Discovery/ParkingSearchHandler.cs` L201 currently maps the existing W directly for current search; L112/121 use positive `availableOnly`; L127 sorts by availability. Audit all callers and DTO/contract validators for signed values before changes. Canonical signed calculation and Driver-facing projection must be explicit.

Source links: [headroom](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs), [evaluator](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs), [snapshot](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacitySnapshot.cs), [search handler](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs). Agent handoff: `docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md`.

### 4.2 AV-E2 design report — review disposition (source report supplied by lead; no implementation)

The latest agent report (attached pasted report, sections A–P) identifies a useful existing result, but a real producer gap: no revision-bound complete authorized visible model manifest correlated to complete ordinary CAR calculation scope. Current public search passes only eligible candidate bays; Facility layout uses primary category and local stored AVAILABLE+UNRESERVED metric, with separate visibility/redaction. Existing driver mapping collapses physical/overlay into a single status and binds geometry by slot code; layout timestamp/prototype `IsFresh` is not evidence of fresh physical observation. Driver adapter currently reportedly uses `/api/discovery/parking-lots`, not proven canonical search. These are agent source findings, not live consumer verification.

Reviewer supports Facility as frontend-facing composer **in principle**, subject to owner/lead agreement: reuse authorized `GET /api/parking-lots/{id}/operational-layout` and one private bounded Operations calculation per selected site; join by registered slot ID and proven revision, redact last. No browser-supplied trusted resource arrays, per-slot HTTP fan-out or expanding public search with every bay. Keep all authorized visible registered IDs separate from ordinary eligible category scope; floor filters are display only, not site-wide count scope. Excluded objects remain visible where authorized, not automatically added to stock. Unknown/failed calculation is not false; null overlay is not proven unreserved. Do not expose private identities or masked backup via flags, reasons, aggregates or combinations. Owner must certify revision-to-asset/membership mapping, observation coverage/timestamps, exclusive category and complete ordinary scope; do not invent new model revision if existing version proves binding.

Agent proposed `POST /internal/availability/v1/sites/{siteId}/named-resources:calculate`, dedicated `availability:named-resources:read` service permission, opt-in current/point/interval on layout, explicit visible/ordinary membership and applicability/status. Proposed limits one site, 2,048 resources, 2 MiB request/response, 5 seconds, 7-day horizon and <=24h interval; all remain proposals, not approved wire contract/auth/limits. Future point uses G and projected occupation; no future W. Interval uses B and row compatibility, point facts labeled at start; owner eligibility must cover accepted prospective buffered stay where required, not merely an unbuffered stay if maintenance rules require buffer. No new endpoint, service authentication, revision schema, Facility/FE changes now.

**Recommended next slices:** AV-E1a.1 (provisional label) addresses AV-21 in the existing evaluator; then AV-E2a internal-only proposal is re-reviewed against corrected G/signed W/B and owner evidence. Agent's proposed three files (`Application/Discovery/NamedResourceAvailabilityResult.cs`, `NamedResourceAvailabilityMapper.cs`, `tests/Services/SmartParking.OperationService.Tests/NamedResourceAvailabilityMapperTests.cs`) may be useful only if actual independent caller/contract need is proven; do not create a disconnected DTO/mapper solely to pass synthetic tests or duplicate the calculation. Exact file-level plan and implementation authorization remain separate. Later AV-E2b scope/transport and Facility composition require owner/lead approval. Update the old report's shared-bay acceptance fixture to exclusive categories and its gate enforcement dependency to advisory-only; no mandate to revisit gate design now. Scope extension must prove that adding display-only excluded IDs cannot alter G/W/B under identical evidence or erase uncertainty. AV-E2a cannot certify a complete 3D projection from synthetic manifests alone.

## 5. Acceptance and next implementation gate

Preserve prior acceptance cases (historical matrix below, with AV-20 supersessions) and the verified AV-E1 57→56 empty-protected example. Add an occupied-protected regression with otherwise eligible inventory: 57 total, one unrelated occupant on the protected bay, G=56, W=55. For the five-slot canonical fixture require G=4/W=3; before protection starts G=4/W=4 while A remains; after verified departure within protection G=4/W=4; fixed backup does not offset R. Test exact accepted protection start, cancellation/release, confirmed zero-deposit, live unpaid hold/no confirmed protection and H, genuine fulfillment, different entitlement on same slot, effective reassignment and finite tails, missing accepted policy and correlation evidence, category/scope isolation, signed headroom (AV-21), exact zero vs negative vs unknown, fresh closure semantics. Test known positive/zero/null and approved public handling of signed deficit through public ranking, availableOnly, cursor and chatbot consumers; preserve pricing and historical location. Test unchanged interval earlier/adjacent/overlap/buffer and existing guarded admission, late payment, allocation/session identity and rolling horizon. Do not blindly update historical assertions for the distinct count.

Inspect normalized facts and current consumers, then propose and implement only the narrow evidence-supported AV-21 correction when authorized by the accompanying checkpoint prompt. Stop affected cases if source evidence or material contract decisions are missing. No gate writer integration, no allocation/maintenance workflow changes, no new external API, and no automatic AV-E2 implementation. No additional database/container authorization carries forward. Update current normative requirements and API/Postman/seed expectations/owner handoffs to distinguish signed advisory headroom from actual occupancy and bookability; record future operational items in the existing deferred register. Retain historical test evidence and Git control.

## 6. Verification history and continuation protocol

The historical appendices below retain source evidence, exact commands, inventories and measurements. They are historical verification, not execution evidence for AV-21. The nine-case PostgreSQL gate and three extended cases passed after the narrowly corrected ACTIVE-session fixture; overlapping Operations regression groups must not be summed as distinct. AV-D1 2+2 focused tests used domain/synthetic HTTP evidence. Sparse measurements establish six current SELECTs per batch for 1/10/100 sites (not a loaded speedup); 2,048 returned main facts per tenant/site/family, sentinel 2,049, max 100 site scopes and 2,048 candidate resources per batch. Overflow affects only that site; not a guarded admission or business capacity cap. Do not reopen without concrete evidence. No new tests executed while consolidating this record. Last verified source SHA is above; recheck actual branch, upstream/index and worktree before implementation.

| Revision | Recorded change |
|---|---|
| v0.1, Nov 28 | AV-01–16, initial approved architecture, source audit and checkpoint proposal. |
| v0.2, Nov 28 | AV-A accepted, AV-17–19, AV-B initial implementation. |
| v0.3, Nov 28–29 | AV-B corrective slices and AV-C internal retrieval/preflight. |
| v0.4, Nov 29 | PostgreSQL closure, bounded measurement and public CAR AV-E1. |
| v0.5, Nov 29 | AV-E1 accepted, AV-D1 Case B evidence/handoff. |
| v0.6, Nov 29 | Consolidation and AV-20 explicit approvals; current public count changes to headroom, no backup offset. |
| v0.7, Nov 29 | Record accepted AV-E1a delivery, AV-E2 source review, AV-21 per-bay deduplication, effective recovery fact consumption, exclusive categories, unlocated accounting, signed W and advisory-only gate. |

Act as architecture reviewer/coding-agent supervisor; do not become primary implementer without request. Latest explicit decision wins. Keep source facts, agent-reported tests, real PostgreSQL, broker/live/manual acceptance and estimates distinct. Future revisions retain IDs and clearly mark supersessions; preserve Git control, manual acceptance and infrastructure approval. The companion SPARK-273 historical record stays intact; link any approved cross-rule amendment. AV-20/21 are not permission for gate redesign or new schemas. The signed public Driver policy and external AV-E2 contract remain review items. Use this file for new chat context rather than requiring five older files. Historical documents below are preserved for audit, not active prompts.

## Appendix A — v0.1 historical design, source findings and acceptance baseline

> Historical only. The following old status, proposed AV-A assignment, gates and union-count examples are retained for provenance, not current instructions. AV-17–21 and sections 1–6 above supersede them. In particular physical resource deduplication remains valid, but public current count equality is superseded.

### 3. Target calculation flow (approved direction; exact implementation pending)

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

#### 3.1 Calculation and result semantics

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

#### 3.2 Performance implementation priorities

1. Establish actual baseline query count and timing on representative fixtures where feasible; do not invent measurements.
2. Batch reads by bounded site groups and fact family, retaining scope validation and the existing coherent local snapshot/guard semantics. Avoid a separate transaction and repeated query families for each site where the approved batched path can replace them.
3. Index normalized facts once; avoid scanning all facts separately for every slot. Named-slot point evaluation may approach O(resources + relevant facts) when facts are indexed and predicates are simple; this is a design expectation, not a benchmark.
4. Preserve meaningful interval boundaries (commitment start/end and buffered tails, allocation/scan boundaries, projection horizon, protection and restrictions where applicable). Inspect repeated full scans at each boundary; optimize only where justified while preserving all conflict and evidence rules.
5. Measure SQL counts, elapsed fact retrieval, domain evaluation, full request latency, cancellation/deadline and memory across increasing site/resource counts and repeated future selections. No speculative indexes or cross-request cache; propose separately if evidence supports them.

### 4. Verified source findings and remaining gaps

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

#### 4.1 Canonical requirement links

- [Policy catalogue — protection and occupancy projection formulas](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/policy-catalogue.md#L14-L18); policy revision conventions at line 3.
- [SRS Reservations & Allocation — FR-BAS-04](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/srs/modules/04-reservations-allocation.md#L278-L285); occupied/protected example around line 50; allocation timing around line 34.
- [Facility Capacity business rules — independent category capacity, distinct blocked resources, backup and protection](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/02-facility-capacity.md).
- [Reservation and Allocation business rules](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/04-reservations-allocation.md).
- [Sessions and Operations business rules](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/business-rules/05-sessions-operations.md).
- [SRS Discovery & Visualization — FR-CAP-01 and independent model states](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/01-requirements/srs/modules/03-discovery-visualization.md).
- [November 5 reservation first-slice decisions](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/05-project-management/decision-log/2026-11-05-reservation-first-slice.md) and [November 18 amendment](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md); later explicit SPARK-273 decisions supersede older conflicting mechanisms.
- [SPARK-272 API contract](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/03-design/api/SPARK-272-parking-search.md).
- [Shared availability evaluator](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs) and [discovery reader](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityReader.cs).

### 5. Current dependencies and approval gates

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

### 6. Historical acceptance examples and minimum verification targets (AV-20/21 supersede public count equality, shared-category MVP, unlocated and headroom cases)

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

### 7. Implementation checkpoints (refactor, not original SPARK-272 A–C)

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

#### 7.1 Immediate AV-A coding-agent assignment

Use the latest Checkpoint A prompt from the 28 November architecture review; this section is a self-contained compact execution handoff if that chat is unavailable.

**Read-only task:** Record actual branch, full HEAD, upstream, index/worktree, current instructions and relevant develop differences. Reuse section 4 findings; recheck only materially changed source. Inspect canonical rules and latest SPARK-273 amendments, actual policy seed/context, complete `EffectiveCommitments` partial implementation and all shared evaluator callers. Trace current/future/interval discovery, quote/slot selection, guarded admission and late reacquisition, actual physical scan, existing model state reads, and allocation dependencies without changing them. Audit CAR/MOTORCYCLE schemas, pool/resource membership and authoritative owner/writer paths, existing contracts, backup and maintenance evidence. Investigate per-site query/transaction pattern and indexes, propose bounded batched reader and indexed snapshot. Determine exact minimum reusable resource result and existing interface reuse; do not create wire contracts. Identify source contradictions and stop only affected scope for decisions. No production edits or Git/Jira writes.

**Return report:** (A) executive verdict, (B) actual baseline, (C) approved rule inventory with exact paths/lines, (D) actual source/consumer matrix, (E) category/resource evidence matrix, (F) precise missing Facility dependencies/handoff, (G) proposed minimal engine types/algorithm and purpose-specific rules, (H) bounded retrieval and performance plan, (I) exact files to add/modify/delete by checkpoint and contract/schema impact, (J) focused verification and actual baseline measurements if authorized, (K) assumptions, potential flaws, alternatives, regressions and cross-service impact, (L) only genuine unresolved decisions requiring approval. Stop at the report. Do not begin AV-B without approval.

### 8. Historical baseline and current status (28 November 2026)

#### 8.1 Prior accepted SPARK-272 work — do not reopen automatically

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

#### 8.2 Availability-refactor status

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

## Appendix B — v0.2 unique historical baseline and AV-B delivery

> Historical only; subsequent checkpoints and evidence supersede its pending statuses. The v0.1 duplicate is omitted. AV-17–19 are in section 2.

### Accepted source baseline

The feature branch and its origin tracking ref matched 6745319901b637eb938e06d3b58973c22748fb60. Local develop cbcd29d8a94c6eef748ba321a6e96d313d151309 was the merge base (feature +12). Against origin/develop c1343a489ae603ac9d886d8096c4027e1b20c800 the feature was +12/-9. The index and tracked worktree were clean. The two untracked inputs were this record's predecessor and the SPARK-273 v0.8 record. AV-A established local source behavior only. It did not run a database or measure latency. The normal successful Operations path opens one read-only repeatable-read transaction with 6 SELECTs for current or 8 for interval per site, plus SET and transaction control. At 100 eligible sites that gives 600 or 800 SELECTs. The offline 57 versus expected 56 current CAR case remains a public integration regression.

### Delivery and approval gates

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

### AV-B implementation evidence

The Operations domain and application mapper now expose current point, future point and whole-stay named-resource results. Production search still uses the overlap-only CAR adapter. Guarded admission and physical scan retain their entry points. The resource result keeps observed occupancy, target occupancy, commercial and unpaid claims, advance protection, effective assignment, backup, eligibility, reconciliation and presentation overlay separate. A wrong scan can fence a decision while an independently known assignment remains visible. General protection is independent of commercial quota and the accepted buffered interval.

Final focused runs on this worktree: Operations 30 passed, 0 failed, 3 skipped. Facility-hosted reservation domain/gate regression selection 64 passed, 0 failed, 0 skipped. The isolated Operations PostgreSQL setting was absent. No new latency, live public search, broker, pool, 3D or manual acceptance evidence was collected. Historical revision recovery and complete target-time Facility evidence remain dependencies. See the active SPARK-272 session for the commands and intermediate test corrections.

### Revision history

v0.2, 28 November 2026. Accepted AV-A, incorporated AV-17–19 and approved only AV-B. See the retained v0.1 history below.

---

## Appendix C — v0.3 historical delivery record

> Historical only. Status, staging and next actions below refer to that report date, not the current worktree or authorization.

### SPARK-272 availability decisions v0.3 — AV-C preflight

### 29 November 2026 — internal AV-C implementation ready for architecture review

**Status.** Both AV-B corrective gates passed. The internal AV-C batch reader is implemented and registered. PostgreSQL execution, live isolation and performance measurements await a disposable database. The public CAR handler continues to call the overlapping-commitment scalar reader. AV-E1 awaits separate approval.

**Baseline.** Branch `feature/SPARK-272-driver-view-parking-information-and-availability`, HEAD and local upstream `a095d3720598804eb687f83456b97d173c0ffa43`. At entry the active session, the domain evaluator and its discovery tests had unstaged edits, and this continuation was untracked. The index was empty. Both corrective changes and AV-C are in the working tree.

#### Policy, facts and scope

One nonempty input batch accepts up to 100 trusted tenant/site pairs and 2,048 candidate resources in total. The reader begins a local read-only repeatable-read transaction, takes the database statement timestamp once, and serially reads site state, holds, applicable current policy, open sessions, effective allocations, reservations, necessary referenced revisions and category quota. Current general reads skip current policy and quota. Future points use occupancy validity anchored to that database timestamp. Whole stays use the prospective window, buffer, projection and category quota. Each stored booking supplies its accepted buffered end once. Current or historical policy selection retains platform/site identity and bounds. A missing required policy yields uncertainty where material.

The scope arrays are zipped in PostgreSQL. Each active allocation owner is selected with its tenant, site and reservation ID. Site state and edit holds are deliberately checked by site ID so a conflicting tenant cannot hide a hold or turn a mismatched site into a normal result. Each calculation receives site-specific grouped facts, the original Facility observation time and configuration version, and separate Operations evaluation time. Open visits include all vehicle categories. Physical disagreement is checked against the observed slot, independent of the forecast. No network call occurs inside the Operations transaction.

The reservation query retains active allocation owners, commercial overlaps, relevant pending holds and upcoming confirmed, allocated or parking entitlements. For upcoming entitlements it compares the distance to the target with the accepted JSONB `Values.RESERVATION_PROTECTION_WINDOW` in minutes. The typed nonnegative integral comparison includes equality. Unreadable, missing or out-of-range values survive selection for recovery or uncertainty. No current-policy lookahead ceiling applies. For legacy evidence, the writer's `Platform` and `Site` references must match exact IDs, versions, owner scope and effective time at booking creation. Superseded history must cover acceptance. Recovered durations are resolved once per validated revision pair within the site snapshot. A missing or contradictory reference leaves protection unknown. The reader performs no backfill or payment-state prediction.

The site-specific technical limit is 2,048 rows per session, allocation and reservation family. The query requests one extra row and returns an unknown result for that site on overflow. This implementation choice bounds materialized work even when many future records have unreadable accepted policies. The limit measures facts and is independent of the Facility inventory ceiling. A busy site can exceed it within otherwise valid inventory limits. The three main families can each return up to 204,900 rows over 100 sites, and the database may examine more rows. Request-local indexes group sites, bookings, sessions, allocations and policy references. The inherited domain evaluator still revisits facts at relevant temporal boundaries.

#### Focused verification

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~DiscoveryCapacityBatchTests|FullyQualifiedName~DiscoveryAvailabilityTests|FullyQualifiedName~ReservationAdmissionBranchTests"
dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo --filter "FullyQualifiedName~ReservationPolicyTests|FullyQualifiedName~ReservationAvailabilityTests|FullyQualifiedName~ReservationGateUseCaseTests"
git diff --check
```

Operations finished with **43 passed, 0 failed, 3 skipped**. Facility finished with **54 passed, 0 failed, 0 skipped**. Both projects compiled. Final counts include overlapping corrective coverage. The passing tests include Npgsql command construction and parameter inspection without connecting, historical resolution, policy-purpose isolation, paired scope validation, physical mismatch, overflow, incomplete evidence and the internal 57-to-56 fixture at protection-start equality. The synthetic protected fixture still offers the 07:00–09:00 stay. The three new database fixtures cover actual SQL selection and allocation tails, per-tenant protection and concurrent physical changes under repeatable read. All three skipped. The three historical guarded database cases are independently outstanding. During development a malformed C# SQL string failed compilation and was corrected. The successful standalone Operations test-project build used `dotnet build tests/Services/SmartParking.OperationService.Tests --no-restore --nologo`. Build warnings include NU1900 audit connectivity, NU1903 AutoMapper advisories and CS9107 persistence constructor warnings.

#### Performance and disposable verification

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

#### File and Git handoff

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


### 29 November 2026 — second corrective gate passed

The booking's original claim previously controlled whether the engine checked replacement corroboration. An active OCCUPIED allocation and its owner's single physically located visit on the allocated bay now undergo an independent session identity check in ReservationAvailability.ObserveAt. A different explicit session ID preserves the issued allocation and actual location, marks the affected bay uncertain and suppresses a definitive claim. Matching, absent, reserved and expired evidence retain their existing paths. The mapper already supplies the two identities. Neither guarded precedence nor actual scan workflows required edits.

DiscoveryAvailabilityTests exercises 11:59, 12:00, 12:30, 12:59 and 13:00. Both the projected result and shared guard preserve the matching assignment through 12:59 and require reconciliation for the mismatch. Both release the allocation's effect at 13:00 while retaining actual occupancy. The original rolling-horizon regression remains covered.

The two build-and-test commands in the first corrective record (Operations DiscoveryAvailabilityTests and Facility ReservationAvailabilityTests plus ReservationGateUseCaseTests) passed 32 and 49 cases respectively, zero failures or skips. A preceding Operations run passed 31 and failed one assertion because its hand-built guarded fixture omitted the persisted target. The final fixture supplies the same target and claim as the mapper. Build output included NU1900, NU1903 and existing CS9107 warnings. The three PostgreSQL cases still await an approved disposable database. The focused corrective gate is clear for internal AV-C work.


### 29 November 2026 — corrective gate failed, AV-C held for review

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

### 28 November 2026 — original preflight record

28 November 2026. The lead accepted AV-B at its reported verification level subject to preflight and authorized AV-C only. v0.2 (Appendix B) retains AV-01–19 and the historical record. Its earlier checkpoint status is superseded here.

Initial branch feature/SPARK-272-driver-view-parking-information-and-availability, HEAD a095d3720598804eb687f83456b97d173c0ffa43, one ahead of the origin tracking ref at 6745319901b637eb938e06d3b58973c22748fb60. Initial index and worktree clean. AV-B reported 94 passes and three disposable PostgreSQL skips. Public protection and live database performance remain unverified.

### Preflight finding

At 08:00 a PARKING booking claims A until 14:00. Its linked open visit is observed on B without an allocation. With four-hour projection, evaluate admission for noon–13:00. An in-memory probe of the existing local domain assembly returned OCCUPANCY_RECONCILIATION_REQUIRED for both proposed locations. The parent source drops this unallocated visit from the admission observation set at noon, yielding SLOT_TIME_CONFLICT on A and allowing B with the other test constraints clear. AV-B retains all reservation-linked visits after the horizon in ObserveAt, including this one with no effective allocation. This changes guarded admission and can affect late paid reacquisition.

Proposed narrow correction: retain actual observations for independent reporting and allocation corroboration. In guarded conflict evaluation after the horizon, carry forward only witnesses relevant to an active reservation-linked allocation. Preserve actual-time scan checks and pre-horizon reconciliation. Add regression coverage for both bays before and at the horizon and keep the genuine replacement/tail regression.

AV-C is held at its conditional preflight. No retrieval or production changes have been made in this checkpoint. Its authorized direction remains exact tenant/site batches, a local read-only repeatable-read snapshot, accepted protection lookahead and historical revision recovery, and purpose-specific policies. The source baseline remains six current/eight interval SELECTs per eligible site. There is no after measurement. Public CAR cutover and retirement of the scalar CountAvailableCars/CountAvailable adapter remain AV-E1; the three database tests and public MVP-02 acceptance remain outstanding.

## Appendix D — v0.4 historical delivery record

> Historical only. Status, staging and next actions below refer to that report date, not the current worktree or authorization.

### SPARK-272 availability decisions v0.4 — public CAR integration

### 29 November 2026 — AV-E1 submitted for architecture review

The lead accepted both AV-B corrections at their reported verification level and conditionally accepted AV-C. The lead authorized AV-E1 upon passing the isolated PostgreSQL and retrieval-bound gate. That gate passed. Public current and interval CAR search now use the Operations batch reader. AV-01 through AV-19 continue to apply. The complete v0.3 continuation (Appendix C) retains the original decisions, corrective history, skipped runs and internal reader baseline. The [SPARK-273 v0.8 reference](SPARK-273-Architecture-Decisions-v0.8.md) supplies the shared guarded behavior.

Branch `feature/SPARK-272-driver-view-parking-information-and-availability` entered with a clean worktree and empty index at `62ad4486befa98df67c45c53d57d41716e1d30a8`. Its local origin tracking reference was `a095d3720598804eb687f83456b97d173c0ffa43`, one commit behind. Earlier corrective and AV-C changes were already in HEAD.

### PostgreSQL closure

The Operations connection was initially unset, and the filter skipped all nine database cases. The lead authorized a fresh temporary container from the local `postgres:16-alpine` image. The test used loopback, temporary storage, a new `spark272_gate` database and the checked-in Operations schema. Only this instance supplied the connection for the tests. The first configured run passed eight cases, including both plate guards and late-payment reacquisition. The isolation fixture confirmed PostgreSQL reported `repeatable read/on`, then its independent writer inserted an empty session status and PostgreSQL rejected it with SQLSTATE 23514. The lead approved setting the test writer's status to `ACTIVE`. All nine then passed, including the concurrent commit and subsequent independent read. The database fixtures checked scope pairing, allocation tails and their owners, physical disagreement, tracking behavior, distinct site policies, subset selection, and guarded predicates.

Additional real-database fixtures covered a six-hour accepted historical duration under a four-hour current policy, protection-start equality and the prior instant, exact historical platform/site identities and effective time, independently valid zero, missing evidence, a wrong-tenant policy reference and a structure-edit hold. Malformed snapshot values survive selection for recovery or material uncertainty. Database execution complements the existing parser and contradiction tests. The focused evaluator regressions preserve the wrong-location horizon and the occupied-allocation/session identity decision at allocation-end equality. The test container was stopped and its automatic removal verified.

### Retrieval limits and measurements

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

### Public behavior and retirement

`GET /api/parking-search` validates published site and configuration evidence and supplies named eligible resources and observed occupied IDs to the batch reader. Current maps `GenerallyAvailableCount`. A requested stay maps `BookableCount`, applying the site's prospective buffer, the accepted buffered ends of existing commitments, occupancy projection, and the CAR quota. Facility checks maintenance for the requested half-open stay. An occupied observation remains independent of forecast expiry. The handler validates returned scope, version and timestamps, checks freshness at delivery, and retains nullable counts, known closure and known zero. A continuation re-evaluates observations and can return `SEARCH_CHANGED` after a protection boundary affects ranking.

A controlled public HTTP fixture used real Operations PostgreSQL with synthetic Facility and Payment owner responses. Of 57 eligible CAR slots, a confirmed booking protected one. Current counts were 57 outside and 56 inside its accepted four-hour window. An earlier stay and a zero-buffer stay ending at booking start each returned 57. A one-minute overlap returned 56. Removing accepted evidence yielded null and excluded the site with `availableOnly=true`. The deterministic five-site seed preview at T returned current counts 43, 56, 39, 43, unknown and interval counts 45, 4, 2, 0, 4. The original 57 at MVP-02 is retained as historical evidence. Installed-stack Postman, live chatbot and browser acceptance remain with the user.

The old per-site interface, implementation, result, DI registration, and scalar domain/application entry points have been retired. Test callers and the seed preview now use the shared calculation. Guarded commercial and physical checks retain their purpose-specific entry points. Public response shape, pricing and the historical-location route retain their contracts. The shared calculator remains category-aware. CAR is the supported public inventory. Motorcycle inventory stays unknown. External per-resource output requires its own contract.

### Verification commands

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

### Proposed staging inventory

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

### Next checkpoint

AV-D1 can proceed as an independent Facility checkpoint for complete registered motorcycle resource evidence. AV-D2 requires proven pooled stock, membership, occupied units, correlation and release. AV-E2 can be reviewed independently for named CAR resources when the intended consumer, resource identity, per-resource uncertainty and freshness contract are established. The aggregate public search already serves AV-E1. No subsequent checkpoint has started.

## Appendix E — v0.5 historical delivery record

> Historical only. Status, staging and next actions below refer to that report date, not the current worktree or authorization.

### SPARK-272 availability decisions v0.5 — AV-D1 named motorcycle evidence

### 29 November 2026 | Architecture review outcome

**AV-E1 accepted. AV-D1 Case B, blocked on Facility evidence.** The lead accepted public CAR activation, both AV-B corrective slices, AV-C retrieval and its isolated PostgreSQL gate at the verification level in the complete v0.4 baseline (Appendix D). AV-01 through AV-19 and the [SPARK-273 specific-slot CAR decisions](SPARK-273-Architecture-Decisions-v0.8.md) continue to apply. Installed MVP data, manual Postman, live chatbot and frontend acceptance remain outstanding.

Branch `feature/SPARK-272-driver-view-parking-information-and-availability`, HEAD and local `origin/feature/SPARK-272-driver-view-parking-information-and-availability` both `11c5882d9485c82e3175875acc643c34126ea140`. The branch already contains AV-E1. Initial index and worktree were clean.

### Owner evidence since AV-A

The AV-A comparison point is `6745319901b637eb938e06d3b58973c22748fb60`. The feature-branch diff from that point through HEAD contains no Facility production changes. Across locally available refs, commit `f2c4b2551aecfb02f97fcdae27d3cf6d6ed96c3b` introduced the candidate validator, reader and eligibility SQL; their path history shows no later amendment. The checked-in validator explicitly requires CAR. The reader requires a CAR publication and selects CAR compatibility. The older 3D layout reader sums configured motorcycle maxima and counts occupied primary-motorcycle rows. Neither the catalogue category nor the layout supplies disjoint stock or exhaustive named coverage. Whether any particular site actually has mixed stock remains open.

The named candidate route/type search also found no matching Facility implementation on locally recorded `origin/develop` (`c1343a489ae603ac9d886d8096c4027e1b20c800`), `origin/feat/SPARK-238-facility-structure-port` (`c55df13f5178c1cf8a405d593dc369fb7444d064`) or `origin/feat/SPARK-228-3D_Model_BE` (`9b058e0b45ce326c14b10cd5a64a6f7f99a0c06c`). The last contains `src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs`. The history and source findings describe this checkout and cached refs. Unpublished work, newer remote tips and deployment state were not verified. There is no newly identified motorcycle producer to activate.

Operations already forwards the filter category in its private HTTP client and can calculate from complete named evidence for either category. The public handler intentionally selects CAR candidate batches and maps each eligible ID as CAR. Today's open motorcycle results retain nullable capacity and independent price. Fresh published closure can yield known zero independently of inventory. Removing the CAR check alone would call a contract that rejects the request. Marking all returned rows motorcycle-compatible would also lose the distinction between a complete site and a partial registered list.

The [standalone Facility handoff](../handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md) identifies the exact source files, minimum private contract amendment, acceptance matrix, future Operations changes, interval product question and AV-E2 decisions. These are proposals. The checkpoint changed three documents only.

### Verification

The direct source-history checks and focused test commands were:

```powershell
git status --short --branch --untracked-files=all
git rev-parse HEAD '@{u}'
git diff --name-status 6745319901b637eb938e06d3b58973c22748fb60..HEAD -- src/Services/FacilityService
git log --all --format='%H %s' -- ':(glob)**/DiscoverySlotCandidateReader.cs' ':(glob)**/ReadDiscoverySlotCandidatesValidator.cs' ':(glob)**/SlotEligibilitySql.cs'
git grep -l -i -e 'slot-candidates:read' -e 'DiscoverySlotCandidate' origin/feat/SPARK-238-facility-structure-port origin/feat/SPARK-228-3D_Model_BE origin/develop -- src/Services/FacilityService
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~CategoryCompatibilityQuotaAndFixedBackupUseDistinctResourceIdentities|FullyQualifiedName~CategoryQuotaIgnoresOtherCategoriesButPhysicalResourceConflictStillApplies"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter "FullyQualifiedName~MotorcycleReturnsCatalogueAndPricingWithUnknownPooledCapacity|FullyQualifiedName~KeywordCombinesWithRadiusAndMotorcycleCategory"
git diff --check
git diff --cached --name-only
```

Both test projects built. The Operations domain selection passed 2, failed 0, skipped 0. It exercised distinct category-compatible resources, fixed backup, category quota and cross-category physical conflict. The public search HTTP test host with synthetic owners passed 2, failed 0, skipped 0. It exercised published motorcycle search with independent tariff and null availability, and filtered motorcycle search with a Vietnamese keyword. Build output included NuGet audit-connectivity and existing package advisory warnings (NU1900, NU1902, NU1903). The Facility endpoint's HTTP 400 motorcycle assertion was inspected in source. Its isolated PostgreSQL run belongs to the AV-E1 baseline. No new container, database execution, manual test or deployed producer check occurred during AV-D1.

The accepted AV-E1 baseline includes the corrected nine-case PostgreSQL gate and three extended cases. The MVP safeguard permits 2,048 rows per tenant/site per main fact family with a PostgreSQL sentinel at 2,049. Overflow makes only the affected site unknown. Guarded admission and settlement have independent predicates. Sparse measurements were six current SELECTs for each of 1, 10 and 100 sites, with whole-reader times of 126.3, 18.8 and 19.6 ms respectively. Loaded latency, peak memory and production deadline behavior remain unmeasured. AV-D1 required no performance or infrastructure changes.

### Next review and Git handoff

Ask Facility to establish the owner invariant for complete named motorcycle coverage and verify its category-bound candidate response. Keep motorcycle interval publication pending explicit interpretation of resource compatibility versus reservation permission. AV-D2 remains deferred until owners establish separately countable stock, membership, commitments, occupied units, overlap and release. Recommend a parallel **design review** for AV-E2 named CAR output. Eligible named CAR rows are already available internally. Complete model coverage requires agreed identity, projection scope, physical/eligibility evidence, freshness and uncertainty semantics.

Proposed staging inventory after review:

- Add `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`
- Add `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.5.md`
- Modify `ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md`

Suggested summary `docs(discovery): record named motorcycle evidence dependency [SPARK-272]`. The worktree handoff consists of the three documents above and an empty index.
