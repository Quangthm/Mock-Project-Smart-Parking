# SPARK-402 — Reservation allocation and automatic recovery

**Version:** 1.1  
**Status:** Technical Lead approved architecture and MVP business direction; exact implementation package and activation remain gated.  
**Approval:** Lead confirmed AL-D06 B3 and the remaining consolidated decisions on 3 December 2026 (conversation). Later Lead direction on 3 December removes the dedicated facility-failure fine-waiver workflow from SPARK-402. v1.1 supersedes v1.0 for this task; unrelated approved exemptions and financial correction rules remain unchanged.  
**Task:** [SPARK-402](https://mangamanagement.atlassian.net/browse/SPARK-402) — Reservation Allocation Algorithm, Automatic Reallocation & Event-Driven Fulfillment.  
**Owner:** OperationsService backend. Technical Lead owns implementation approval, Git and manual acceptance.

## 1. Purpose, authority and baseline

Deliver the smallest functioning allocation and recovery workflow for the MVP demonstration: wrong parking into a protected/reserved bay, affected reservation recovery, early-arrival linkage, Owner maintenance/removal effects, checkout and relevant refresh/notification. This record consolidates the Lead's final corrections and supersedes conflicting earlier SPARK-402 proposals. It does not replace the canonical SPARK-272 read architecture or reopen unrelated SPARK-273 decisions.

The independently inspected historical `develop` baseline is `1ac464f673481237b4e76117d3bdb1bd15164939` (PR #126 merged, as recorded in the supplied continuation). This is **not** a claim that it remains current. The Lead will merge the latest SPARK-272 work into the allocation branch. The agent must inspect the resulting branch and current source before editing; do not merge on the Lead's behalf. Earlier PR #104 reservation foundation is historical evidence, not the latest implementation inventory.

Governing references (read current merged versions and later approved amendments):

- `docs/02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md` (canonical architecture; particularly §§4–11, 17–20).
- `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md` (AV-20/21, AV-23–26, AV-27–30.1 and later applicable amendments).
- `docs/05-project-management/decision-log/SPARK-273-Architecture-Decisions-v0.8.md` and later approved amendments.
- `docs/05-project-management/decision-log/2026-10-25-reservation-allocation-state-clarification.md` (RA-01/02; distinguish historical superseded retry schedule).
- `docs/05-project-management/decision-log/2026-11-05-reservation-first-slice.md` (D1–D4c; A/F/T and ordinary-before-backup).
- `docs/05-project-management/decision-log/2026-11-09-reservation-confirmation-and-arrival.md` (early usage, wrong-parking exemptions and booked minimum).
- `docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md`.
- `docs/05-project-management/decision-log/2026-11-28-mvp-decisions-amendment.md` (fine/appeal evidence and checkout cutoff).
- `docs/01-requirements/business-rules/04-reservations-allocation.md` (BR-RES-01/08), `02-facility-capacity.md`, `05-sessions-operations.md`, `06-pricing-payments.md`, `policy-catalogue.md`, relevant SRS/use cases and API designs.
- Current SPARK-272 and gate task records, Facility owner handoff, applicable AGENTS.md and SmartPark Coding Skill. The Lead's latest explicit approvals control conflicting earlier proposals.

## 2. Approved decisions and supersessions

| ID | Approved direction | Superseded or excluded |
|---|---|---|
| AL-D01 | Evaluate each applicable reservation at A. Create a genuine allocation row only when an actual replacement/reassignment is needed; the usable original named claim is sufficient. Preserve existing usable allocations. | Mandatory allocation row for every booking; artificial walk-in allocations. |
| AL-D02 | Ordinary resource selection: usable effective assignment, original slot where applicable, nearest applicable parent/same-zone then progressively broader hierarchy up to site; stable existing order/SlotId within scope; designated compatible backup only after ordinary candidates fail. | Coordinate distance, routing, coordinate retrieval for ranking, global matching. |
| AL-D03 | Mark a parking session for a wrong-parking fine when it parks in another vehicle's applicable active reserved/protected slot, regardless of walk-in or reservation linkage. Capture evidence before recovery. | Automatic fine merely for differing from own expected slot; fine from a future claim whose protection is not active yet. |
| AL-D04 (amended v1.1) | Remove the dedicated facility-failure fine-waiver path from MVP. Successful original-slot fulfillment or B3 adoption links the eligible session and resolves fulfillment; B3 releases the unused original claim. Preserve existing approved exemptions where already supported, and keep valid wrong-parking evidence independent of assignment changes. Do not add automatic cancellation-driven fine adjustment even if adoption fails. | v1.0 requirement to find an active same-site session, inspect the original slot and waive an earlier fine during facility-failure cancellation; new retrospective correction infrastructure. Existing unrelated exemptions/correction rules are not repealed. |
| AL-D05 | Arrival within an applicable valid reservation's original interval is reservation-linked; earlier entry is initially walk-in. At successful due fulfillment, link an existing eligible early-arrival session; otherwise leave it walk-in. | Early entry automatically linked to any future reservation; reservation coverage without successful early-session fulfillment. |
| AL-D06 (B3) | At due evaluation, adopt a verified own vehicle's actual compatible occupied slot, establish genuine occupied allocation/linkage and release its unused original commitment even when another future reservation protects that slot. Preserve the latter's independent entitlement and protection; recover it only when due (immediately if already within its allocation window). | B1 immediate premature reassignment of future claimant; B2 delay adoption until that claimant becomes due; coordinated swap requirement; global optimizer. Narrow occupied-fulfillment exception only, not overlapping new sales. |
| AL-D07 | Retain single-visit lifecycle: linked session checkout and verified departure complete reservation and release claim/allocation/physical occupancy. | Repeat entry, reservation retention after first departure, multi-visit settlement redesign, new end-of-stay scheduler for reentry. |
| AL-D08 | Bounded due attempts A/F/T, plus relevant committed capacity changes (including actual departure). Existing persistent Quartz/outbox. Preserve F refund eligibility and T cancellation rules. | Periodic retry, unconditional early recovery, indefinite adoption loop, polling, new worker/queue. |
| AL-D09 | Lead merges latest SPARK-272; reuse applicable existing private Facility information path (one bounded read per affected site evaluation where sufficient), canonical facts and local Operations guards. | Per-slot remote checks, duplicate availability engine, hierarchy replica, extra cross-service consistency handshakes. |
| AL-D10 | Functionality-first MVP, existing infrastructure and meaningful output effects; prioritize demo. | Driver-initiated switching/offer workflow, request-limit implementation, new exceptional failure infrastructure, unrelated cleanup. |
| AL-D11 | Accept movement limitation: checkout uses the last authoritative recorded location and applicable existing session/linkage/pricing facts. | Continuous movement monitoring, new IoT/writer redesign, per-slot movement-duration reconstruction, guessing unobserved movement. |

The Lead explicitly removed coordinate distance and Driver allocation-request changes from MVP, and withdrew repeat-entry support. These are not deferred implementation packages within this task. Do not delete unrelated existing production functionality merely because its name resembles a removed requirement; establish callers and replacement first.

## 3. Ownership and invariants

Operations owns reservation entitlement, effective claim, allocation, observed session location, local concurrency, recovery, applicable violation facts and canonical availability. Facility owns registered identity, topology, structural/maintenance eligibility, category and fixed backup. Facility commits authorized structural changes and required facts locally, without awaiting Operations approval; Operations reconciles asynchronously under D08. Payment owns price, financial execution and refund. Notification/audit owners consume existing durable facts. Frontend/3D consumes authoritative state.

Preserve four distinct identities:

- `ReservationRow.TargetSlotId`: originally reviewed resource, immutable historical preference.
- `ReservationRow.ActiveClaimSlotId`: effective entitlement resource/claim as represented in current model.
- `SlotAllocationRow.SlotId`: genuine operational assignment when a replacement is needed.
- `ParkingSessionRow.CurrentSlotId`: latest actually observed location, independent of entitlement/assignment.

Named CAR reservations only. No anonymous scoped bookings, new purchases during allocation, double payment, artificial actual location, physical displacement, duplicate active vehicle/session or double physical occupation. A physical observation can show an occupant on a bay protected for another driver; do not reject the fact merely because it reveals a commercial conflict. Authorized simulation must still preserve genuine physical safety, scope, registration, compatibility and exclusivity. Preserve accepted original stay `[S,E)` for structural eligibility and accepted commercial interval `[S,ClaimEndTime)` including buffer once. An elapsed forecast is not departure. Terminal reservation release does not itself clear physical occupation.

No hard-coded business defaults: use persisted applicable policy/accepted terms. Documented defaults: allocation lead 1h, facility-failure refund lead 15m, protection 4h, occupancy validity 4h, buffer 0m. Verify actual keys/units and accepted snapshots. Preserve ordinary priority (earlier start, then confirmation) and exceptional loss priority (physical arrival among affected claimants; genuine unresolved ties use existing Operator decision). Stable resource ordering is not permission to override business claimant priority.

## 4. One allocation workflow — six-part contract

Internal shape, illustrative only: `EvaluateAllocation(siteId, affectedSlotIds, reservationIds, targetSlotId?)`, using trusted tenant/category scope, authoritative trigger reason and existing event correlation as needed. For release events, Operations selects eligible reservation IDs locally. Do not require Facility to identify reservation owners. A nullable target is a candidate/observed resource, not authorization. Load authoritative identities and policies locally.

### WHEN — triggers and applicable work

| Trigger | Eligible work |
|---|---|
| Confirmation (paid/zero) | Stage existing A/F/T obligations as applicable; evaluate immediately if A already reached before T. |
| A = T − effective allocation lead | Evaluate confirmed reservation once, including matching active early-arrival visit if present. |
| Accepted actual parking/explicit picker | Mark protected-slot violation where applicable; recover affected independent reservations already due. Before A retain conflict and ordinary scheduled evaluation. |
| Committed Facility restriction/removal | Reconcile affected original stays/claims; recover due unfulfilled reservations; preserve not-yet-due entitlement and ordinary timing, subject to existing D08 invalidation/closure rules. Active actual occupants are not automatically moved or closed. |
| Verified departure / applicable release / restriction clearance | Select relevant unresolved due reservations at same tenant/site/category and retry. Do not allocate unaffected or not-yet-due claimants. |
| F = T − effective facility-failure refund lead | Reevaluate due unresolved fulfillment and earn applicable refund right if still unfulfilled. |
| T = booked start | Final applicable evaluation and unused facility-failure disposition if still unfulfilled. Do not confirm a new unpaid booking at T. |

### WHO — inputs and priority

Resolve reservation IDs, affected slots, optional candidate, current active session and applicable effective interval from trusted local scope and one bounded Facility resource read where sufficient. Select explicit affected claimants; departure may select unresolved due same-site/category candidates. Process ordinary priority and exceptional priority as documented; do not globally rearrange valid unrelated assignments.

### CHECKS — required facts

Confirm applicable live entitlement and timing; correct tenant/site/category and vehicle/session identity; independent physical facts; registered/structurally eligible candidate on original stay; commercial compatibility on accepted buffered interval; stable existing assignment; permitted backup only after ordinary alternatives fail. For ordinary assignment, candidate cannot be occupied by unrelated actual vehicle or conflict with an independent commitment. For verified own-vehicle occupied adoption, apply AL-D06 narrow exception (§6). Keep local transactional guards and fresh rechecks against competing writes. Missing/indeterminate evidence is neither proven vacancy nor proven facility failure; fail safely using existing error paths without a new resilience framework.

### FUNCTION — decision

1. Resolve due affected reservations and order them by applicable priority. Obtain bounded authoritative Facility hierarchy/slot evidence once per site evaluation where supported; no repeated owner round trips to prove cross-service consistency.
2. Reload fresh local facts under existing compatible guards. Apply relevant deadline/history rules and reject unpaid, terminal, stale/inapplicable work.
3. If an eligible early-arrival session already occupies its intended/effective slot, recognize own fulfillment and establish linkage without a redundant allocation row. If it occupies another compatible slot, evaluate the AL-D06 actual-adoption exception before ordinary preserve/search logic. Preserve wrong-parking evidence.
4. Otherwise preserve the usable current effective assignment (ordinary original claim sufficient without an allocation row). An unrelated occupant cannot fulfill it.
5. If unusable, try original where applicable, then ordinary hierarchy-ranked alternatives (immediate parent/same zone outward to site; stable order; no coordinates). Evaluate each over required interval, using shared canonical fact/predicate logic. Consider designated eligible backup only if ordinary alternatives exhausted. Recovery is not another sale or another quota unit; preserve independent claims.
6. If valid alternative exists, perform genuine replacement; if early session is actually at the adopted resource, link it. A vacant alternative assignment alone does not prove an already parked early session fulfills the reservation at that alternative; do not fabricate movement/linkage.
7. If no candidate, preserve unresolved entitlement/recovery and apply F/T when due. If technical uncertainty, do not fabricate permanent failure. No recurring work loop; next eligible event or boundary reuses this function.
8. Commit each compatible mutation with required existing local guards, history and existing outbox effects. Reevaluate subsequent claimants against updated local facts. Emit no duplicate effects for no-op/replay.

### RESULT — committed changes

| Outcome | Required mutation |
|---|---|
| Original usable / existing assignment usable | Preserve named claim; no redundant allocation row or change notification. Use current lifecycle semantics compatible with readers. |
| Ordinary replacement | Preserve original target; update effective assignment; create genuine finite replacement allocation; release/supersede prior active allocation if applicable; record reason/history. |
| Verified own occupation | Establish appropriate session/reservation linkage; original-correct placement needs no redundant allocation; different-slot adoption follows §6. |
| No usable candidate | Keep unresolved applicable entitlement; no fake allocation or invented physical release. |
| Facility-failure closure | Existing terminal outcome/reason, unused claim/allocation release, applicable refund obligation. No fine-management side effect (§7). Preserve independent actual session/occupant. |
| Technical failure/no-op | Existing safe error/no-op handling; no false successful assignment or financial disposition. |

### OUTPUT EVENT — downstream behavior

Use existing committed facts/outbox paths for material allocation/reassignment/cancellation outcomes: app notification and email to appropriate Driver, audit, affected availability refresh and scoped SignalR invalidation for Facility/3D/frontend reread; applicable Payment disposition. Reuse existing channels; inspect actual registrations and producers rather than assuming delivery. Under AV-30.1, applicable post-reconciliation bounded current site/category evaluation once after committed change or successful relevant no-op, outside write locks; refresh failures do not undo or replay business mutation. AV-30.1 and D08 integration remain coordinated with their owner gates; do not claim activation merely from source. No notification on every failed attempt or duplicate event. No new worker, cache, queue, event framework or independent availability counter.

## 5. Canonical availability and occupied protected slots

Keep G, signed W = G − R − U, Wp, B and exact/minimum/unknown/inapplicable semantics unchanged. W is advisory (warning and applicable acknowledgement/authorized override in target interaction), not mandatory gate rejection or assignment guarantee. R is an additional accommodation obligation on an independently occupied protected effective resource, not a named spare; U is independent admitted demand. Correlate verified fulfillment and actual occupancy without double counting. B is ordinary whole-stay bookability including applicable quota, not a replacement decision for existing entitlement. Reuse relevant canonical facts and named interval predicates, not a positive aggregate result as a commit certificate.

Counterexample: at 11:00 A1 is occupied by unrelated X and protected for B [12:00,17:00); A2 is generally available now but has C [16:00,18:00), protection beginning 12:00. With complete facts and no other resources/U, G=1,R=1,U=0,W=0, yet A2 is not a whole-stay replacement. Keep advisory W, preserve C, try valid backup if present, otherwise leave B unresolved until relevant changes or F/T. Do not remove R merely because no feasible replacement exists or forcibly move an unaffected booking. No matching solver or revised W formula.

## 6. AL-D06 B3 — own-vehicle adoption with deferred affected recovery

This is the expressly approved exception to ordinary candidate conflict checks. It reconciles **already observed physical occupation** and existing entitlement, not a second advance purchase or authorization to physically displace anyone.

Example: R1/A originally A1 [12:00,14:00), A=11:00. R2/B originally A2 [12:30,15:00), A=11:30. Vehicle A enters at 10:00 as walk-in and actually parks at A2, protected for R2.

- 10:00: record actual A2; mark applicable fine for violating R2 protection. Keep R1 original commitment until due evaluation.
- 11:00: verify active same-site vehicle/session identity and actual A2; adopt A2 for R1 through genuine occupied allocation and reservation linkage, releasing unused A1 claim (only if other independent constraints permit its availability). Preserve R2 independent future reservation and protection on A2. Preserve fine evidence. R1 is fulfilled, not awaiting facility-failure cancellation based on A1; no cancellation-driven waiver is needed. Do **not** immediately move B before its ordinary A.
- If A checks out and actually departs before 11:30, linked R1 completes, its occupied allocation/claim and actual occupation end; R2 can retain A2 without redundant allocation row.
- If A remains at 11:30, R2 is now due; run the same ordinary recovery function. A1 may be selected if fully eligible for R2's interval; else alternatives, then backup, then unresolved F/T. If another affected reservation is already due at adoption, it can be evaluated promptly; otherwise wait for its A.

Representation gate: inspect actual reservation/claim overlap rules, allocation exclusion constraint, physical writer, lifecycle readers and SPARK-272 fact correlation on merged source. A genuine occupied allocation plus another independently protected future reservation may coexist; it must not be encoded as two ordinary incompatible newly sellable advance commitments, double physical occupation, or silently erased R2. Ensure the original unused claim is released, R1 linkage/pricing remains valid, and R2 remains an independently recoverable obligation. Do not blindly update `ActiveClaimSlotId` in a way that breaks normal claim invariants or remove general overlap guards. Choose the smallest existing-model representation that achieves B3. If no such representation fits current schema or canonical predicates, report exact blocker and narrow correction for approval; do not silently revert to B1/B2, introduce speculative schema or claim success. This is a required source-level check, not a reopened business decision.

## 7. Fine, session linkage, checkout and deadlines

Wrong parking applies to the actual observation into another vehicle's active protected/reserved bay, including walk-ins; do not infer violation from a future unprotected claim, mismatched slot ID alone, forecast or mere entry. Preserve observation, conflicting entitlement and applicable authorization evidence using existing mechanisms or the minimum necessary existing-model extension. Duplicate observation does not duplicate a fine. Keep existing authorized-relocation and unusable-assignment exemptions where already supported; do not expand exemption automation. Under amended AL-D04, do not implement a facility-failure-driven session lookup, original-slot recheck for a fine exemption, fine correlation or automatic waiver. Successful own-slot fulfillment or B3 adoption resolves fulfillment; in B3 the original commitment is released, so no later cancellation of that original claim is necessary for the adopted reservation. If adoption cannot succeed, normal unresolved entitlement and F/T processing still applies, but does not mutate session fines in this task. Preserve unrelated fines/history and existing correction/appeal functionality. Do not remove a valid fine just because successful actual-slot adoption or later movement changed the assignment.

A fine marker is not an invented monetary amount. The policy catalogue leaves WRONG_PARKING_FEE numerical default/formula/bounds open; use an existing approved configured value if independently established, otherwise report amount/issuance integration as a narrow demo decision. No arbitrary constant or unapproved automatic punishment. Respect November 28 authoritative issuance and checkout cutoff requirements. Pass coverage does not waive a separately valid fine.

Arrival within applicable valid original `[S,E)` interval: reservation-linked entry (no automatic actual slot). Early arrival before S: walk-in initially. At A, successful own-vehicle fulfillment links the same eligible open session (not a second visit); failed evaluation leaves it unlinked, with bounded relevant retries and F/T. Verify no reassignment of an already finalized checkout obligation. If checkout occurs while unlinked, use existing ordinary session pricing and applicable fine, no reservation-covered benefit or reservation remainder in that session; unused reservation's financial outcome remains separate. If linked, use existing reserved settlement (applicable booked charge/coverage, extras, collected-money credit once, applicable fine). No multi-session settlement or new pricing engine. Current demo checkout-then-confirm records actual departure: hook that existing completion path, not payment alone or an invented separate demo exit process.

Retain `CompleteParking` on linked actual departure; release occupancy and applicable claim/allocation; no repeat-entry entitlement. Later genuine check-in after completion uses ordinary applicable admission. Last recorded actual slot at checkout is authoritative; if A moves A2→A1 near/end/after stay and a later accepted observation exists, use A1 and existing linked entitlement/timing. Current MVP may not capture the move; no extra movement writer, reconstruction or monitoring. Do not erase valid earlier fine solely from last slot.

A = T − resolved allocation lead; F = T − resolved `FACILITY_FAILURE_REFUND_LEAD_TIME`; T = reservation start. Use existing one-shot Quartz mechanism, not new business scans. A attempt, relevant committed changes, F attempt/earn right, T final applicable decision. At F an unused confirmed booking lacking usable fulfillment earns applicable full refund right; first confirmation/loss after F before T attempts recovery then earns if unresolved. Earned right survives later recovery until accepted actual PARKING or unused closure; gate arrival alone does not end it. T cancels still-unfulfilled unused confirmed/allocated reservations, releases unused claims, records applicable refund intent/notification, without a new fine-management side effect; usable or genuinely fulfilled bookings survive under existing no-show rules. No automatic F cancellation, no T−5 milestone, no duplicate/refund invented for zero collected. Preserve necessary evidence and established deadline ordering, using existing mechanisms; missing historical evidence is not backdated success. Extra service-outage/lost-response reconciliation infrastructure deferred.

## 8. Implementation boundaries and minimum packages

AV-24 full physical-writer replacement remains paused. Current Facility lease/claim/release path may block wrong-parking simulation; inspect exact local commercial and remote marker guards. A narrow change to allow authorized actual wrong-slot observation is necessary if current demo cannot record it, while preserving physical exclusivity and identity; approval of exact touched paths required. Do not revive full writer replacement or add extra cross-service consistency checks. D08 Owner local committed restrictions/removal and targeted recovery only; use genuine existing producer if available. If required producer/contract is absent, report specific dependency/minimal change and coordinate owner; do not fabricate event delivery. Preserve active actual occupants under AV-26. No direct cross-service DB or topology replica.

Suggested three packages (agent may combine inseparable changes):

1. **Core and due evaluation:** existing read path, canonical facts, deterministic hierarchy/backup selection, optional genuine allocation rows, local transaction and initial A/late confirmation hooks; B3 representation proof before adoption implementation.
2. **Demo integration:** existing picker/scan and reservation-entry path, early linkage, generalized fine evidence, checkout-confirmed departure and targeted recovery, maintenance/removal facts. Keep normal single-visit completion. No full AV-24 or D08 rebuild.
3. **Boundaries and output:** F/T disposition and applicable refund (no fine-waiver integration), existing app/email/audit/SignalR/availability hooks, focused tests and manual demo handoff. Exact live activation follows owner gates.

First action read-only source audit and concise exact file plan, then Lead approval for actual edits. One named type per C# file, existing CQRS/MediatR/EF conventions, local guards and no automatic Git actions. No new background workers, polling, scheduler framework, Redis/distributed locks, consistency protocol, new schema/infrastructure by default. Prefer reuse and removal of truly superseded active paths following caller audit. Do not implement obsolete driver switching, anonymous or motorcycle reservations, coordinate distance, repeat entry, global optimizer, retrospective movement or fine correction, dedicated cancellation-driven fine waiver, new refund provider execution, or unrelated features.

## 9. Minimum acceptance matrix

| ID | Fixture | Expected outcome |
|---|---|---|
| T01 | Paid and zero-deposit confirmation before/after A | One durable initial evaluation obligation or immediate due evaluation; unpaid/terminal excluded. |
| T02 | Original usable, no allocation row | Valid reservation, no redundant row; check-in/scan/read consumers work. |
| T03 | Unrelated occupant, alternatives across parent scopes | First compatible ordinary hierarchy-ranked candidate; no coordinates. |
| T04 | Ordinary exhausted | Eligible backup last; no backup means unresolved. |
| T05 | Two due reservations compete | Documented priority; no duplicate claim, preserve unaffected assignment. |
| T06 | W=0 but A2 has future overlapping independent commitment | No ordinary incompatible replacement; W stays advisory and unchanged. |
| T07 | Walk-in or reserved actual parking in another protected/reserved slot | Actual location accepted under physical safeguards; fine marked, due affected recovery; no future-unprotected false fine. |
| T08 | Early arrival at own original slot | Initially unlinked; due own fulfillment links same session without redundant replacement row. |
| T09 | B3 actual A2 adoption while B not due | Release unused A1, link A, preserve B protection and valid fine evidence; no premature B reassignment, no double physical occupation or new sale; no facility-failure cancellation/waiver for fulfilled R1 based on old A1. |
| T10 | A departs before B's A | Complete R1; B keeps A2 when due. |
| T11 | A remains at B's A | Same recovery function; A1 selected only if compatible, else other ordinary/backup/failure. |
| T12 | Original still occupied, adoption unavailable and no fulfillment at T | Existing facility-failure cancellation/refund eligibility and unused commitment release; no new fine lookup, waiver or financial correction side effect. Any unlinked session uses ordinary checkout with applicable fine under existing rules. |
| T13 | Existing authorized relocation/unusable assignment exemption where supported; duplicate scan | Preserve existing exemption behavior and evidence; no duplicate fine or new exemption automation. |
| T14 | F unsuccessful, later recovery before T | Earned right preserved; no automatic cancellation at F. |
| T15 | Demo checkout-confirm records departure | Linked reservation completes, real occupation/claim released, relevant due recovery once. No repeat entry. |
| T16 | Facility delete/maintenance affects due reservation | Targeted recovery; not-yet-due booking not indiscriminately reallocated; actual occupant preserved. |
| T17 | A2→A1 movement edge | Use last recorded facts and applicable linkage; no new movement tracking or guessed history. |
| T18 | Concurrent ordinary admission/reallocation, repeated event | Existing guard invariants and atomic mutations; no duplicate effects. |
| T19 | Material assignment/failure | Existing app/email/audit and scoped refresh paths; downstream failure does not undo commit. |
| T20 | Pricing branch | Unlinked walk-in ordinary charges only plus applicable fine; linked existing reserved pricing, coverage and credit once. |

Verify focused domain/Application/HTTP tests first, actual PostgreSQL/broker/installed-service evidence only under approved isolated gates. Record executed/pass/fail/skip accurately; do not equate mocks or event declarations with live integration. User owns manual demo and final acceptance.

## 10. Evidence level and outstanding implementation gates

Previously independently inspected at `1ac464f...`: `CheckInReservationCommandHandler` does not require allocation row; `ScanParkingSessionCommandHandler` honors request.SlotId and conditionally associates matching allocation; `GateSlotOccupancy` still uses Operations physical check and Facility lease with reserved-slot guard; `ReservationRow.CompleteParking` clears ActiveClaimSlotId and completes; ordinary/simulated paid departure call completion; `GateDeparture` releases visit allocations; existing checkout handlers distinguish reservation versus unlinked session. These are historical source findings, not verification after the upcoming merge. No tests or runtime integration executed during architecture consolidation.

Open technical gates: actual merged branch and reusable Facility contract fields (hierarchy, eligibility, ordinary and backup); B3 representation against current claim/constraint/evaluator behavior; narrow physical picker/scan acceptance of protected occupancy; exact fine marker/issuance and approved amount; existing notification, audit, D08 and AV-30.1 real producers/consumers. These are source/implementation/activation checks, not authority to reopen approved business behavior. If a material blocker remains, bring the smallest concrete decision to the Lead; continue independently approved core where safe. No repository/Jira mutation is implied by this document.
