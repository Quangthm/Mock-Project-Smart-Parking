# SPARK-244 / SPARK-272 — Facility and 3D architecture alignment handoff

## Facility handoff · 1 December 2026

**First response requested.** Which CAR bays can Facility prove belong to each site, how complete is that membership, and for what period is eligibility valid? Operations needs this 407-A2 evidence before the owners finalize .2b. PR #122 merged into develop at `27053eab`. PR #105 closed unmerged on 1 December at `2df801ae`. The review below records the findings of 29 November. The 4 December demo publishes exact counts only. [Architecture v0.10, §§1–9](../decision-log/SPARK-272-Architecture-Decisions-v0.10.md) · [30 November AV-E2b amendment, §0](SPARK-272-AV-E2b-facility-operations-consumption-contract.md) · [PR #105 status](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/105)

### 407-A2 · Structural evidence for public search

Facility verifies registered infrastructure, each ID’s tenant and site, exclusive vehicle category, hierarchy, eligibility, maintenance and emergency restrictions, administrative retirement, fixed backup status and publication version. Operations owns admitted vehicle records, parking sessions, actual locations, moves and departures, reservations, allocations, commercial commitments and G/W/B calculations. A parked vehicle can therefore occupy a backup bay, a newly restricted bay or a bay removed from the catalogue.

Keep the **Operations → Facility** direction, `POST /internal/discovery/v1/slot-candidates:read`, the Operations JWT with `discovery:slot-candidates:read`, site/configuration pairs, CAR, `at` and the paired UTC `startAt/endAt`. Retain the `data{asOf,at,startAt,endAt,items}` envelope. Both owners should reconcile this response shape with their sources before requesting implementation approval.

| Per-site field | Evidence required |
|---|---|
| `siteId`, `tenantId`, `configurationVersion` | Match the effective publication and actual tenant and site. Check for duplicate IDs, incorrect site or tenant assignments and publication changes. |
| `registeredMembershipComplete` | Use `true` when the list covers every registered **CAR-only** ID at the site, including restricted and backup bays. A complete list can be empty or contain bays with unknown eligibility. With `false`, each returned ID still requires independent evidence. |
| `eligibilityValidFrom`, `eligibilityValidUntil` | For current reads, derive a half-open interval from the structural observation and known change boundaries. Two nulls mean there is no usable certificate. The interval must cover both database evaluation and the time the current result is served. For interval reads, both fields are null and eligibility applies throughout `[S,E)`. |
| `slots[{slotId,eligible,fixedBackup}]` | Verify each ID’s scope and exclusive CAR category. Both Boolean fields must be present and may be null when unknown. Bays with `eligible=false` or `fixedBackup=true` remain registered members. Distinguish explicit null, a missing field and false. |

All site and slot fields must appear on the wire. A missing validity boundary, only one non-null boundary, or an empty or reversed interval is a contract error. For current reads, use the earliest relevant change boundary that existing data can prove. Return two nulls if evidence is insufficient. For interval reads, Operations records completeness for the requested stay. That certificate cannot establish completeness at a separate instant. A subset may support a minimum or leave availability unknown, depending on independent Operations evidence, including obligations outside the ordinary bay list.

For example, if 50 CAR IDs are verified and one has unknown eligibility, return all 50 with the completeness flag set and null eligibility for that bay. For a trustworthy subset, set the flag to false and return only proven rows. Operations evaluates this evidence once alongside its sessions, obligations and quota. A truncated list, conflicting IDs or mixed CAR/motorcycle declarations cannot establish a valid subset. Remove `physicalState`, per-bay update age, occupied-set matching and the occupancy watermark from the target contract. Facility camera feeds, model colors and caches cannot establish availability counts.

Retain 1–100 sites per request, the 32 KiB request limit and the batch limit of 2,048 bays **examined**, including incompatible bays. The 2,049th row fails the whole batch. Preserve catalogue and scope errors and the deadline. Measure the largest JSON response for the new shape against the Operations client’s **512 KiB** limit. A truncated prefix grants no capacity. The validity interval describes known events at the snapshot. Facility may commit a new change immediately afterward. Avoid repeated queries or a new mechanism to discover every time boundary.

**404A dependency.** `DiscoverySlotCandidateReader` currently maps unknown eligibility to `Complete=false`. `SlotEligibilitySql.Decision` is shared with `ReservationSlotReader`, and the current CAR compatibility check can accept mixed-category rows. Reconcile category declarations, ancestors, backup, maintenance windows, emergency restrictions and independent administrative state. Demonstrate selected-slot and discovery results before removing physical-state overrides and restoration in 404A. Maintenance starting at 11:00 permits a [09:00,11:00) stay. A 10:59 start overlaps it. Operations applies the commercial buffer to 11:15 exactly once. [Facility reader](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoverySlotCandidateReader.cs) · [Shared predicate](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/SlotEligibilitySql.cs) · [Selected-slot reader](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationSlotReader.cs)

### SPARK-403 / D08 / SPARK-409 · From infrastructure changes to view refresh

1. Facility authorizes the change and commits it, its audit record and a durable fact in one local transaction. Publish the fact after commit through the existing broker/outbox, including future-effective schedules. Identify the change, tenant/site, revision/order, IDs actually affected (including removed or moved members), effective times, corrections and cancellations. The Facility operation completes at local commit without waiting for an Operations ACK.
2. Operations handles duplicate facts by the same identity, reconciles entitlements and obligations under its guard, and commits the result or records a successfully processed business no-op. It then recalculates **current** availability once for each whole affected, supported site/category, using the canonical reader and sufficiently fresh structural evidence. Perform necessary owner reads outside write locks and transactions. Adding a bay triggers this step even when there are no reservations.
3. Operations sends a scoped refresh hint through the supported SignalR path. For example, W was 40 and a new restriction blocks five empty ordinary bays. The browser may still receive 40. With all other evidence unchanged, canonical evaluation after reconciliation yields W=35, then the authorized view reads again. Do not subtract the event delta to derive 35. Preserve actual parking sessions. Neither physical clearance nor Payment completion is a prerequisite.
4. If advisory evaluation fails, preserve the reconciliation commit, record the degradation and emit a hint where possible. Never repeat cancellation, revocation or refund effects. The mandatory fact is independent of the optional UI hint. Under F-D08 Option A, retain the existing Facility hint path for actual callers. Replace the round-trip relay for Operations-origin changes only after demonstrating equivalent behavior. D08/AV-30.1 requires a separate plan for commit/ack, duplicate processing and delivery. Do not introduce a worker, polling, distributed lock, precomputed results store or full-result push.

### AV-22 · Operator view and 3D model

In the **Facility → Operations** direction, the proposed private route is `POST /internal/discovery/v1/resource-availability:read`. Facility checks the Operator’s site authorization, obtains registered structural evidence and model/mapping, then makes **one** bounded read for the selected site, category and time. Join by real SlotId and matching revision. The floor/zone display set is independent of the whole-site calculation set. Keep actual occupancy, protection, restrictions, backup and forecast overlays distinct. If revisions differ or Operations fails, retain authorized geometry and show unknown data. Public aggregates require no Operator asset or mapping. AV-22 transport, permissions, integration and activation require separate approval.

### Scope and response to the Technical Lead

Review 407-A2, reconcile 404A and prepare input/output examples now. Under F-D01–F-D10, revalidate the baseline of each package. Isolate independent fixes 394/395 and take 399 only if evidence supports it. Keep 403 (fact), 406 (time boundaries), 405 (owner-local commit), 407-A1/A3 (authorization/model), 404B (legacy occupancy retirement), 407-B/C and 409 at their assigned checkpoints. Package 408/motorcycle, future-point W, AV-24 and Payment have separate owners or gates. Implement a package only under its own Lead authorization.

**Please return** the SHA and branch, file paths and symbols, and a JSON example for each case: complete membership (including empty), one unknown bay, a proven subset, incorrect scope and overflow. Identify the sources for CAR exclusivity, completeness and backup, how both validity boundaries are derived, and the selected-slot result at the maintenance boundary. Include the measured maximum response size or mark it unmeasured. For 403/409, identify the publisher/outbox, fact scope, commit/ack, consumer, broadcaster, authorized group and actual FE callback. Identify missing paths, planned checks, executed results and work awaiting Lead approval. Cross-service acceptance requires results from the real producer and Operations consumer.

---

## Review record · 29 November 2026

**Date:** 29 November 2026  
**From:** SmartParking technical lead — Operations / reservation / allocation / availability owner  
**To:** FacilityService and 3D operational projection owner  
**Status:** Changes requested on PR #105; cross-service integration design pending AV-E2  
**Purpose:** Align the Facility and 3D work with the approved shared availability architecture, resolve high-risk discrepancies, and agree on the ownership boundary before merging or extending the affected implementations.

This is an architecture review and coordination handoff, not a blanket instruction to rewrite FacilityService, implement Operations features, or remove functioning integration mechanisms. The proposed corrections require a source-backed plan and lead approval where they change business rules, shared contracts, schemas or infrastructure. Useful independent fixes should be retained.

## 1. Review baseline and decision authority

| Item | Reference / status |
|---|---|
| Repository | [Quangthm/Mock-Project-Smart-Parking](https://github.com/Quangthm/Mock-Project-Smart-Parking) |
| Approved architecture | `SPARK-272-Architecture-Decisions-v0.6.md`, 29 November 2026, AV-01–AV-20; sections 1–6 supersede historical appendices where amended |
| Operations branch | `feature/SPARK-272-driver-view-parking-information-and-availability` |
| Last independently inspected AV-E1 baseline recorded in v0.6 | `11c5882d9485c82e3175875acc643c34126ea140` (not an assertion of today's branch tip) |
| Facility/3D proposed direction | [PR #105 — SPARK-244](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/105), `feat/SPARK-244-realtime-monitoring` → `develop` |
| Reviewed PR head | `2df801ae27601e48bd2fc20aa87bd40237d49af0` |
| PR base SHA returned by GitHub | `cbcd29d8a94c6eef748ba321a6e96d313d151309` |
| PR status rechecked for this handoff | Open, not merged; same reviewed HEAD; 23 commits, 154 changed files |
| Related work | [SPARK-272](https://mangamanagement.atlassian.net/browse/SPARK-272), [SPARK-273](https://mangamanagement.atlassian.net/browse/SPARK-273), [SPARK-244](https://mangamanagement.atlassian.net/browse/SPARK-244), [SPARK-238](https://mangamanagement.atlassian.net/browse/SPARK-238), [SPARK-276](https://mangamanagement.atlassian.net/browse/SPARK-276), [SPARK-402](https://mangamanagement.atlassian.net/browse/SPARK-402) |

The approved lead decisions in v0.6 govern the target architecture; PR #105 is the proposed implementation direction under review, not a superseding architecture decision. The applicable SPARK-273 reservation and maintenance decisions remain binding. If the existing SRS or API design contains older conflicting text, identify it for explicit amendment rather than silently choosing a different rule. In particular, AV-20 amends earlier general availability count assumptions, without removing distinct physical-resource accounting.

### 1.1 Current SPARK-272 status and pending handoff

| Checkpoint | Status / owner |
|---|---|
| Original discovery and Enhancements A–C | Completed |
| AV-A, AV-B and both corrections, AV-C | Accepted, including the isolated PostgreSQL gate recorded in v0.6 |
| AV-E1 | Accepted public CAR discovery integration; shared evaluator and batched reader in use at the recorded baseline |
| AV-20 / proposed AV-E1a | Approved walk-in headroom rule; implementation and focused verification pending in v0.6. Operations lead owns this work. |
| AV-D1 | Investigation accepted, Case B; production named motorcycle support blocked on complete Facility evidence |
| AV-D2 | Blocked on authoritative, independently countable pooled stock and occupancy evidence |
| **AV-E2** | **I am preparing the resource-level availability consumption design for Facility and frontend. I will provide the separate contract/handoff when ready, after the prerequisite AV-20 semantics are established. Do not invent its endpoint, DTO, refresh contract or integration behavior in PR #105.** |
| Gate headroom enforcement | Separate Operations-led source-backed integration review; not yet established as shipped |
| AV-F | Final verification and handoffs pending; live integration, installed MVP, browser/3D and manual acceptance remain outstanding |

The accepted AV-E1 HTTP fixture used real Operations PostgreSQL with synthetic Facility and Payment replies: 57 eligible CAR bays became 56 when one empty bay entered its accepted protection window; an earlier non-overlapping stay and zero-buffer adjacency remained compatible. This establishes the recorded calculation behavior, not full deployed cross-service acceptance. AV-20 has not been runtime-verified in the supplied baseline.

## 2. Ownership boundary — who is responsible for what

| Responsibility | Accountable owner | Integration expectation |
|---|---|---|
| Reservation quote, hold, entitlement and lifecycle; accepted terms and commitment intervals | **Operations lead** | Facility supplies eligibility facts; does not create competing reservation claims or transitions |
| Allocation/reallocation decisions and scheduling, effective assignment and fulfillment correlation | **Operations lead** (including SPARK-402) | Facility provides eligible candidates and affected resource identities; maps reported assignments, never independently chooses replacements |
| Parking sessions, gate business workflow, actual scanned-location correlation and departure lifecycle | **Operations lead** | Facility owns physical slot management and existing physical claim/release enforcement; preserve the agreed cross-service workflow |
| Effective protection, occupancy validity, buffer, reservation quota and related policies | **Operations lead** | Facility/3D does not reinterpret policy values, infer fulfillment or calculate protection |
| Current/future/whole-stay availability engine, resource facts and aggregate reporting | **Operations lead** (SPARK-272) | Facility consumes the approved resource results; no second calculator |
| Site, floor, zone, slot identity and hierarchy; publication, model configuration, compatibility, fixed backup designations, configured pools | **Facility owner** | Provide trustworthy, scoped and complete authoritative inventory facts |
| Physical slot-state authority, physical exclusivity, structure and local site/slot management | **Facility owner** | Keep actual observations and permanent state separate from temporary restrictions and projections; coordinate with Operations session facts |
| Maintenance and emergency restrictions: scope, effective interval, owner facts and local physical safety | **Facility owner** | Coordinate planned changes and publish committed facts via approved contracts; Operations owns reservation consequences |
| Mapping backend resource IDs/states to actual 3D model objects, Facility layout and operational visual projection | **Facility/3D owner** | Consume Operations-calculated facts per pending AV-E2; retain Facility structural and physical display facts |
| UI selectors, transport, legend, labels, rendering, reconnect/refresh | **Frontend owner**, coordinated with Facility/3D owner | Render purpose-specific authoritative results; never derive business availability from colors or client time |
| Tariffs, orders, collections and financial settlement/refunds | **Payment owner** | Operations coordinates entitlement consequences through approved workflows; Facility never authorizes monetary outcomes |
| Cross-service contract, schema, new infrastructure and business-rule decisions | **Technical lead approval; affected owners jointly review** | No unilateral changes to the other owner's business responsibilities |

A distinction that matters: **Facility's authority over physical slot state does not make Facility the authority over reservation-aware availability.** Similarly, Operations' ownership of availability does not permit it to directly read or mutate Facility-owned database tables. The existing physical synchronization and scan/claim/release responsibilities must be preserved until their callers and invariants are understood.

## 3. Binding target behavior for the 3D/Facility integration

### 3.1 One calculation engine; different purposes, not different rules

```mermaid
flowchart TD
    F[Facility: inventory, compatibility, physical evidence, restrictions, fixed backup, pools]
    O[Operations: reservations, holds, sessions, allocations, policies, quotas]
    F --> E[Operations shared ReservationAvailability engine]
    O --> E
    E --> A[Aggregate search results: current headroom or interval bookable count]
    E --> R[Resource-level calculated facts: AV-E2 consumption contract pending]
    R --> M[Facility / 3D: map results to registered model objects]
    A --> U[Frontend / chatbot: consume reported aggregate]
    M --> V[Frontend: render authorized visual state]
    F --> M
```

The diagram is a responsibility/data-flow model, not a required new endpoint or synchronous dependency topology. AV-E2 will establish the actual consumer and boundary.

The engine uses bounded authoritative fact reads, a request-scoped indexed snapshot, one consistent Operations evaluation time, and independent owner observation times. It calculates on demand and discards derived state. There is no approved cross-request availability cache, persistent availability timeline, materialized count table, scheduled availability recalculation or duplicate protection worker (AV-01, AV-11–14).

| Purpose | Required semantics |
|---|---|
| Distinct current resource availability (G) | Actual occupancy, effective claims and protection, allocation, fixed backup and eligibility; count each physical identity once; no advance-booking quota |
| Current public walk-in headroom (W) | AV-20 aggregate safeguard; may be lower than G; no fixed-backup offset |
| Future-point resource state | Forecast from authoritative `evaluatedAt` and effective occupancy horizon; retain actual observation separately; future headroom contract not approved |
| Whole-stay bookability | Same eligible named resource compatible throughout the half-open buffered stay; apply applicable quota; do not reject solely for advance protection or current W |
| Guarded booking/late reacquisition | Operations-local guarded evidence and existing SPARK-273 entitlement and payment invariants |
| Actual physical safety / walk-in admission | Actual evidence and existing physical safeguards; gate use of AV-20 needs separate review; neither discovery nor forecast authorizes entry |

### 3.2 Independent state dimensions (AV-03–05, AV-08–10, AV-17–19)

Keep physical observation, projected occupancy, reservation/protection overlay, effective commitment, live unpaid hold, allocation, fixed backup, Facility restrictions/eligibility and evidence quality distinct. A visual mapping may combine them for presentation but must not destroy the underlying distinctions.

- `OCCUPIED + PROTECTED` is valid: an unrelated vehicle may occupy the bay assigned to a later protected entitlement. No displacement, implied fulfillment or fabricated departure.
- `AVAILABLE + PROTECTED` is physically empty, but unavailable for ordinary use while protection applies. The documented default protection duration is four hours, but Operations resolves accepted evidence; it is not a hardcoded frontend/Facility rule.
- A legitimate earlier non-overlapping booking can remain compatible despite protection. A zero-buffer interval ending at the next booking's start is adjacent, not overlapping. Other occupancy, eligibility and commercial constraints still apply.
- A quote creates no commitment. A live positive unpaid hold affects conflicting commercial stays, not confirmed advance protection; at its authoritative deadline H its ordinary effect ends. Confirmed zero-deposit entitlement is not contingent on receipt linkage.
- The rolling occupancy forecast is anchored to Operations evaluation time, not entry time, client time or selected future target. Forecast expiry never releases actual occupancy or closes a session.
- Requested, effective allocated and actual scanned locations are different facts. A reservation check-in is not a physical slot assignment; wrong parking must remain visible. Finite allocation tails and proven reassignment retain their own semantics.
- Missing or contradictory evidence remains unknown/reconciliation-required where material; null overlay does not mean proven unreserved. Do not silently paint an unknown bay green.

### 3.3 AV-20 — critical amendment to the earlier review

The previous union-count model remains correct for **distinct resource accounting**, but no longer defines the intended current public walk-in count by itself. This amendment is explicitly approved in v0.6 §2, AV-20.

At 07:00, consider five eligible ordinary CAR bays, with a confirmed reservation B on S1 from 10:15 to 12:15 and accepted four-hour protection (starts 06:15). No other constraints apply.

| Facts | Distinct available G | Extra headroom deduction R | Public current W |
|---|---:|---:|---:|
| S1 empty and protected | 4 | 0 | 4 |
| S1 occupied by unrelated A; B remains unfulfilled | 4 | 1 | 3 |
| A actually departs, B remains protected | 4 | 0 | 4 |
| B protection released, A remains in S1 | 4 | 0 | 4 |
| No protection and no occupancy | 5 | 0 | 5 |

In the simple complete named-resource example, `W = max(0, G - R)`. The extra deduction is aggregate headroom, not another occupied slot or a new named reservation/backup assignment. If a sixth fixed-backup bay is added and excluded from ordinary stock, W remains 3 during the conflict. If one of the five bays is fixed backup, G=3 and W=2. Fixed backup does not offset R.

**Important for Facility and 3D:** four individually available bays and a reported headroom of three can both be correct. Do not choose a random second bay to color PROTECTED, invent a virtual reservation, persist a synthetic extra claim, sum colors to reconstruct W, or implement your own headroom formula. Operations owns the correlation and calculation, including genuine fulfillment and independently occupied protected entitlements. Do not infer fulfillment from the slot, plate or account alone.

The public current search field retains its wire shape and will report W after the AV-20 correction; ranking, `availableOnly`, cursor/digest and chatbot semantics use that same value. Stay queries continue to report `BookableCount`. Exact resource-level consumer fields are pending AV-E2. Cases involving multiple protected entitlements on the same bay, active different allocations, existing restrictions, shared stock, unlocated admitted vehicles and future-point headroom remain subject to the unresolved AV-20 details; do not guess them in Facility.

## 4. High and critical architecture findings in PR #105

Priorities below are proposed review dispositions, not Jira priority changes. P0 means resolve before merging the affected lifecycle/safety changes; P1 means required architecture alignment or verified isolation/deferment before enabling the affected integration. These are not accusations that every existing Facility layout issue originated in this PR.

### R01 — Planned maintenance is marked acknowledged without demonstrated Operations acknowledgement (P0)

**Evidence (PR head):**

- [ScheduleMaintenanceWindowCommandHandler.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Application/Usecases/Maintenance/Commands/ScheduleMaintenanceWindow/ScheduleMaintenanceWindowCommandHandler.cs) calls `store.CreateAsync` and explicitly describes an asynchronous local commit, not blocking on Operations.
- [PostgresMaintenanceWindowStore.cs L119–155](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresMaintenanceWindowStore.cs#L119-L155) writes `enforcement_state='acknowledged'` with a locally generated event ID and timestamp, then stages `FacilityMaintenanceChangedV1`. Extension likewise sets acknowledgement locally (L212–242).

**Concern:** Durable local event capture is not evidence that Operations has checked affected reservations or agreed to a planned change. The PR describes two-phase acknowledgement, but the inspected path does not establish it. This can allow an incompatible maintenance change to take effect while accepted commitments remain unresolved. Do not conflate a pending proposal, local commit, published event and owner acknowledgement.

**Facility responsibility:** Trace the current schedule/extend/cancel workflow, scope resolution, guard, acknowledgement evidence and failure/recovery path. Preserve Facility ownership of restrictions and local transactions. Propose the smallest correction that distinguishes actual acknowledgement from local publication, preserving existing SPARK-273 coordination. A planned conflicting change must not become effective without the required Operations decision/coordination; never fabricate successful acknowledgement in a disabled or failed dependency mode.

**Operations lead responsibility:** Review the existing commitment-check and coordination path and define the Operations-owned response/effects with Facility. No unapproved HTTP admission dependency, new distributed lock or duplicate reservation lifecycle.

**Acceptance evidence:** Prove planned overlapping paid reservation and unpaid hold cases, allowed non-conflicting cases, rejection/timeout/missing acknowledgement, duplicate/reordered delivery and extension/cancellation. Demonstrate that Facility and Operations agree on effective scope and actual accepted outcome. No remote call inside a held database transaction. Emergency closure is a separate immediate safety workflow, not an excuse to weaken planned coordination.

### R02 — Emergency restriction consumers and financial reconciliation claims do not match the inspected source (P0)

**Evidence:** [PR #105 description](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/105) claims internal maintenance acknowledgement endpoints, emergency restriction consumers, admission closure guards, closure tables and `ReservationCommercialClient.ReconcileAsync` refund intent. The actual Operations changed-file list does not contain the claimed new handlers or closure persistence; the Operations schema diff adds only two comments around already existing MassTransit tables. [ReservationMessaging.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationMessaging.cs) establishes the new layout relay and existing reservation consumers, not the described maintenance/emergency consumer registrations.

**Concern:** The source under review does not demonstrate the claimed end-to-end enforcement or reconciliation. The PR itself notes live reallocation is unavailable and proposes cancellation/refund when a candidate-provider endpoint is missing. Missing dependency evidence is not proof of permanent inability to fulfill a paid entitlement. An automatic cancellation/refund fallback would overlap SPARK-402 and deferred D08/financial reconciliation decisions.

**Facility responsibility:** Provide actual restriction scope, affected identities, effective interval and reliable committed events, with local physical protection even if a parked vehicle remains. Reconcile the PR description with committed source and identify missing consumers as dependencies; do not implement Operations entitlement or financial decisions to close the gap.

**Operations lead responsibility:** Own handling of affected holds/confirmed/PARKING reservations, allocation and reallocation policy, entitlement outcomes, coordination with Payment and any approved cancellation/refund intent. Actual business restrictions remain distinct from inability to retrieve candidate evidence. Preserve already parked vehicles and accepted financial obligations. Separate SPARK-402/D08 work from SPARK-244 visualization.

**Acceptance evidence:** Provide producer → exchange → queue → consumer → guarded state transition → outbox trace, with actual commit IDs and tests. Verify real broker and reservation integration before claiming completion. Until then label the reservation-dependent paths unverified/blocked and do not enable an unsupported destructive fallback. The PR reports TC-08 and TC-12 blocked; retain that distinction.

### R03 — Emergency closure duplicates temporary restriction into persisted physical state (P0)

**Evidence:** [PostgresEmergencyRestrictionStore.cs L72–109](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresEmergencyRestrictionStore.cs#L72-L109) overwrites all affected non-occupied `parking_slots.physical_state` to `MAINTENANCE` or `UNAVAILABLE`, and also persists `structure_emergency_restrictions` with scope and validity. [OperationalRestrictionOverlay.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Helpers/OperationalRestrictionOverlay.cs) applies the same restriction again at read time. [RestoreSlotsAsync L294–340](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresEmergencyRestrictionStore.cs#L294-L340) sets affected MAINTENANCE/UNAVAILABLE slots to AVAILABLE when no other live restriction/acknowledged maintenance matches.

**Concern:** The persisted slot state loses the distinction between an independent physical/administrative condition and a temporary closure. The restriction list represents the same blocking effect separately. This is unnecessary duplicated derived state under the intended architecture unless a separately approved, lossless physical-state transition is demonstrated.

Two source-derived failure scenarios requiring real PostgreSQL regression tests:

1. Slot is independently UNAVAILABLE before emergency → emergency overwrites it → emergency release may restore AVAILABLE without evidence that the independent condition was resolved. Creation covers all affected non-occupied slots, not just newly closed ordinary bays; the affected IDs alone are not a record of prior state.
2. Emergency expires while maintenance is active → restoration is skipped → maintenance end only publishes boundary invalidation → persisted emergency state may remain stranded. Verify actual alternative writers before concluding the runtime outcome.

The overlay helpers also replace the DTO's `PhysicalState` with derived MAINTENANCE/UNAVAILABLE for empty restricted slots. Even where this is not a persisted write, it must not be presented to Operations or frontend as raw actual observation. An occupied slot may remain OCCUPIED while independently ineligible; its restriction must not disappear merely because the physical state is occupied.

**Facility responsibility:** Review all physical-state writers/readers and propose an authoritative representation that preserves actual physical evidence, independent permanent unavailability and the temporary restriction interval. Prefer evaluating restriction eligibility separately from physical occupancy rather than overwriting/restoring independent physical state. The [OperatorGateSlotRepository.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/OperatorGateSlotRepository.cs) already has explicit maintenance/emergency checks, a useful foundation for the correction. Preserve physical safety, release-once, site/tenant scoping and existing legitimate physical-state synchronization. Do not remove these guards or blindly migrate/clear stored statuses.

**Operations lead responsibility:** Consume authoritative Facility eligibility/restriction evidence and preserve independent calculated dimensions; coordinate existing physical session/slot workflows where affected. No new Facility reservation projection or direct Operations DB write is required for this fix.

**Acceptance evidence:** Independent prior UNAVAILABLE/MAINTENANCE survives release; overlapping site/unit/slot closures and their expiry preserve other conditions; OCCUPIED remains occupied during closure; actual departure during closure does not authorize new occupation while restricted; manual release and timed expiry agree; repeated delivery does not corrupt physical state. Verify real database writers and current/future eligibility, including recovery of any already persisted derived state under an approved plan.

### R04 — Disabled `FacilityAppliedAsync` returns success without publishing the integration fact (P0; Operations-owned)

**Evidence:** [DisabledReservationFactsPublisher.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/DisabledReservationFactsPublisher.cs) changes `FacilityAppliedAsync` from throwing `RESERVATION_MESSAGING_UNAVAILABLE` to warning and returning `Task.CompletedTask`.

**Concern:** The change can conceal a required synchronization failure. A required acknowledgement cannot be simulated by an optional warning. Whether this is harmful for every caller is not established by this static review.

**Facility responsibility:** Explain the SPARK-393 failing call path, what success means to the Facility workflow and whether it depends on delivery of `FacilityStructureAppliedV1`. Provide the exact reproduction and expected failure/recovery behavior. Do not add bypasses to compensate for disabled messaging.

**Operations lead responsibility:** I will review the shared publisher callers and determine whether a particular notification is optional or required; preserve fail-closed behavior for required coordination. Any changes in OperationService must be agreed with me. Do not globally remove the failure guard merely to make one UI flow succeed.

**Acceptance evidence:** Required fact cannot silently disappear with successful business completion; optional notification behavior is explicitly scoped and tested; messaging disabled, broker failure, redelivery and synchronization fence cases are covered as applicable.

### R05 — New 15-second Facility boundary worker and avoidable normal-path polling (P1; approval required)

**Evidence:** [MaintenanceBoundaryTickerWorker.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/MaintenanceBoundaryTickerWorker.cs) introduces a `PeriodicTimer` at 15 seconds; [FacilityHost.cs L76–78](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.API/FacilityHost.cs#L76-L78) registers it as a hosted service. It calls `NotifyDueBoundariesAsync` (stamps start/end notification watermarks and stages invalidations) and `ExpireDueAsync` (durable release/audit, restoration and events). See [maintenance store L370–412](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresMaintenanceWindowStore.cs#L370-L412) and [emergency store L212–288](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresEmergencyRestrictionStore.cs#L212-L288).

At the configured cadence this is nominally 5,760 cycles and 11,520 store method calls per continuously running replica per day, before accounting for execution delay/failures. These are not measured SQL command counts or latency.

**Concern:** Restriction effectiveness is a temporal fact. A read can evaluate an authoritative half-open maintenance window or emergency expiry without a worker recalculating or rewriting availability. The current worker also repairs the physical-state duplication in R03, creating a dependency on periodic restoration. The [coding skill L463–473](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/docs/07-skills/SmartPark-Coding-Skill-v1.0.md#L463-L473) prefers committed events and durable deadline commands over frequent normal-path business polling.

**Separate responsibilities:**

| Purpose | Direction |
|---|---|
| Decide if a restriction is active at evaluation/target time | Evaluate authoritative interval and lifecycle facts on demand; no ticker needed for correctness |
| Recalculate protection, forecast or general availability | Operations engine only; no persistent worker-driven projection |
| Inform a connected client when a known boundary passes | Legitimate UX concern; agree on bounded refresh/invalidation design; no new recurring polling or assumed AV-E2 boundary hint |
| Record durable emergency release, audit and publish a required lifecycle event | May require a real scheduled command; preserve ownership, recheck current facts, idempotency and restart recovery |
| Restore temporary state written into `physical_state` | Remove unnecessary duplication only after safe replacement and migration/recovery review |

**Facility responsibility:** Inventory all ticker responsibilities, SQL predicates and indexes, retry and replica behavior; propose a minimal safe alternative. If a durable deadline is required, present a source-backed scheduling plan with stable identity, authoritative-time recheck, stale/duplicate/extended/cancelled job behavior, transaction/outbox, missed-trigger recovery and measured cost. Quartz.NET is the established scheduling direction in Operations, not blanket permission to install it in Facility. A periodic repair scan would require explicit justification and approval.

**Do not delete the worker before replacing required durable expiry and event effects.** Ordinary eligibility must not remain incorrect until a tick fires. Preserve necessary outbox and broker delivery workers; those deliver committed facts, not periodically invent business availability.

**Operations lead responsibility:** Own availability time predicates and AV-E2 notification/consumption boundary decisions with the affected owners. No new Operations recalculation worker or scheduler for the availability engine itself.

### R06 — Facility layout still computes competing reservation-aware availability (P1; integration blocked on AV-E2)

**Evidence:** [PostgresOperationalLayoutReader.cs L195–232](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs#L195-L232) counts CAR slots where physical state is AVAILABLE and reservation state is UNRESERVED; [L273–308](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs#L273-L308) derives `IsBookable` from that same instantaneous pair. PR #105 extends the layout with [maintenance](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Helpers/OperationalMaintenanceOverlay.cs) and emergency overlays. The older independent count and approximation predate this PR; the new work extends rather than resolves the architectural overlap.

**Concern:** An instantaneous stored-state count cannot establish accepted protection, correlated fulfillment, rolling forecast, effective allocation tails, live hold constraints, whole-stay compatibility or AV-20 headroom. Facility's layout count may be useful as a narrowly defined physical/legacy display metric, but it cannot be the same authoritative availability or bookability result as SPARK-272. A protected empty bay could look ordinarily available if its stored reservation state is UNRESERVED. An eligible green bay may be compatible for one selected stay but not another. Conversely, four individually available bays can correctly coexist with W=3.

**Facility responsibility now:** Inventory every layout aggregate and per-slot field (including `IsBookable`, reservation state, zone summaries and 3D color adapters); document current producers, consumers and semantics. Identify which are true Facility facts, which are presentation-only metrics, and which duplicate Operations calculations. Maintain safe legacy behavior until the approved replacement is available; do not extend it with new protection/headroom/forecast arithmetic or present its values as authoritative SPARK-272 results. Map by real resource identity, including restricted/backup/occupied/unknown bays; no invented positions.

**Operations lead responsibility / AV-E2 pending:** I will supply the reviewed resource-level consumption contract, including full visible model coverage versus currently eligible candidates, actual versus forecast occupancy, overlay/eligibility/uncertainty, aggregate meaning, timestamps, revision and privacy. This handoff is not that contract. Do not create a competing endpoint, assume new DTO fields, implement an unapproved cross-service call graph, or force removal of the existing layout API while its replacement and consumers are not established.

**Acceptance evidence after AV-E2:** Same facts, category, purpose and evaluation target give consistent authoritative results. Independent snapshots may legitimately differ. Visual filtering by floor/zone does not change site-wide metrics. Distinct resource availability and W remain distinguishable. Null/unknown is not rendered as available. Future projection never clears actual physical occupancy. No duplicate business calculation remains as an authoritative consumer after the reviewed cutover.

### R07 — Motorcycle pool arithmetic lacks authoritative coverage and correlation (P1; AV-D1/D2 dependency)

**Evidence:** [PostgresOperationalLayoutReader.cs L92–104](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs#L92-L104) sums MOTORCYCLE `spatial_unit_capacities.max_capacity` rows. [L211–216 and L261–264](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs#L211-L264) counts occupied primary-motorcycle named slots and subtracts from configured maximum; missing capacity rows produce zero. This is pre-existing arithmetic, not wholly introduced by PR #105.

**Concern:** Parent/child capacity rows may refer to the same stock; named occupied rows may omit shared, pooled or unlocated occupation. A restriction scoped to a pool or whole site may not be represented in that subtraction. A missing row is not proof of zero. AV-D1 established the current discovery candidate producer is CAR-specific; AV-D2 lacks authoritative pool evidence. Do not reuse this layout approximation for public or authoritative resource availability.

**Facility responsibility:** Provide evidence for the existing resource model, not new arithmetic. Refer to the separately recorded AV-D1 handoff: `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md` (path from v0.6; its current commit status is not independently verified here). Establish category-bound complete named inventory, sharing/exclusivity, stable IDs, actual observations, compatibility, backup, temporal maintenance/emergency eligibility, tenant/site/publication scope, revision and freshness. For pools, establish real pool identity, countable units, disjoint membership or authoritative rollup, occupancy and restriction correlation, applicable writer/release chain and completeness. Show how independently located/unlocated vehicles are represented without double counting.

**Operations lead responsibility:** Activate calculation/integration only with reviewed complete owner evidence. Preserve independent CAR/MOTORCYCLE availability; missing/incomplete evidence remains unknown unless independently authoritative closure/unsupported-category evidence proves zero. Motorcycle discovery does not authorize motorcycle reservation creation; existing SPARK-273 reservation creation remains named-slot CAR.

**Acceptance evidence:** Complete empty stock vs incomplete evidence; CAR-only, motorcycle-only and mixed/shared stock; non-overlapping rollup vs parent/child overlap; pool occupancy/release with real correlation; restricted/backup resources; stale/mismatched publication and category; no fake slot IDs or cross-category conversion. Exact producer changes and contract amendments require approval.

## 5. Operations file inventory and realtime integration review

The actual PR diff has **17 changed production C# files in OperationService**, with no new Operations availability evaluator, no new Operations availability table and no newly added Operations background worker. The existing `OccupancyOutboxWorker` is modified. The Operations SQL change adds comment markers around existing MassTransit tables, not new projection persistence. The Facility boundary ticker is the new worker discussed in R05.

These are review dispositions, not authorization for the Facility owner to make unilateral Operations edits. I retain responsibility for reviewing and approving every affected Operations change.

| File | Assessment / ownership |
|---|---|
| `API/Hubs/ParkingLotLayoutHub.cs` | Keep authorized Operator subscription behavior; shared Owner/Driver expansion conditional on actual approved consumers |
| `API/OperationHost.cs` | Keep authentication and hub registration hardening, subject to current auth regression review |
| `API/Program.cs` | Test build entry point acceptable if compatible with current host |
| `API/Realtime/SignalRLayoutRealtimeBroadcaster.cs` | Keep transport role; review payload privacy, group scope, invalidation routing and shared hub need |
| `Application/Common/Interfaces/Persistence/IOccupancyOutboxStore.cs` | Resource-specific invalidation contract is legitimate |
| `Application/Common/Interfaces/Services/IRealtimeRoleSubscriptionAuthorizer.cs` | Conditional; establish need and reuse existing authority paths |
| `Application/Usecase/ReservationGate/SimulatePaidGateDepartureCommandHandler.cs` | Booking/session invalidation is legitimate; preserve physical departure/release semantics and current Operations lifecycle |
| `Infrastructure/Authentication/ConsumerAuthenticationRegistration.cs` | JWT realtime support justified; review shared auth effects, no weakening |
| `Infrastructure/Clients/RealtimeRoleSubscriptionAuthorizer.cs` | Conditional; compare to existing identity/Facility clients, avoid duplicate authority and uncontrolled shared subscriptions |
| `Infrastructure/InfrastructureDependencyInjection.cs` | Conditional on required authorization clients |
| `Infrastructure/Messaging/FacilityLayoutInvalidatedMessage.cs` | Keep minimal invalidation fact, review shared wire contract |
| `Infrastructure/Messaging/FacilityLayoutInvalidationTopology.cs` | Keep bounded known resources, verify broker configuration and ownership |
| `Infrastructure/Messaging/LayoutInvalidatedConsumer.cs` | Keep event-to-SignalR relay; no business calculation or derived persistence |
| `Infrastructure/Outbox/OccupancyOutboxWorker.cs` | Existing worker; retain delivery responsibility; review relay routing and failure/recovery, not a new availability worker |
| `Infrastructure/Reservations/DisabledReservationFactsPublisher.cs` | R04: Operations-led correction required if acknowledgement is mandatory |
| `Infrastructure/Reservations/ReservationMessaging.cs` | Review new relay registration, existing broker/permission compatibility, and missing lifecycle claims R02 |
| `Persistence/Repositories/OccupancyOutboxStore.cs` | Keep resource-specific outbox invalidation, no extra availability projection table |

### R08 — Keep the post-Facility-commit SignalR relay, prove its configuration (P1)

The new relay addresses a legitimate race. Previously, Operations could notify the client while Facility was still applying the occupancy event; a fresh UI read could therefore return an old Facility snapshot. PR #105 stages a Facility invalidation after an authoritative state change and relays it through Operations to SignalR.

```text
Operations authoritative occupancy event
  -> existing broker delivery
  -> Facility applies physical evidence + stages invalidation atomically
  -> broker LayoutInvalidatedV1
  -> Operations LayoutInvalidatedConsumer
  -> authorized SignalR invalidation
  -> consumer reloads authoritative snapshot
```

This is notification delivery, not availability calculation. [OccupancyProjectionRepository.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/FacilityService/SmartParking.FacilityService.Persistence/OccupancyProjectionRepository.cs) adds staging of invalidation on actual mutation to the existing physical-state projection. [LayoutInvalidatedConsumer.cs](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/OperationService/SmartParking.OperationService.Infrastructure/Messaging/LayoutInvalidatedConsumer.cs) converts the fact to `SnapshotRequired`. [OccupancyOutboxWorker.cs L64–90](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/src/Services/OperationService/SmartParking.OperationService.Infrastructure/Outbox/OccupancyOutboxWorker.cs#L64-L90) suppresses direct layout-delta broadcasts when relay is enabled, while retaining Operations-owned invalidation.

**Joint requirement:** Validate compatible Facility producer/outbox delivery, Operations relay configuration and broker permissions. In [compose.app.yml](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/compose.app.yml), the Facility layout outbox and Operations layout relay have separate feature flags. Enabling the relay without its producer/delivery path risks suppressing notifications. Verify the transactional staging mechanism, actual consumer registration, outbox redelivery, duplicate/reordered messages, no-op events, failed notification and reconnect snapshot recovery. Distinguish Operations-only booking invalidation from Facility physical updates; one event path does not automatically cover all reservation protection changes.

Time passing can change protection and forecasts without a domain event. This is not an instruction to create a polling or projection worker. Boundary refresh/notification requirements will be addressed through the approved AV-E2 integration and any separately approved durable lifecycle design. No frontend periodic polling fallback.

### R09 — Shared multi-site Owner/Driver hub is conditional (P2)

The shared hub is disabled by default in PR #105; authorized Operator monitoring is the core SPARK-244 requirement. The new role-specific authorization, connection-scoped site sets and redacted Driver invalidations are reasonable transport concepts, not availability caches. However, demonstrate the current approved consumer need, authorization freshness/reconnect behavior, scope and payload privacy before enabling. Compare new HTTP authority clients with existing supported clients. Do not mix these transport reads into reservation admission or extend them into an independent capacity calculation. Shared hub scope is not a prerequisite for the AV-E2 design unless the lead approves it.

## 6. Persistence and projection guardrails

| Keep authoritative / necessary | Derive on demand / do not duplicate |
|---|---|
| Facility structure, real resource IDs, model mapping, compatibility, fixed backup and configured pool facts | Colors, badges, labels and layout presentation |
| Facility maintenance/emergency scope and effective interval; required audit and committed event evidence | Active-at-target restriction eligibility from authoritative facts; do not create contradictory physical state just for display |
| Actual physical slot state and necessary synchronized evidence, including existing release-once/deduplication safeguards | Forecast vacancy or projected occupied-until; no synthetic departure |
| Operations sessions, actual scanned location/correlation, reservations, effective allocations and accepted policy evidence | Protection overlay, ordinary availability, distinct count, AV-20 headroom and interval bookability |
| Existing approved transactional outbox/inbox and event-delivery mechanisms | No materialized availability count table, scheduled protection updates, arbitrary extra protected bays or speculative cache |

Physical observation copies used by an existing authoritative physical-safety workflow must not be removed simply because they are called projections. An event-driven copy of actual facts is materially different from a second persisted calculation of reservation-aware availability. Likewise, Facility may evaluate its own restriction/eligibility evidence for physical guards; this is not permission to calculate Operations business availability separately.

## 7. AV-E2 consumption — pending Operations lead handoff

**This section defines constraints and coordination inputs only, not a final wire contract.** I am preparing AV-E2 and will share its reviewed design later. Facility and frontend are not expected to implement that consumption path now.

I will establish the intended consumer, reuse of an existing read boundary where possible, authorization, target/time and vehicle category, real resource IDs and full visible model coverage, output distinctions, uncertainty, revision/freshness evidence and aggregate interpretation. A candidate set filtered for booking eligibility may not enumerate every bay needed by a 3D model; an excluded bay must not disappear or be inferred as free. Any new internal/public route, DTO, event, fields, boundary hint, polling/scheduling mechanism or cross-service dependency requires review.

Facility/3D can prepare an inventory of actual layout consumers, mapping keys, excluded-resource coverage, existing visual states and legacy counts, physical and restriction authority paths, and current realtime invalidation producers/consumers. Surface gaps in owner evidence, especially motorcycle and pooled capacity. Do not calculate missing Operations values locally. Until the handoff, maintain safe existing behavior without claiming that the legacy layout aggregate is the approved SPARK-272 availability result.

Frontend owns rendering and selection behavior; neither frontend nor Facility derives booking eligibility or headroom from color counts. When time or category selection changes, the eventual integration will request a new backend evaluation rather than extrapolate current colors. Do not use a stale snapshot as authority for physical entry or slot assignment. Public/Driver consumers must not receive private session, account, plate or reservation identities.

## 8. Requested response and review gates

Please provide a concise, source-backed alignment response before making material changes. I want us to preserve the useful monitoring work and avoid re-implementing each other's responsibilities.

| Finding | Requested next action | Primary owner |
|---|---|---|
| R01 P0 | Reconcile actual planned-maintenance acknowledgement and provide guarded correction plan | Facility + Operations lead |
| R02 P0 | Reconcile PR claims with actual code and isolate missing reservation/financial dependencies | Facility evidence; Operations lead owns lifecycle; Payment owns settlement |
| R03 P0 | Trace physical writers/readers, propose separation of restriction and physical state, test restoration risks | Facility |
| R04 P0 | Supply SPARK-393 reproduction and exact handshake dependency; lead reviews publisher callers | Operations lead, with Facility evidence |
| R05 P1 | Justify/replace ticker responsibilities; separate temporal read correctness from durable side effects | Facility, lead approval for infrastructure/contract |
| R06 P1 | Inventory duplicate availability fields and visual consumers; wait for AV-E2 cutover contract | Facility/3D inventory; Operations lead supplies results |
| R07 P1 | Establish authoritative named motorcycle and pool evidence | Facility; Operations lead reviews/activates |
| R08 P1 | Prove post-commit relay, config compatibility and recovery | Facility + Operations lead; frontend acceptance |
| R09 P2 | Justify shared hub and minimize overlapping auth clients | Operations lead + affected consumers |

For each finding, return: agree/disagree with source evidence; actual current branch and full HEAD; affected files and existing callers; proposed minimal correction or explicitly isolated deferral; business invariants; service/contract/schema/infra impact; focused tests and integration dependencies; and questions that truly require a lead decision. Report which independent fixes can be retained or separated from the blocked lifecycle changes. Do not silently fold SPARK-272, SPARK-273 or SPARK-402 implementation into SPARK-244.

The repository's [SmartPark Coding Skill](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/2df801ae27601e48bd2fc20aa87bd40237d49af0/docs/07-skills/SmartPark-Coding-Skill-v1.0.md), root/nested AGENTS instructions, existing architecture and business-rule approvals apply: plan first, exact scope review, then implement. No new infra, duplicate state machine, persistence or cross-service contract without approval. Coordinate Operations edits with me. Do not remove existing mechanisms until their consumers and replacement obligations have been verified.

### Merge recommendation

**Request changes on the affected maintenance/emergency and availability-alignment portions of PR #105.** Resolve P0 concerns or isolate the unready portions before merging them. The unrelated max-floor validation, zone/search fixes, manual refresh, physical synchronization safeguards and necessary SignalR improvements can be retained or reviewed separately. AV-E2 being pending is not a reason to block all independent Facility work; it is a reason not to extend or claim authoritative legacy availability calculations. The decision to split/revise the PR and exact merge authorization remain with the lead/team.

## 9. Verification and limitations

- The PR review used actual GitHub metadata, changed-file inventory, selected source patches and pinned source files at the reviewed HEAD, plus the actual SPARK-244 Jira story and relevant coding instructions. PR metadata was rechecked when preparing this handoff; the head was unchanged. The full 154-file PR did not undergo line-by-line correctness review.
- Confirmed source findings are separated from hypothesized runtime consequences. The pre-existing layout CAR/motorcycle arithmetic is attributed as such, not falsely presented as new PR code. The reported emergency/maintenance consumers were not established by the inspected registrations and diff; the author may provide additional committed evidence for review. The review does not establish that every possible caller or alternate writer was inspected.
- The PR claims a successful build, 1,029 backend tests and 49 frontend tests, with DB/RabbitMQ-gated skips and reservation-dependent manual scenarios blocked. These were not independently executed for this review. The exact current merged/deployed behavior and real database/broker acceptance are not established.
- SPARK-272 state and accepted verification levels come from the supplied v0.6 record. The local AV-20 worktree and latest unpublished changes were not independently inspected. AV-E2 is being prepared by the Operations lead, not approved as an implementation contract. The old AV-E1 verified count G and the newly approved W must not be conflated.
- Proposed P0/P1/P2 priorities, alternative restriction representation and worker disposition are review recommendations requiring the applicable plan/approval gates. They do not grant schema changes or new scheduling infrastructure. No source, Git, Jira, PR comments or shared databases were modified to prepare this document.

**Bottom line:** Facility owns the authoritative parking structure, physical management, restrictions and 3D mapping. Operations owns reservations, allocations, sessions, policy, calculation and reporting of availability facts. Keep the event-driven integration that makes the two services consistent; do not introduce duplicated calculated state, a competing availability engine, or periodic recalculation as a substitute for clear ownership and authoritative facts. The AV-E2 consumption handoff will follow from Operations.
