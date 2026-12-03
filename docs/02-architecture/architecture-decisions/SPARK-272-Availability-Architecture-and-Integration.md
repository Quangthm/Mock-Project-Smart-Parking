# SPARK-272 availability architecture and integration

**3 December 2026 · SPARK-272 configuration cutover.** Operations forwards a bounded batch of site/tenant pairs to Payment with its signed `discovery:prices:read` permission. CAR search uses fresh Facility candidate evidence. For other sites Operations reads active local structure state. A site with no usable attribution causes a dependency error. A scoped site without a tariff returns `not_configured`.

DC-D12 accepts the onboarding gap. Closed CAR sites, MOTORCYCLE sites and stale candidate batches may lack an active Operations structure row after Facility creation or publication alone. The search can return HTTP 503 before calling Payment. The five-site MVP seed supplies matching active rows by design; installed rows require verification. Tenant attribution alone establishes neither availability freshness nor completeness. DC-D13-R retires the deployment overlays and preserves Assistant’s HTTPS requirement. DC-D14 updates the published Scan status in §§18 and 20. [Retirement and evidence ledger](../../../ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md)

## 1. Purpose, scope and status

Operations answers three different questions about a named CAR site: which ordinary bays are generally available, how many additional ordinary walk-ins the lot can accommodate, and how many bays support an entire requested stay. A site may have four free bays and capacity for only two additional walk-ins. An authorized floor view may show none of those four bays.

**2 December 2026 · DOC-A07 accepted the independently reviewed [published AV-DOC.2a foundation](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/bc108483853e790d87de4cb26eeed1b51256158d).** This is the canonical availability architecture and integration reference, subject to the latest explicit Lead decisions and approved companion requirements. **Implemented** describes source on the [Operations implementation baseline](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/76995626db85bb5d00a5adbafbadf7da45cf95d0). **Qualified** identifies the stated controlled or isolated database evidence. **Target** identifies an approved direction awaiting implementation or joint proof. **Deferred** identifies a dependency or separate decision. A release or manual acceptance requires its own evidence.

The [SRS](../../01-requirements/srs/smartpark-srs-v1.1.md) owns product requirements as amended. [SPARK-273](../../05-project-management/decision-log/SPARK-273-Architecture-Decisions-v0.8.md) owns reservation lifecycle, immutable quote, guarded admission and payment handoff. The [authorization ADR](authorization-freshness-and-current-access.md) and [operation matrix](../../01-requirements/srs/authorization-operation-classification.md) govern global access. The [Coding Skill](../../07-skills/SmartPark-Coding-Skill-v1.0.md) governs shared implementation conventions. Public and private API specifications own exact wire details. Owner handoffs govern team assignments and acceptance. Historical decision records preserve the reasoning and original evidence.

## 2. Terminology and independent facts

A **registered resource** has a genuine site-scoped Facility identity. **Ordinary stock** contains eligible resources of the selected exclusive category after applicable restrictions and fixed-backup exclusions. **Visible stock** contains the resources authorized for the selected view. These populations can differ in either direction.

Keep actual recorded location, projected occupation, structural eligibility/restriction, fixed backup, commercial commitment, unpaid commitment, advance protection, effective allocation and fulfillment independently representable. A bay can be occupied, restricted and protected for somebody else. An allocation expresses where a vehicle is expected. Fulfillment requires authoritative linkage among the visit, reservation, and applicable resource. A color or matching time cannot establish who parked there. A recorded active location remains actual until verified movement or departure, including time spent in maintenance.

## 3. Service ownership and authority

| Owner | Authoritative facts and actions | Integration boundary |
|---|---|---|
| Facility | Registered structure, exclusive category, fixed backup, temporal restrictions, publication, model and mapping revisions | Authorize original user, role and assigned tenant/site. Supply structural evidence and compose the authorized model with Operations results. |
| Operations | Entry, sessions, observed parking/moves/departure, reservations, allocations, operational policy, quota and entitlement recovery | Evaluate all measures from one canonical calculation and bounded local facts. Enforce guarded writes separately. |
| Payment | Price and financial execution, settlement/refund disposition and evidence | Search shows a tariff or estimate. Recovery preserves existing rights and delegates financial execution. |
| Frontend | Selection, English labels, rendering, revision checks, user confirmation and refresh | Display supplied measures and observations. Resolve real slot identities before a booking action. |
| Chatbot / IoT | Permitted search interaction and privacy; raw device observations where applicable | Chatbot consumes public aggregates. Sensors or simulations report evidence. Operations accepts operational state. |
| On-site Operator / Notification | Authorized operational discretion, real-world safety/contact, delivery through supported channels | Physical clearance and actual movement require separate evidence. |

New authorized synchronous reads use the applicable JWT and scope. The established SPARK-273 broker eligibility/payment saga retains its approved trust model. Anonymous public discovery remains public. [Service boundaries](../service-boundaries/ownership-and-events.md)

## 4. Business invariants and advisory availability

A read creates no entitlement, quote, allocation, gate permission or fee. Keep exclusive vehicle categories, one effective physical occupant per resource, local first-write-wins capacity guards, scope, session identity and concurrency. A valid reservation-linked entry can remain unlocated. A later scan may establish genuine parking in the expected bay, another ordinary bay, or an exceptionally used backup bay.

Zero, negative or unknown ordinary headroom warrants an Operator warning with an explicit acknowledgement or authorized override in the target interaction. This preserves discretion, for example for turnaround. The read imposes no unconditional rejection, extra admission lock or change to physical safety controls. Record actual observations independently of permission to use a bay. Exceptional parking requires authorization and physical safety. No automatic fine, displacement or settlement follows from W.

## 5. Temporal evaluation and bounded retrieval

| CAR evaluation | G | W | B |
|---|---|---|---|
| Current | At the Operations DB evaluation instant | Signed current W | Inapplicable |
| Explicit future point | Projected at target | Signed projected Wp | Inapplicable |
| Interval | At original stay start | Inapplicable | Throughout the original stay with commercial compatibility |

W is inapplicable outside the approved CAR category. The private endpoint calculates CAR only. Purpose remains explicit even when a future target equals DB time. An elapsed target degrades. The calculation never advances its evaluation clock to the target. Effective time windows use half-open boundaries. Ordinary active occupation and already-admitted unlocated demand project until the exclusive cutoff `evaluatedAt + resolved occupancy validity`. At a resolved four hours, 10:00 projects to just before 14:00. Actual parking persists at 14:00. Reevaluating at 11:00 rolls the cutoff to 15:00. Entitlements, finite allocation tails and restrictions retain their own effective times.

Operations retrieves scoped facts in a bounded read-only repeatable-read transaction. Use the authoritative DB clock, same-snapshot correlated owner witnesses and the union of relevant reservation owners, including qualifying admissions, released owners and effective tails. Apply each fact-family sentinel to its full selection. Retain authoritative observations on visible resources independently. Normalize/index once per evaluation and evaluate relevant temporal boundaries. Do not infer an exhaustive population from a truncated prefix. [Bounded reader](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs) · [Fact selection](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryFactBatchQuery.cs)

## 6. General availability G

At the selected point count distinct eligible ordinary resources of the selected category that remain generally available after applicable occupation, commitments, protection, and effective allocations. Union blocks by effective resource. An occupied protected bay removes one bay from G. A physically empty bay under advance protection can also be unavailable. A verified vehicle parked in an excluded backup bay cannot consume a second ordinary bay merely by being observed there. Quota applies to B. Missing material evidence affects the result at the scope established in §11.

## 7. Ordinary walk-in headroom W and projected Wp

**W = G − R − U.** R counts one additional ordinary accommodation obligation per independently occupied effective bay carrying unfulfilled applicable protection. Several commercially compatible successive claims whose protection windows overlap on that occupied bay contribute at most one such obligation. U counts independently admitted compatible vehicles whose demand has no representation in actual ordinary consumption or an applicable effective entitlement. Correlate by authoritative identity. An unlocated independent entrant consumes U. Once observed in an ordinary bay, the same vehicle consumes that bay and leaves U. Fixed backup cannot offset R.

With complete evidence, five eligible bays, S1 occupied by an unrelated driver and protected for B, plus one independently admitted unlocated CAR, give G=4, R=1, U=1 and W=2. All four remaining bay rows retain their own state. No named spare has been assigned. If B is genuinely reassigned to S2 with no remaining S1 protection, S1 remains occupied and S2 carries the effective claim. With no independent unlocated entrant, G=3, R=0 and W=3.

**Wp(t) = G(t) − Rp(t) − Up(t).** Apply the same correlation at the target. Rp requires independently projected occupation and unfulfilled target-effective protection on the effective resource. Up carries already-admitted independent demand while its ordinary projection applies, with separately effective representation and tails evaluated at the target. Do not forecast hypothetical new arrivals. A missing material owner or unknown duration can prevent a signed result even when G is known. Private Operator W and its minimum may be negative. Public point presentation floors a known value at zero, subject to the supported selector and release.

## 8. Whole-stay bookability B

Use a single compatible named ordinary resource throughout the requested stay. Free bays on different floors or at different times cannot be combined into a single stay. Facility establishes structural eligibility on original `[S,E)`. Operations evaluates commercial conflict on `[S,E+buffer)`, using an existing accepted claim end exactly once. Apply genuine accepted claims, same-site canonical plate guards where relevant, and the smallest applicable remaining commercial quota. Missing/inactive quota row means no cap, a known zero can prove B=0, and invalid or unavailable evidence follows its own failure/uncertainty path. Point G may remain known when B is unknown.

For an otherwise eligible 09:00–11:00 stay, a 15-minute commercial buffer conflicts with a subsequent 11:14 start; 11:15 clears that commercial boundary. Maintenance starting 11:05 falls outside the first original stay and can independently disqualify the next one. The buffer grants no extra physical occupancy time. Search is advisory; SPARK-273 revalidates the actual specific CAR slot and immutable terms under its guarded workflow.

## 9. Protection, admission, allocation and occupation

Accepted advance protection begins inclusively at reservation start minus the accepted protection window. Protection can exclude an empty bay before booking start without extending the commercial claim backwards. A quote consumes no capacity. A live positive unpaid hold consumes the relevant commercial commitment until H without confirmed advance protection. A delayed expiry write does not extend H. Zero-deposit confirmation and later payment receipt linkage have independent timing. Terminal cancellation/release cannot resurrect an entitlement.

A reservation, effective assignment and linked occupant can represent one demand. An unrelated occupant leaves an independent recovery obligation. Preserve the booked identity as history when a genuine effective reassignment replaces its claim for a bounded interval. An allocated bay, actual wrong-bay observation, independent other entitlements and any proven finite tails remain distinguishable. Actual departure clears the corresponding physical consumption. Checkout, payment, gate opening and forecast expiry cannot substitute for departure. [Reservation rules](../../01-requirements/business-rules/04-reservations-allocation.md)

## 10. Policy resolution and immutable accepted terms

Use the purpose-specific persisted platform revision and permitted site override at the relevant instant. Existing claims first use valid immutable accepted terms; recover the exact accepted historical revision when needed. A present-day override cannot retrospectively replace a missing accepted protection or buffer. Resolve the current occupancy validity for projection, the applicable prospective policy for a new stay, and applicable finite hold/allocation times independently. Zero can be a valid policy. Missing, malformed or unavailable evidence never licenses a guessed default. Duration defaults documented in the catalogue describe configuration. They are not fallback constants.

Keep valid persisted read support distinct from the independent Owner save/publish consistency work and concurrency questions. Preserve accepted IDs, snapshots and financial evidence. [Policy catalogue](../../01-requirements/business-rules/policy-catalogue.md) · [Owner publication handoff](../../05-project-management/handoffs/SPARK-272-owner-policy-consistency-handoff.md)

## 11. Evidence quality, completeness and uncertainty

**Exact** means all admissible completions of the trustworthy facts give the same value. A **lowerBound** must be no greater than the result in every such completion. **Unknown** means a material conclusion lacks sufficient proof. **Inapplicable** means the measure has no meaning in the selected mode. Quality belongs to each measure; one unresolved fact need not invalidate an independently known result or observation. A minimum of zero leaves positive capacity possible.

For W, a defensible lower bound can use proven G-minimum minus proven upper bounds on *all* additional R and U. For example, with 80 provably free bays, the other bays bounded, no further unbounded families and R≤2, U≤3 across every legal completion, the signed minimum is 75. For B, count proven whole-stay resources and apply the proven remaining quota bound. Never infer W from green bay rows alone.

Track point stock, stay stock, visits, admissions, reservations, allocations and quota independently. At the 2,049th sentinel row a 2,048-row family cannot certify completeness. Visits overflow can invalidate derived admissions while an independently proven named claim survives. Allocations overflow can withhold reassignment proof. An overflowing reservation-owner union cannot be treated as exhaustive. Preserve healthy sites and independent impossibilities. Scope/transport/DB failures remain failures. A display replica's lag alone cannot veto Operations occupation.

## 12. Public parking search and release boundaries

| Baseline | Public presentation and selection |
|---|---|
| December 4 demo, PR #122 at [27053eab](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a) | Four-field exact-only availability, v2 cursor. A minimum-only result supplies no exact count and fails the positive filter. The approved pin remains historical as develop advances. |
| Published feature source | Six-field exact/minimum/unknown projection, v3 cursor. Current CAR exposes nonnegative W, interval CAR exposes B. A fresh positive exact or certified minimum qualifies. Exact zero, zero minimum, stale and unknown fail the positive filter. Rank by confirmed capacity, with distance and site identity tie-breaks; bind ordered population and quality to continuation. |
| Both public baselines | Current or paired start/end interval. Public explicit future-point selection awaits separate contract review. Preserve anonymous aggregate search, keyword/location/category, independent pricing and sorting, opaque paging, and the authorized Driver last-booked-location read. |

Keep freshness separate from evidence quality. In feature source, stale delivery withdraws both counts. A fresh published closure can establish exact zero with window provenance and no Operations timestamp when the DB was bypassed. Existing public service-window and delivery checks continue under D19. Source publication alone gives no evidence of coordinated activation. [Exact public specification](../../03-design/api/SPARK-272-parking-search.md)

## 13. Private Facility-to-Operations resource read

One authorized Facility request for one site, category and selection invokes the bounded Operations reader once. The published implementation supports current, explicit future point and interval. Measures and visible resource observations come from one canonical evaluation. An appropriately configured and authenticated valid request can obtain a result. The endpoint defaults disabled. The implemented verifier authorizes the scoped service credential; Facility must independently establish the original Operator's role and assigned site.

D18 keeps the structural observation time on input for an age check before canonical retrieval. The DB clock stays internal. The response echoes binding and selection without an evaluation or structural timestamp. There is no private delivery-age recheck, validity lease or second owner read. Authentication, malformed binding, timeout and overload are request failures; valid incomplete evidence can yield a successful degraded response. [Exact private specification](../../03-design/api/SPARK-272-resource-availability.md)

## 14. Facility evidence, model binding and motorcycle stock

Public discovery calls Facility for structural candidates. The private Operator view calls Operations in the other direction. The upcoming public producer must establish genuine scoped identities, exclusive category, completeness, nullable eligibility and fixed backup for applicable point/original stay. D19 withdraws the proposed per-resource validity certificate. Existing public freshness remains in force.

Facility joins authorized observations by genuine registered slot ID and immutable publication/configuration, model-asset and mapping revisions. Keep registered calculation population independent of authorized visible population. Changing floors, zones or display categories can change rows, never an otherwise identical site-wide calculation. A visible-only motorcycle may be actually occupied with no CAR calculation row. A revision mismatch leaves geometry neutral until a compatible authorized read. Never synthesize resources or local counts from the aggregate.

AV-D1 needs genuine exclusive exhaustive named motorcycle structural evidence plus Operations occupation. Distinguish complete empty coverage from unavailable evidence. Motorcycle discovery does not grant motorcycle booking. AV-D2 for pools is deferred until disjoint pool identity, stock, demand, membership and release are established. Preserve prior PR findings as history. [Facility lead handoff](../../05-project-management/handoffs/SmartParking-Facility-Technical-Lead-Handoff-v1.0-20261201.md) · [PR #105 review](../../05-project-management/handoffs/SPARK-244-PR105-Facility-3D-Architecture-Handoff.md) · [Named motorcycle evidence](../../05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md)

## 15. Frontend selection, rendering and refresh

Frontend retains selected site, authorized category, time, floor and view generation. Show current, projected and whole-stay values with their meanings. Label exact, “at least”, unknown, stale, closed and filtered empty distinctly. Render actual occupation independently of restriction, backup, protection and target occupation. Use only authorized composed rows; selecting a visible bay never commits a booking.

On user action, activation, relevant scoped event or reconnect, reread the authorized selection. Coalesce bursts and discard obsolete generations. A current recalculation cannot overwrite a selected future point or interval. Maintain GPS/manual and authorized last-booked origin behavior. For D12 pass a real site and permitted prefill to the booking flow, which resolves actual inventory and obtains a fresh quote. [Discovery FE handoff](../../05-project-management/handoffs/SPARK-276-discovery-frontend.md) · [Shared booking entry](../../05-project-management/handoffs/2026-12-01-D12-shared-booking-entry-frontend-handoff.md)

## 16. Chatbot search, location and privacy

Chatbot uses the permitted public aggregate and distinguishes tariff from interval estimate. Ask for missing or ambiguous category/time/location; never manufacture a stay or guess GPS. Driver history-origin access uses the authorized actor and remains distinct from consented current GPS and manual input. Retain independent language, ranking, FAQ and knowledge responsibilities. A selected result can open the shared booking flow. A card, intent or navigation never reserves a bay.

Keep private IDs, plates, precise location, booking/history data, credentials and private Operator observations outside external model/telemetry payloads under D13. Public messaging uses nonnegative confirmed capacity and release-appropriate quality. Keep filtered-empty results distinct from provider failure. Preserve the exact-only demo adapter until coordinated transition and privacy evidence are ready. Chatbot refreshes on a new request without a new subscription. [Chatbot architecture](../../05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md) · [Demo and privacy gates](../../05-project-management/handoffs/2026-12-01-chatbot-demo-implementation-handoff.md)

## 17. Structural changes, reconciliation and realtime

**Approved target.** Facility validates the authorized change, local version/descendants and same-site batch integrity. Commit the change, audit and required durable fact atomically. A local capture failure rolls back the change. After commit, downstream outage delays delivery/reconciliation. The owner returns the local outcome without waiting for Operations acknowledgement. Publish a scheduled restriction at commit; preserve emergency closure and the actual occupant even on a logically removed resource.

Operations processes trusted, scoped committed facts idempotently. Preserve live occupants, historical identities, prior rights, safe operator notification and genuine financial evidence. Reconcile independent future entitlements under D08/SPARK-402. Payment owns actual settlement/refund. No automatic physical move or duplicate financial action follows. A finite restriction ending removes only that restriction.

Under AV-30.1, after local reconciliation commits or establishes a successful no-op, evaluate affected bounded **current** site/category availability once, including material changes with no bookings. Use committed Operations facts and genuine applicable structure outside write locks. Emit a scoped refresh hint using existing supported SignalR paths. Record degraded/failure outcomes and invalidate where possible. Failure cannot undo the authoritative commit or replay recovery. Active views reread their own selections. D20 calls for genuine existing maintenance activation events. A generic layout ticker does not establish the producer. No polling, boundary scheduler, cache, persistent count projection, new queue/worker or new event fields are approved here.

## 18. Operational limitations and separate work

AV-24.2b-R shipped in `aedc543aa479dbcf92b61b80f75e5b280c09f68a`. The bodyless `POST /api/parking-sessions/{referenceId}/scan?siteId={siteId}` checks the operator’s site access and returns the recorded location on a retry. For an unlocated CAR, Operations locks the normalized plate and then the site, reloads the session and reads genuine Facility structural candidates. Its canonical current evaluation identifies ordinary, eligible, physically empty compatible bays. Scan randomly selects from that set, rechecks vacancy and freshness, and commits the session location, any matching allocation fulfillment and the scoped refresh intent together. [Scan endpoint](../../../src/Services/OperationService/SmartParking.OperationService.API/Controllers/ParkingSessionsController.cs) · [Placement and transaction](../../../src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/ScanParkingSessionCommandHandler.cs)

Operations owns recorded occupation through departure. Departure records the session exit and releases the visit’s active allocations. Facility consumes the occupied slots from the Operations commitments snapshot for layouts. The Facility physical claim/release implementation is retired. The occupancy outbox carries the scoped layout refresh. [Departure](../../../src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/GateDeparture.cs) · [Facility layout evidence](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresParkingStructureRepository.cs)

AV24-R-F01 (`c171495b56b41e4ad26c858ff1d67b115bde2978`) bounds the guarded Facility read to five seconds and links it to caller cancellation. Timeout yields HTTP 504 `DEPENDENCY_TIMEOUT`. Caller cancellation propagates. Both paths unwind before placement or refresh. The two controlled cases verified transaction disposal. Installed PostgreSQL contention and rollback, outbox/broker and SignalR delivery, and manual check-in, Scan and departure remain separate acceptance gates. Owner policy publication, allocation recovery and real-world clearance retain their own owners. [Controlled Scan tests](../../../tests/Services/SmartParking.FacilityService.Tests/ReservationGateUseCaseTests.cs) · [Verification history](../../../ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md)

L03 search scheduling, broader partial results and scaling remain deferred. Current public retrieval batches sites, limits the catalogue and uses a linked execution deadline. The private resource union, per-family database sentinel and concurrency/transport limits each protect a different boundary. No production capacity promise follows from an isolated latency observation. Measure real cost and cancellation before changing a limit or introducing infrastructure.

## 19. Verification and acceptance ledger

| Checkpoint | Recorded result | Evidence boundary |
|---|---|---|
| AV-E2c.1a/.1b | Canonical evaluator, corrections, bounded reader and scope-specific PostgreSQL qualification | Accepted implementation and recorded DB evidence. |
| AV-E2c.2a | 76 distinct controlled passes, one isolated PostgreSQL pass, 18 repeated successful evidence captures | Feature public projection, including C02. No coordinated consumer cutover. |
| AV-E2b.3a | 39 distinct controlled passes | Independent registered/visible occupation. |
| AV-E2b.3b | 29 distinct final passing controlled cases over 30 executions | Private scoped transport, bounds and response handling. |
| AV-E2b.3c | 13 distinct final passing isolated PostgreSQL cases over 16 executions | Earlier technical qualification and its own performance matrix. |
| AV-E2d.1 | 56 distinct controlled passes and 44 additional passing executions | A12 authorized bounded future CAR work. A13 accepted controlled results. Independent post-push source/assertion review at [b35575db](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/b35575dbcbf4dc9ad535de9e29e1f37a376de512) satisfied A14's execution condition. |
| AV-E2d.2 | Four PostgreSQL methods executed once each, five objectives, zero failures, skips or repeats | A14 ran the isolated qualification. A15 accepted methods, objectives and two-file documentation closure. Independent [publication review baseline](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/76995626db85bb5d00a5adbafbadf7da45cf95d0) confirmed inventory and annex preservation. |

Qualification established owner inclusion/scope, full versus narrowed visibility parity, mixed-site sentinel isolation, database-clock forecast and buffer boundaries, and the exclusive cutoff on one DB instant. Seven ordinary future SELECTs and eight with accepted historical policy recovery apply to the recorded fixtures. Historical suites overlap. Independent inspection of published source/assertions did not rerun tests. Installed-service trust/composition, production performance, browser/manual acceptance and activation require their own evidence. [Completed enhancement ledger, including methods, retries, fixtures and cleanup](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) · [Original accepted session](../../../ai/tasks/completed/TASK-SPARK-272-SESSION-20261127.md)

## 20. Dependencies and activation prerequisites

| Work and owner | State at the baseline | Evidence or authorization still needed |
|---|---|---|
| Operations canonical and private CAR read through AV-E2d | **Complete at §19 levels**, default-disabled | Review a configuration/trust and integration package before real activation. |
| Facility 407-A1/A2, AV-E2c.2b and AV-E2b.4 | Independently actionable owner work and joint dependency | Original role and assigned-site authorization, compatible registered evidence, real signer and trusted verification key lifecycle, model binding, one scoped call, neutral failure and actual composition. |
| Named motorcycle / pooled stock | AV-D1 blocked on exclusive producer evidence; AV-D2 deferred | Prove real stock, scope, eligibility and operational observations before counts. |
| Public future-point selector | Separate contract review available | Agree public selection and consuming UX before implementation. Private mode is already qualified. |
| Public .2c, FE/chatbot and AV-F | Joint cutover and manual acceptance pending | Confirm compatible producer and consumers, filtering/cards, D12/D13, actual refresh, representative performance and manual journeys. |
| AV-24.2b-R and AV24-R-F01 | Published Operations-local Scan and bounded dependency read (§18) | Qualify installed concurrency, rollback, scoped delivery and manual parking journeys. |
| L03 | Search scheduling and scaling deferred | Obtain workload measurements before changing retrieval or adding infrastructure. |
| DC-D12, DC-D13-R and DC-D14 | Normal core discovery and reservation implemented. DC-A01 accepts 108 controlled passes at their recorded level. | Review DC-R1 for final acceptance. Seven PostgreSQL skips remain open. The private Facility-to-Operations capability retains its own enablement and trust. Assistant’s trusted Operations origin and installed reads belong to the chatbot owner. |
| D08/SPARK-402, AV-30.1 and Facility 403–409 | Approved direction, coordinated implementation pending | Identify genuine durable producer, idempotent recovery and no-op paths, post-commit evaluation, SignalR scope and consumer reread. |
| AV-DOC | DOC-A07 accepted the published foundation. Independent publication review closed AV-DOC.2b at `8b0bd901e4d2b3dc3b99ed743275d62325a93fc3` and AV-DOC.2c at `5a0657ab002cf31c73a9fb09425af5ffe8a79d23`. | AV-DOC.2d is implemented and awaits publication and independent review. The [active continuation](../../../ai/tasks/active/TASK-SPARK-272-SESSION-20261202.md) tracks unfinished work. |

The [availability calculation guide](../../06-research-and-reference/SmartParking-Availability-Calculation-Guide.md) is a non-normative teaching reference derived from this architecture.

The Facility and Operations tests used controlled inputs. Before live activation, the original Operator assignment, genuine evidence, deployed trust, actual consumption, privacy and failure handling all require joint verification. Existing component registration alone does not establish a working chain.

## 21. Decision traceability and supersession

The historical sources below retain original approvals, rejected alternatives and checkpoint evidence. Section numbers refer to this document. A combined row preserves the individual decisions indicated in its disposition.

| Decision | Current disposition | Section | Historical source |
|---|---|---|---|
| AV-01 | One reusable Operations engine and scoped service authorities | 3, 5 | [v0.11 §2][v] |
| AV-02 | Explicit current, future point or interval purpose | 5 | [v0.11 §2][v] |
| AV-03 | Inclusive start of accepted protection, independent from commercial overlap | 8–10 | [v0.11 §2][v] |
| AV-04 | Rolling, exclusive horizon; actual location persists | 5, 7 | [v0.11 §2][v] |
| AV-05 | Independent dimensions and deduplication | 2, 6–9 | [v0.11 §2][v] |
| AV-06 | Exclusive CAR or MOTORCYCLE categories | 4, 14 | [v0.11 §2][v] |
| AV-07 | Named resources, backup exclusion, pools separately deferred | 6, 14 | [v0.11 §2][v] |
| AV-08 | Preserve specific-slot, plate, commercial claim and guarded admission invariants | 4, 8–9 | [Reservation authority][res] |
| AV-09 | One coherent result, separate measures and evidence | 5–8, 11 | [v0.11 §2][v] |
| AV-10, AV-10.1 / L04 | Effective authoritative policy, accepted terms, no guessed defaults | 5, 10 | [v0.11 §2][v] |
| AV-11, AV-11.1 / L01, AV-11.2 / L02, AV-11.3 / L03 | Bounded batched retrieval; distinct technical limits; local exhaustion and independent family completeness; broader prioritized scheduling deferred | 5, 11, 18 | [v0.11 §2][v] |
| AV-12, AV-13 | Request-local indexed facts; cross-request caching/performance changes separately gated by measurements | 5, 18 | [v0.11 §2][v] |
| AV-14, AV-15 | Selection, model binding and refresh; public aggregate and authorized history retain their contracts | 12, 14–16 | [v0.11 §2][v] |
| AV-16 | Scoped approval, evidence level, verification and publication discipline | 1, 19–20 | [v0.11 §2][v] |
| AV-17, AV-18, AV-19 | Independent lifecycle flags and finite tails; unpaid hold and zero-deposit semantics; accepted policy evidence recovery | 8–10 | [v0.11 §2][v] |
| AV-20, AV-21 | Ordinary protection headroom; signed R/U refinement and advisory gate. Earlier mandatory gate proposal withdrawn | 4, 7, 9 | [Earlier gate review][gate], [v0.11 §2][v] |
| AV-22 | Authorized private read and Facility composition, as amended below | 13–14 | [E2b §0][e2b], [v0.11 §3][v] |
| AV-23, AV-24, AV-25, AV-26 | Owner-local infrastructure facts; published Operations-local placement and departure; Operator discretion/actual observation; configuration authority distinct from physical clearance | 3–4, 9, 17–18 | [v0.11 §4][v] |
| AV-27, AV-28, AV-29 / AV-29.1 | Local uncertainty/certified minimum; projected Wp implemented; public quality and release-specific presentation | 7, 11–12 | [v0.11 §5][v] |
| AV-30, AV-30.1 | Committed invalidation and authorized refresh; bounded eager evaluation after reconciliation | 15, 17 | [v0.11 §6][v] |
| AV-31 | Within approved scope delete obsolete replacements, default to development-first cleanup, preserve working consumers, protect finance/concurrency, verify regressions, and obtain explicit plan/publication authority | 1, 18–20 | [v0.11 §6][v], [Coding Skill][coding] |
| E2B-D01, E2B-D02, E2B-D03 | One read per selected scope; dedicated signed service trust; original assigned-site Operator authorization and privacy | 3, 13 | [v0.11 §3][v] |
| E2B-D04, E2B-D05, E2B-D06 | Revision-bound structure; Option B original stay with Operations-only buffer; exclusive CAR first and separately proven motorcycle stock | 8, 13–14 | [v0.11 §3][v] |
| E2B-D07, E2B-D08, E2B-D09, E2B-D10 | Accept narrowed P01–P08; one independent visible occupation collection; visible-only calculation null; preserve independent facts during degradation | 11, 13–14 | [v0.11 §3.5][v] |
| E2B-D11, E2B-D12, E2B-D13, E2B-D14 | Retain bounded technical settings; observation-first .3a then .3b/.3c/.4; review revised contract before implementation; D14 timestamp/echo/delivery qualification superseded by D18 | 13, 19–20 | [v0.11 §3.5][v] |
| E2B-D15, E2B-D16, E2B-D17 | Visible observation in one evaluation; original JWT role/assignment without a new granular user permission; separate scoped service JWT and retained reservation-saga exception | 3, 13–14 | [v0.11 §3.5][v] |
| D18, D19, D20 | Private structural input-age only; preserve public .2a freshness/provenance/cursor and simplify upcoming producer; reuse genuine maintenance activation events | 12–14, 17 | [v0.11 §§3.5, 6][v] |
| E2C2-D01, E2C2-D02, E2C2-D03 | Six-field quality projection; independent delivery freshness/closure provenance; confirmed-count ranking, population digest and v3 cursor | 11–12 | [v0.11 §5][v] |
| E2C2-D04, E2C2-D05, E2C2-D06 | Retain candidate route/request; controlled feature delivery with separate demo/cutover; bounded public implementation inventory | 12, 14, 19 | [v0.11 §5][v] |
| E2C2-D07, E2C2-D08, E2C2-D09 | Accept transient advisory lag; structural membership/completeness evidence; preserve public checks without private delivery coordination. C01 limits public freshness correction, C02 qualifies minimum 56, C03 confines controlled work | 11–14, 17, 19 | [v0.11 §§5–6][v] |
| AV-E2c.1b C01, C02, C03, C04 | Scoped owner witnesses independent of truncated prefixes; point-only evidence cannot certify positive whole-stay B; query counts alone cannot establish cost; remove the old physical agreement veto with both replica-lag directions and off-stock coverage checked | 5, 8, 11, 19 | [v0.11 §7.4][v] |
| AV-E2b.3a C01, C02, C03, C04 | Independent visible population; actual/target observations and coverage; authorized IDs, cancellation and guarded regressions; one evaluation with bounded observation projection. Later A12–A15 supersede the earlier future-W result | 5, 13–14, 19 | [Completed execution ledger][session] |
| AV-E2b P01–P08 | Registered identity validation, independent degradation, shared occupation projection, reconciliation indicator only if needed, dedicated selected-route security, bounded cancellation, existing errors, exact reviewed change inventories respectively | 11, 13, 18–20 | [v0.11 §3.5][v] |
| AV30-D01, AV30-D02, AV30-D03 | Material committed fact triggers reconciliation/evaluation; after commit or processed no-op including no bookings; bounded affected current scope | 17 | [v0.11 §6][v] |
| AV30-D04, AV30-D05, AV30-D06 | Existing scoped invalidation; independent advisory failure preserves business effects; separate D08/integration qualification | 17, 20 | [v0.11 §6][v] |
| U01 revised, U02, U05; U03, U07; U04; U06 | Local uncertainty/minimum; public projection/English UI; owner-local facts; future-point signed W. Earlier blanket exact-only and categorical unknown future W are superseded | 3, 7, 11–15 | [E2b §§0.1–0.4][e2b] |
| O01–O05; T01/T02 | Operational authority/override and actual occupant protections as finally clarified in AV-23–26; security and bounded technical settings as finally implemented in the private spec | 4, 13, 17–18 | [v0.11 §§3–4, provenance][v] |
| Facility F-D01–F-D10 | Approved Facility package covering structural facts, monitoring, mapping, maintenance, category evidence and owner-local commits. F-D08 Option A preserves independent committed invalidation. The tracked Lead handoff cites the ten decisions collectively; its owner package retains the original per-ID decisions | 3, 14–15, 17, 20 | [Facility lead §§1–10][facility] |
| Facility F-A11, F-A12, F-A13, F-A14 | CP0-A independent work; 407-A1 bounded monitoring authorization; targeted document alignment; independent preparation only | 14, 20 | [Facility lead §8][facility] |
| Facility F-R01, F-R02, F-R03, F-R04, F-R05 | Remove certificates; use actual wire; deletion-first within an authorized inventory and D20; minimal durable events; role/site JWT authorization | 3, 13–14, 17–18 | [Facility lead §9][facility] |
| Owner M01, M02; PC01, PC02, PC03, PC04, PC05, PC06 | Retain MVP reader scope and independent Owner correction: persisted authority, permitted overrides, consistent validation, truthful presentation, accepted history, atomic rejection respectively | 10, 20 | [Owner handoff][owner] |
| A12, A13, A14, A15 | Bounded implementation authorized; controlled work accepted; isolated four-method qualification after independent source review; five objectives and publication closure accepted | 19 | [Completed execution ledger][session], [published evidence][published] |
| DOC-D01, DOC-D02, DOC-D03, DOC-D04, DOC-D05, DOC-D06, DOC-D07 | Canonical architecture; preserve historical evidence; scoped session closure; align existing sources; separate educational guide; documentation-only inventory; explicit checkpoint gates | 1, 19–21 | [Lead authorization recorded in session][session] |
| DOC-A01, DOC-A02, DOC-A03, DOC-A04, DOC-A05, DOC-A06 | Lead accepted the refined inventory and bounded documentation programme. A02 routes current architecture here, A03 defers the scoped session split, A05/A06 restrict execution to the authorized slice. The supplied authorization names A01/A04 collectively without separate decision text | 1, 20–21 | [Foundation checkpoint][session] |

Historical v0.7 annex and standalone original remain byte-preserved at their existing paths. The [decision-log index](../../05-project-management/decision-log/README.md) routes earlier versions by purpose. Use the [handoff index](../../05-project-management/handoffs/README.md) for owner-specific instructions, including [MVP dependencies](../../05-project-management/handoffs/2026-11-28-mvp-service-owner-handoff.md). A dated proposal, formerly open gate or earlier fixture limit cannot supersede a later explicit decision.

[v]: ../../05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md
[res]: ../../05-project-management/decision-log/SPARK-273-Architecture-Decisions-v0.8.md
[gate]: ../../05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md
[e2b]: ../../05-project-management/handoffs/SPARK-272-AV-E2b-facility-operations-consumption-contract.md
[facility]: ../../05-project-management/handoffs/SmartParking-Facility-Technical-Lead-Handoff-v1.0-20261201.md
[owner]: ../../05-project-management/handoffs/SPARK-272-owner-policy-consistency-handoff.md
[coding]: ../../07-skills/SmartPark-Coding-Skill-v1.0.md
[session]: ../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md
[published]: https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/76995626db85bb5d00a5adbafbadf7da45cf95d0
