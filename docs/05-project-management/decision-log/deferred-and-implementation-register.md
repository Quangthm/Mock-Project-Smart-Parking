> **RC2 scope update:** any TOTP-FUTURE wording inside reproduced older source tables is superseded by SEC-01/SEC-02. Other deferrals are unchanged.

# Deferred and implementation register — v1.1 review candidate

**Status separation:** IMPLEMENTATION PENDING = confirmed MVP behavior needs code/schema/tests. POST-v1.0 DETAIL = confirmed AI/LPR direction retained, detailed integration/evaluation intentionally later. FUTURE = feature outside selected MVP. Historical alternatives in the source tables are not active requirements.

## UserService repository refactoring — 9 November 2026

| Backlog ID | Status / owner | Required outcome |
|---|---|---|
| USER-UOW-01 | **DEFERRED — refactoring not implemented**; UserService / backend tests | Remove the redundant direct user-repository dependency from `MediaUseCases` through existing `IUnitOfWork.UserRepository`; reassess fixture registrations and inspect similar cases without expanding the unit-of-work contract. Preserve production repository DI and transaction semantics. See [scope, constraints and acceptance](2026-11-09-unit-of-work-repository-refactoring.md). No Jira issue created. |

## SPARK-243 claim-image follow-up — 7 November 2026

| Work ID | Status / owner | Required outcome |
|---|---|---|
| VEH-CLAIM-HOLD-01 | DEFERRED design and implementation; UserService / UC-VEH-02 | Define explicit preservation when review needs claim photos beyond their normal deadline, including authorized scope, owner acknowledgement, review/release and deletion-race coordination. A pending claim never creates unlimited retention. See the [approved decision and acceptance criteria](2026-11-07-vehicle-claim-images.md#backlog-veh-claim-hold-01). |

This is a repository backlog item, not a created Jira issue. Claim-photo association is approved for SPARK-243; reviewer access is implemented with later adjudication. Existing acknowledged holds and USER-MEDIA-CLEANUP-01 remain governed by their approved policies. No service-authentication alternative is approved by this entry.

## MVP seed production follow-ups — 28 November 2026

Priority is proposed for review unless an approved disposition is cited. Each item was last checked on **2026-11-28** against this checkout and the [A–D session evidence](../../../ai/tasks/active/SESSION-20261128-mvp-seed.md). Jira references identify related delivery scope documented in the repository. Where no dedicated ticket is recorded below, its existence remains unverified.

### MVP-GAP-01 — Reservation prepayment deduction during checkout

- **Defect · High · Open, source-confirmed.** Operations checkout and Payment pricing, orders and invoices. [Pricing and payment rules](../../01-requirements/business-rules/06-pricing-payments.md) require collected reservation prepayment to be credited once. The [Operations checkout client](../../../src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/CheckoutPaymentClient.cs) uses a reservation-based retry key but omits `DepositAmount` in the prepare request. The [Payment handler](../../../src/Services/PaymentService/SmartParking.PaymentService.Application/Usecase/PrepareParkingFeeOrder/PrepareParkingFeeOrderCommandHandler.cs) defaults missing deposits to zero and can prepare a second charge for value already collected. No live duplicate charge was verified.
- **Evidence and rehearsal.** C retains 42 synthetic completed reservation visits with observed physical departure and reviewed prepayment evidence. Final financial reconciliation is unverified. Reviewed synthetic payOS settlement rows support development reads only. No production workaround is established. [Checkpoint C evidence](../../../ai/tasks/active/SESSION-20261128-mvp-seed.md#lifecycle-and-financial-evidence)
- **Direction and proposed acceptance.** Agree how Operations obtains Payment-owned collected value and refund state before preparation. Verify no, partial, exact and surplus prepayment, including refunds and applicable monthly coverage. Replayed preparation and settlement must preserve one credit and consistent order, invoice and revenue amounts. [SPARK-273](https://mangamanagement.atlassian.net/browse/SPARK-273) is the related reservation slice.

### MVP-GAP-02 — Current availability missing reservation protection

- **Defect · High · Open, source-confirmed and reproduced offline.** Operations Discovery and Facility slot evidence. The effective protection window gates current eligibility under the [reservation rules](../../01-requirements/business-rules/04-reservations-allocation.md) and [policy catalogue](../../01-requirements/business-rules/policy-catalogue.md). The current-count path in [DiscoveryCapacityReader](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityReader.cs) and [ReservationAvailability](../../../src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs) evaluates physical state and active claims without starting the requested-bay exclusion at the protection boundary. This can advertise a bay already protected for a future booking.
- **Evidence and rehearsal.** At evaluation time T, MVP-02 reservation `9901473b-220a-5b34-bcf6-46a1460ab1b8` protects bay `7e1227b1-fb22-5b69-9957-9e1bb3a66996` starting T−2h. The booking starts T+2h. The bay is physically `AVAILABLE` with no allocation. Offline current count is **57** and approved policy expects **56**. The guide records both values for rehearsal. Live API behavior is unverified. [Manual regression case](../../04-testing/postman/SPARK-272-manual-test-guide.md#availability-and-exceptional-cases)
- **Direction and proposed acceptance.** Correct current availability within SPARK-272 using the effective policy and reservation facts. Check before, at and after protection begins, plus cancellation/release, unallocated and allocated bookings, and concurrent occupancy without double counting. Retain physical state and interval semantics. The projection review in [MVP-GAP-03](#mvp-gap-03--occupancy-projection-and-allocation-tail-semantics) tracks broader design questions separately.

### MVP-GAP-03 — Occupancy projection and allocation-tail semantics

- **Architectural limitation · High · Open for architecture review and runtime verification.** Operations current/interval availability and reservation admission, Facility evidence and Operator layout/3D consumers. [`OCCUPANCY_VALIDITY_TIMESPAN`](../../01-requirements/business-rules/policy-catalogue.md) bounds the interval forecast from evaluation time. `RESERVATION_PROTECTION_WINDOW` governs preferred-bay protection before booking, `ALLOCATION_LEAD_TIME` sets when allocation is due, and `INTER_BOOKING_BUFFER` governs interval compatibility. Physical occupancy follows authoritative location and departure evidence. Effective allocation claims a resource over its own effective interval. Reservation commitment follows the booking interval and lifecycle. Forecast expiry never releases physical occupancy. [Approved allocation clarification](2026-10-25-reservation-allocation-state-clarification.md)
- **Source and rehearsal.** [ReservationAvailability](../../../src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs) sweeps booking, allocation and scan boundaries for intervals. [CapacityVisit](../../../src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/CapacityVisit.cs) applies a projection horizon to visits. The [Operator/3D binding](../../03-design/3d-digital-twin/3D_BACKEND_SLOT_STATE_BINDING.md) has its own evidence mapping. C/D provide an offline mismatch case with an unknown count and a separate known quota-zero case. The manual guide preserves those scenarios. No runtime-independent projection workaround is established. Conflating forecast, allocation and observation can undercount usable capacity or indicate capacity while a vehicle remains in place.
- **Direction and proposed acceptance.** Review which authoritative facts control allocation end, replacement, late departure, time horizon and stale or contradictory scans, including whether any allocation tail is needed. No tail duration, shared calculation engine, or frontend/3D redesign has been approved. Verify exact booking/scan/projection boundaries, early and late departure, one booking/allocation/visit counted once, replacement without phantom occupancy and known-zero versus unknown across admission, Discovery and layout. [SPARK-282](https://mangamanagement.atlassian.net/browse/SPARK-282), [SPARK-283](https://mangamanagement.atlassian.net/browse/SPARK-283) and [SPARK-284](https://mangamanagement.atlassian.net/browse/SPARK-284) are related Operator projection, refresh and acceptance scope.

### MVP-GAP-04 — Additional-site publication workflow

- **Implementation gap · Medium · Open, production workflow not established in the reviewed checkout.** UserService, Facility, Operations and Payment provisioning/readiness. [UC-LOT-01](../../01-requirements/use-cases/uc-lot-01.md) requires separate additional-lot submission and Admin review, retry-safe provisioning and a separate authorized opening after readiness. The [Owner application controller](../../../src/Services/UserService/SmartParking.UserService.API/Controllers/OwnerApplicationsController.cs) and [Facility catalogue reader](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoveryCatalogueStore.cs) establish application and publication read surfaces. Checkpoint A used initial approvals only for 01 and 04. Sites 02, 03 and 05 have three synthetic publication grants without corresponding applications or provision receipts. This development exception exercises persisted read behavior. Owners still lack a demonstrated end-to-end onboarding path for these sites.
- **Direction and proposed acceptance.** Extend the [V11-DES-04 provisioning action](#v11-design-and-implementation-actions). Review linkage, readiness and authorization across service owners. Verify an existing Owner submits an additional lot, Admin approval provisions once under retries, rejected proposals stay immutable, failures remain traceable, and the lot enters Discovery only after authorized opening. [Admin approval design](../../03-design/api/admin-approve-owner-api-design.md)

### MVP-GAP-05 — Cancellation and no-show transition writers

- **Implementation gap · Medium · Open for writer completion and runtime verification.** Operations reservation lifecycle and deadline execution, Payment refunds and reconciliation. The [approved reservation lifecycle](2026-11-05-reservation-first-slice.md) distinguishes voluntary cancellation, facility failure, no-show and unpaid expiry. C directly seeds synthetic cancellation and no-show terminal states. They establish persisted read shapes. The approved production writers and their side effects remain outstanding or unverified for those paths. Missing transitions could leave claims active, produce incorrect refund or abuse counts, or misstate history.
- **Pending-payment evidence.** The offline fixture drops the expired hold from evaluator input at the deadline. It has no runnable durable expiry trigger, so it cannot prove installed-time query behavior or persisted state transition. [ReservationDeadlineJob](../../../src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationDeadlineJob.cs) dispatches to [ExpireReservationHoldHandler](../../../src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ExpireReservationHoldHandler.cs). The fixture observation establishes no production expiry defect. The guide calls for a separately authorized fresh booking to verify hold eligibility and the persisted transition independently. [Checkpoint C verification](../../../ai/tasks/active/SESSION-20261128-mvp-seed.md#offline-verification)
- **Direction and proposed acceptance.** Inventory entry points and durable triggers under [SPARK-273](https://mangamanagement.atlassian.net/browse/SPARK-273). Complete missing writers and verify boundaries with timely verified arrival, concurrent payment, restart/retry, single capacity release, correct refund and abuse accounting, and preserved audit history. Verify paid and unpaid expiry paths independently of the seeded states.

### MVP-GAP-06 — Automatic allocation and reallocation

- **Implementation gap · Medium · Open for implementation and runtime verification.** Operations scheduling, allocations and gate, with Facility candidate and physical-slot evidence. [Approved allocation rules](../../01-requirements/business-rules/04-reservations-allocation.md) require evaluation at the effective lead time, immediate evaluation when confirmation is already due, stable ranking and recovery without displacement. [ReservationDeadlines](../../../src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationDeadlines.cs) calculates due time and [ScanParkingSessionCommandHandler](../../../src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/ScanParkingSessionCommandHandler.cs) consumes matching allocation evidence. The historical replacement fixture models the persisted replacement and scan history. It does not exercise automatic selection, reassignment or retry. Unrecovered claims can block capacity or leave reservations unfulfilled.
- **Direction and proposed acceptance.** Track the automatic writer and recovery separately under the related [SPARK-273](https://mangamanagement.atlassian.net/browse/SPARK-273) slice. Verify event/time trigger ownership and recovery, approved candidate ranking and conflict handling. Test normal and late confirmation, blocked preferred bay, eligible backup and contention, restart or retry without duplicate allocations, preservation of previously earned refund rights, and one effective open allocation after replacement. Driver switch remains separately scoped. [Approved first slice](2026-11-05-reservation-first-slice.md)

### MVP-GAP-07 — Monthly purchase to entitlement

- **Implementation gap · Medium · Open, end-to-end purchase unverified.** Operations offers, subscription eligibility and checkout coverage, plus Payment commercial terms and settlement. [Monthly pass rules](../../01-requirements/business-rules/07-monthly-passes.md) define a purchased, time-bounded available-space entitlement. [GetSitePassOffersQueryHandler](../../../src/Services/OperationService/SmartParking.OperationService.Application/PassPlans/Queries/GetSitePassOffersQueryHandler.cs), [CheckMonthlyCoverageQuery](../../../src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Checkout/CheckMonthlyCoverageQuery.cs) and [ReservationSubscriptionEligibility](../../../src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationSubscriptionEligibility.cs) cover existing read/eligibility paths. Three synthetic CASH purchase chains for 01, 03 and 04 supply order, settlement, invoice and checkout coverage evidence. The fixtures do not execute a Driver purchase or prove production entitlement issuance. A paid Driver could lack usable coverage if settlement never reaches issuance or reconciliation.
- **Direction and proposed acceptance.** Follow the [documented commercial handoff](../../03-design/api/monthly-yearly-parking-products-api-design.md#api-specification--phần-b-contracts-bàn-giao-cho-spark-332). [SPARK-331](https://mangamanagement.atlassian.net/browse/SPARK-331) covers product configuration and [SPARK-332](https://mangamanagement.atlassian.net/browse/SPARK-332) covers Driver purchase and activation. Verify revision-pinned offer to order, settlement replay activating one entitled vehicle for the correct site and dates, pending/failed payment creating no coverage, and order, invoice, revenue and checkout agreement. Entitlement remains available-space only.

### MVP-GAP-08 — Per-site Payment Discovery authorization configuration

- **Architectural limitation · Medium · Open, source-confirmed configuration dependency.** Payment Discovery, Operations search and deployment. [SPARK-272 pricing evidence](../../03-design/api/SPARK-272-parking-search.md#availability-and-pricing) requires site/tenant-scoped price reads. [DiscoveryPriceHosting](../../../src/Services/PaymentService/SmartParking.PaymentService.API/DiscoveryPriceHosting.cs) resolves every requested site through `DiscoveryPricing:SiteTenants` and rejects an absent or invalid binding with `403 SERVICE_SCOPE_DENIED`. The [local guide](../../04-testing/postman/SPARK-272-manual-test-guide.md#publication-and-payment-discovery) documents separate local bindings for all five fixtures. Publishing additional sites independently of deployment configuration can degrade pricing coverage or fail a price batch. Live behavior at scale is unverified.
- **Direction and proposed acceptance.** Review provisioning ownership, authoritative binding freshness, revocation and rollout with Payment, Facility and deployment owners before choosing a replacement. Verify onboarding, reassignment and withdrawal, mixed-site batch behavior, denied cross-tenant reads and observable missing-binding failures without exposing private data. Related scope is SPARK-272.

### V11-DES-05 — Yearly passes (Q05)

- **Deferred functionality · Deferred (approved) · Commercialization blocked.** Operations pass plans/offers and Payment financial terms/checkout. The [approved v1.1 decisions](2026-10-20-approved-v1.1-changes.md), [monthly pass rules](../../01-requirements/business-rules/07-monthly-passes.md) and [product contract](../../03-design/api/monthly-yearly-parking-products-api-design.md) preserve yearly structure and block enablement and yearly commerce until Q05 approval. The [offer handler](../../../src/Services/OperationService/SmartParking.OperationService.Application/PassPlans/Queries/GetSitePassOffersQueryHandler.cs) surfaces the yearly block. Runtime verification of all commercial entry points remains pending. There is no yearly MVP fixture or development workaround. Maintaining the block avoids selling before yearly financial and renewal terms are approved.
- **Direction and proposed acceptance.** Keep the existing `V11-DES-05` work ID. Agree yearly refund, deadline and renewal policies separately. Until approval, verify `422 YEARLY_POLICY_BLOCKED_Q05` on prohibited operations and verify monthly commerce independently. Any approved enablement must use twelve calendar months, at most one yearly period ahead, the unchanged monthly maximum of three prepaid periods and an explicit yearly price with no invented default. Related delivery scope is [SPARK-331](https://mangamanagement.atlassian.net/browse/SPARK-331) and [SPARK-332](https://mangamanagement.atlassian.net/browse/SPARK-332).

## Current disposition by original follow-up ID

### Service identity future direction — 7 November 2026

| Backlog ID | Status | Owner / next implementation |
|---|---|---|
| SERVICE-AUTH-01 | **FUTURE / refactoring direction; implementation DEFERRED.** User approved backlogging option 2 outside current SPARK-243 work. | Architecture/security, infrastructure and service owners: established-provider OAuth service tokens, destination/permission restrictions, lifecycle/outage rules, tested pilot and gradual migration. Provider and detailed policy are unselected. See [decision, acceptance and current options](2026-11-07-service-authentication-deferral.md). No Jira issue created. |

SPARK-243 subsequently approved the existing shared service key for temporary binding-lookup enforcement. All key holders share access; per-service identity/permission isolation and migration remain in SERVICE-AUTH-01. No unprotected endpoint or removal of human security controls is authorized.

### User media foundation follow-up — 6 November 2026

| Backlog ID | Status | Owner / next implementation |
|---|---|---|
| USER-MEDIA-CLEANUP-01 | **DEFERRED — automatic deletion not implemented; evidence NOT RUN.** User-approved scope change to SPARK-373; existing retention policy is not extended. | UserService: expiry selection, hold/deletion serialization, provider deletion/reconciliation, bounded recovery and verification. Unattached drafts have a 24-hour lifetime. See [decision, limitations and acceptance checklist](2026-11-06-user-media-cleanup-deferral.md). Timestamps and expired-read blocking are implemented and verified in the foundation; automatic deletion remains deferred. This is a repository backlog ID; no Jira issue has been created. |

### Original follow-up dispositions

| ID | Current disposition | Main destination |
|---|---|---|
| TESTER-DEF-01 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-02 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-03 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-04 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-05 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-06 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-07 | CONFIRMED CONTRACT; implementation/evidence pending | policy catalogue |
| TESTER-DEF-08 | CONFIRMED CONTRACT; implementation/evidence pending | policy catalogue |
| TESTER-DEF-09 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-10 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-11 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-12 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-13 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-14 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-15 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-16 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-17 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-18 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-19 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-20 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-21 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-22 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-23 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-24 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-25 | CONFIRMED CONTRACT; implementation/evidence pending | pricing module |
| TESTER-DEF-26 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-27 | CONFIRMED CONTRACT; implementation/evidence pending | local acceptance |
| TESTER-DEF-28 | CONFIRMED CONTRACT; implementation/evidence pending | local acceptance |
| TESTER-DEF-29 | CONFIRMED CONTRACT; implementation/evidence pending | service boundaries |
| TESTER-DEF-30 | CONFIRMED CONTRACT; implementation/evidence pending | service boundaries |
| TESTER-DEF-31 | CONFIRMED CONTRACT; implementation/evidence pending | quality module |
| TESTER-DEF-32 | POST-v1.0 DETAIL; manual fallback current | AI module |
| TESTER-DEF-33 | IMPLEMENTATION PENDING; fixture hardware only | state-transitions / acceptance |
| TESTER-DEF-34 | CONFIRMED CONTRACT; implementation/evidence pending | state-transitions / acceptance |
| TESTER-DEF-35 | IMPLEMENTATION PENDING; fixture hardware only | state-transitions / acceptance |
| ARCH-DEF-01 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| ARCH-DEF-02 | Boundary/principle confirmed; schema/API/recovery implementation pending; detailed AI/LPR contracts POST-v1.0 | ownership-and-events / state-transitions |
| ARCH-DEF-03 | Boundary/principle confirmed; schema/API/recovery implementation pending; detailed AI/LPR contracts POST-v1.0 | ownership-and-events / state-transitions |
| ARCH-DEF-04 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| ARCH-DEF-05 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| ARCH-DEF-06 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| ARCH-DEF-07 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| ARCH-DEF-08 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| ARCH-DEF-09 | Boundary/principle confirmed; schema/API/recovery implementation pending | ownership-and-events / state-transitions |
| AI-DEP-01 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-02 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-03 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-04 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-05 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-06 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-07 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-08 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-09 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |
| AI-DEP-10 | General direction retained; detailed integration/evaluation POST-v1.0 | AI module and retained detail |

## v1.1 design and implementation actions

All V11-01–12 and D01–D12 business choices in the [approved register](2026-10-20-approved-v1.1-changes.md) are settled. These technical actions are **DESIGN/IMPLEMENTATION PENDING**, not permission to change those choices. Role owners below are accountable workstreams; PM-02 must assign named people, sprint and dates. No implementation commit or runtime evidence is claimed by SPARK-296.

| Work ID | Owner/action | Completion evidence |
|---|---|---|
| V11-DES-01 | User + media/backend security: Partner policy APPROVED on 6 November 2026 (readable PDF, 10 MiB inclusive, two current required kinds and lifecycle retention); Partner wire details/runtime DEFERRED; provider verification PENDING. Complete protected upload/read/version-concurrency transport and implementation | Scoped initial-application replacement only; original/version/actor/time/reason retained; no arbitrary URL bypass; approved/rejected records immutable |
| V11-DES-02 | User + FE/security: specify the fake VNeID API returned GUID substitute and its persisted User binding, other mock fields, explicit consent, failure/completion evidence and retention | Every non-exempt role covered; Operator email activation; sole seeded Admin exemption; no real government assurance |
| V11-DES-03 | User/security + FE: agree scoped setup/resend/verification credential expiry, storage, renewal, secure recovery and safe login error envelope | Application ID alone cannot authorize; no normal Owner login before review and successful provisioning; no token/profile overexposure |
| V11-DES-04 | User/Facility/Operations/Payment architects: specify durable provisioning keys, outcome lookup, event versions, retries and readiness mapping. See [additional-site publication](#mvp-gap-04--additional-site-publication-workflow). | One tenant/site per accepted proposal; pending/failed/unknown outcome visible; approval and notification cannot imply opening |
| V11-DES-05 | Operations + Payment + QA: specify separate yearly policy keys, defaults/bounds, financial examples and calendar boundaries. See [yearly commercialization status and acceptance](#v11-des-05--yearly-passes-q05). | Twelve calendar months; at most one yearly period ahead; unchanged monthly maximum three prepaid periods; no invented yearly refund rate/renewal default |
| V11-DES-06 | User + QA: consistent email normalization and immutable initial rejection enforcement | No repeated initial Partner registration using rejected email; re-enable cannot reverse rejection; additional-lot Draft as new unaffected |
| V11-DES-07 | User + Notification/Audit: agree revision-bound review/notification payload and delivery reconciliation | Approval with modifications message; delivery retries retain committed result and do not repeat provisioning |
| V11-DES-08 | Operations discovery + Facility + Payment + FE: settle request parameters, source/freshness and interval estimate contracts | MapTiler geographical discovery, manual/current origin, filters, current tariffs vs interval totals, external directions; unsourced ETA deferred |
| V11-DES-09 | Facility + Operations + FE: implement same-lot batch deactivation validation/version guards | Explicit descendants/dependencies, all-or-nothing mutation and per-item errors; FE multi-select |
| V11-DES-10 | User + Operations + retention owners: coordinate vehicle soft removal and active-dependency checks | Retained binding/visit history; removal is not transfer approval; retention controls cleanup |
| V11-DES-11 | User/security + deployment maintainer: enforce sole seeded Admin protections and fixed role assignments | No Admin registration/role-management endpoint, self administrative lock/disable/delete denied, auth lockouts preserved; controlled maintainer recovery |
| V11-DES-12 | PM + database teammate + service owners: plan development reset **only after docs review approval and schema/seed/application alignment** | Target environment/database names, responsible named teammate, reviewed reset/seed script paths/versions and execution date all **TBD before execution**; no reset authorized/executed by this task |

Track implementation commit/build and QA evidence against the [decision matrix](../../01-requirements/requirements-traceability/v1.1-decision-coverage.md). Jira is unchanged. The selected development transition replaces migration/grandfathering of invalid development applications; secure runtime credential recovery remains required independently.

## Future exclusions explicitly preserved

- Additional provider-hosted card channels remain FUTURE. SEC-01/SEC-02 approved self-service MFA and Admin-assisted recovery with separate delivery. See the November delivery status below for UC-AUTH-06.
- Real sensors/cameras/barriers/readers and MQTT adapters; full offline cached authorization and durable offline replay.
- Product simulator UI (isolated QA fixtures remain current).
- Guaranteed monthly capacity/slot plans, sales caps/queues/slot activation, transfers/suspension/automatic extensions or renewal charging.
- EV charging and automatic mixed-category area conversion; exact vehicle-size automation unless separately approved.
- Event/holiday/demand pricing, personalized/model ranking, per-slot multi-frame AI, forecasting and anomaly detection.
- Production HA/clusters/24-hour on-call SLOs; Kafka; optional Redis scale-out is not mandatory local acceptance.
- R2 migration/dual-provider writes, dedicated Search/AI extraction and advanced knowledge CMS.
- Revenue payment-method breakdown, retention/geographic/user-pattern analytics.
- Exit quote/clearance/requote is an inactive superseded proposal, not a scheduled future commitment.

## Original review registers — retained for exact lineage

The following source rows include historical alternatives and recommendations. Use the current disposition above and latest confirmed contracts; an old OPEN does not demand a new PM decision and a recommendation is not implemented evidence.

### 28 November MVP implementation and delivery

- **UC-AUTH-06:** CONFIRMED MVP — INCOMPLETE · presentation DEFERRED until after the final presentation · acceptance NOT RUN. Self-service authentication, MFA and backup-code recovery retain separate scope under SEC-01/02.
- **Financial appeals and fine-aware checkout:** Approved requirements and architecture, implementation and acceptance pending. The [service-owner handoff](../handoffs/2026-11-28-mvp-service-owner-handoff.md) records Operations fine identity and durable cutoff, Payment attribution, appeal and checkout integration, and readiness gaps. My Parking Session and new ownership predicates remain deferred.
- **Facility-failure visibility:** The same handoff tracks the reservation read projection and frontend gap separately from MVP-GAP-05 lifecycle writers.
- **Admin and fixed-role adoption:** The handoff tracks legacy permission implementation and the scoped Admin action, audit and SignalR verification gaps.

## 6. Every tester deferred item

“Preserve closure” below means the underlying business choice is already confirmed; implementation details can still require acceptance criteria. This review does not reopen it or mark unapproved proposals closed.

| TESTER-DEF | Recommended resolution | Alternative: benefit / cost | Impact and scope risk |
|---|---|---|---|
| 01 Lifecycle | Retain baseline states including NO_SHOW; publish transition table with actor, guard, side effects and race result. Refund/reallocation are separate lifecycles. C-09 late success needs an explicit conditional recovery path. | Add a state for every failure: more visibility but state explosion. | **Critical:** Payment, arrival, cancellation, capacity. Do not confuse EXPIRED with NO_SHOW. |
| 02 Allocation | Persist reservation/session-owned allocation revisions; preserve requested preference and history. | Derive assignments on read: fewer rows but poor audit/reallocation reproducibility. | **High:** schema, maps, conflict evidence. Current allocation alone cannot explain historical fulfillment. |
| 03 Backup assignment | Represent resource coverage and protection in the same compatible claim ledger; identify which units cover which commitments. | Global scalar reserve: simpler but cannot prove compatibility or prevent double consumption. | **Critical:** all ordinary booking modes/visits. Available-only monthly rights add no reserved unit; occupation counts once. |
| 04 Reallocation | Separate Driver request from system action; default two Driver requests within configured bounds. **CONFIRMED:** count accepted submitted requests, not transport retries/invalid payloads; record rejections and outcome. | Count only successful moves: friendlier but unbounded requests; count every click: simpler but penalizes retries. | **High:** UI, policy, audit. System recovery must not consume Driver allowance. |
| 05 Physical transitions | Define available/occupied/unknown/maintenance/unavailable transitions; preserve occupancy as an independent fact when maintenance/closure occurs. | One exclusive status field: simpler display but can hide an occupied vehicle. | **High:** Parking/session/schema. Unknown cannot expire automatically into available. |
| 06 Lost capacity | Block new claims/admission, retain affected entitlement, attempt compatible reallocation, then explicit unfulfillable/refund path. | Immediately cancel all affected claims: simpler but contradicts preservation and harms users. | **Critical:** accepted rights survive a slot becoming unavailable until resolved. |
| 07 Policy hierarchy | Null/unset inherits; zero is an explicit value only where allowed; optional enable flag; lower scopes cannot exceed bounds; booking context resolves/snapshots policy. | Flat site settings: easier but drops hierarchy. | **High:** all domains. Booking context is not a Driver privilege to override policy. |
| 08 Policy catalogue | One catalogue of key/type/unit/owner/scope/default/bounds/override/effective version. Preserve confirmed defaults and mark all others proposed. | Scatter defaults in SQL/UI: fast but causes drift. | **High:** configuration/tests. Missing required policy should fail validation rather than acquire a hidden default. |
| 09 Refund policy | **CONFIRMED:** Owner-configurable versioned rates by reason/lot; Operator ordinary appeals, Owner escalations/monthly cancellation; no monetary approval threshold in MVP. | Rate defaults and time bands confirmed in §16.2; remaining override bounds must be specified. No new penalty authority. | **Critical:** accepted terms preserved; approval is not payout; pricing errors use correction workflow. |
| 10 Conflict policy | Fixed tested resolution order with configurable permitted thresholds/options; explicit Operator escalation. | Owner-authored scripts/workflows: flexible but much larger validation/security scope. | **High:** allocation/refunds. Configuration must not permit impossible admission. |
| 11 Backup configuration | Separate fixed backup inventory from dynamic protection coverage, with explicit activation/release and conversion to occupancy. | One shared emergency/backup counter: simpler but obscures rights and double accounting. | **Critical:** capacity/visits; available-only monthly rights add no guarantee; emergency priority is not additional physical capacity. |
| 12 Late payment | Preserve C-09 closure: reattempt atomic ordinary claim if free, otherwise reconcile/refund losing paid attempt. | Always reject late money would simplify state but contradict confirmed behavior. | **Critical:** monthly strict A<H is deliberately different. |
| 13 Late-created booking | On confirmation after allocation time, run allocation immediately and idempotently; scheduler uses same command. | Wait for next scheduler pass: simpler but temporary undefined fulfillment. | **High:** payment/allocation timing; no allocation before entitlement qualifies. |
| 14 Pending/protection | Preserve C-04/C-06: active payment hold consumes availability; confirmed protection is separate. Convert claim category atomically. | Deduct both simultaneously: conservative but wrong double deduction. | **Critical:** publish exact boundary-time cases and counter definitions. |
| 15 Simultaneous arrival | Preserve Operator tie-break under C-18; capture candidates, actor, reason and selected outcome. | Automatic ID/timestamp tie-break: deterministic but changes confirmed authority. | **High:** gate/audit; arrival and payment ranking are not interchangeable. |
| 16 Refused alternative | Allow refusal. **CONFIRMED:** compatible in-scope alternative refusal follows published voluntary-cancellation policy; no feasible conforming alternative follows facility-failure policy. | Always full refund: simpler/customer-friendly but raises cost. No refusal: simpler but poor user control. | **Critical:** mandatory vehicle/accessibility/promised-facility compatibility is confirmed; apply the confirmed five-minute default and avoid punishing objectively unusable offers. Offer expiry must not hold two resources indefinitely. |
| 17 Multiple affected | Queue all affected arrived claimants and feasible resources; apply established priority and Operator ties without displacing occupied/unaffected users. | Pairwise fixes: quick but unstable/fairness problems with three or more. | **High:** allocation/UI; define priority recomputation after each resolution. |
| 18 Guest/walk-in | **CONFIRMED:** account-free walk-in retained; nighttime rates depend on category/location/time, not account status. Active monthly coverage includes ordinary day/night parking. | Guest-only overnight surcharge is superseded. | **Medium:** separate identity, visit type and coverage; no charging/service fees included in monthly MVP. |
| 19 Terminology | One glossary: reservation entitlement, claim, allocation, physical arrival, session, occupancy, payment and fulfillment. | Per-service synonyms: locally easy, integration ambiguity. | **Medium:** all contracts; a paid reservation is not occupied capacity. |
| 20 Arrival event | Authorized Operator records verified gate arrival with event ID, source, actor, occurred/received times and evidence. Arrival at or before cutoff is confirmed timely; no-show only after cutoff without authoritative timely arrival. | Client GPS arrival: convenient but insufficient operational proof. | **High:** NO_SHOW/conflict races. Late reported events need controlled adjudication, not arbitrary backdating. |
| 21 Operational issues | **CONFIRMED:** REPORTED → IN_REVIEW → RESOLVED → CLOSED; scoped assignee, evidence and action history. | Full helpdesk remains unnecessary; transition guards still require specification. | **Medium:** EVIDENCE_PENDING and escalation are attributes, not proof of resolution; see §14.7. |
| 22 Violations | **CONFIRMED:** SUSPECTED → IN_REVIEW → CONFIRMED or DISMISSED; human review and limited consequences in §14.7. | No automatic fine, ban, towing or government reporting inferred from confirmation. | **High:** applicable published fees and corrections remain separate financial decisions. |
| 23 Appeals/support | **CONFIRMED:** appeal SUBMITTED → IN_REVIEW → ACCEPTED/REJECTED; support OPEN → IN_PROGRESS → WAITING_FOR_CUSTOMER → RESOLVED → CLOSED. | Escalation separately recorded; refund lifecycle remains independent. | **High:** ordinary appeals Operator; escalations/monthly cancellation Owner; plate binding disputes Admin. No monetary approval threshold. |
| 24 Emergency | Permission-gated audited release/action, affected-resource marking and recovery. Record actual departure separately and retain unsettled money. | Automatic forced relocation/admission: operationally impossible in some cases. | **Critical:** emergency does not erase debt or occupied capacity. |
| 25 Pricing | Preserve Owner time-block MVP and confirmed B02 ownership; apply confirmed B03/B04 and publish executable examples for midnight, free boundary, nearest-1,000-VND half-up rounding, monthly overlap and the restored per-session free rule. | Event/holiday/demand engine: extensible but explicitly future. | **Critical:** C-08 closes feature scope, not all arithmetic. |
| 26 Recommendations | Preserve deterministic backend ranking plus explanation and all options accessible; add tie/fallback fixtures. | Personalized ML: potentially useful later, needs data/consent and changes C-17. | **Medium:** close business scope; keep model-based future. |
| 27 Performance | **CORE TARGETS CONFIRMED:** 20 concurrent users, 50-user short burst, core read/write p95 ≤500 ms excluding provider work. | Approved recipe: §16.7; actual machine and endpoint/data mix still need to be recorded. Ten-minute steady run and one-minute burst are confirmed. | **High:** targets not measured; define endpoint/error mix and separate upload/AI/payment budgets. |
| 28 Reliability | **CONFIRMED:** restart recovery ≤5 min and tested backup/restore. Recommended: preserve acknowledged local transactions/recovery intents across ordinary restarts. | Daily backup, restore ≤30 min and backup RPO ≤24 h are now CONFIRMED (§16.7). | **High:** backup loss tolerance differs from crash durability; restore objectives must not disguise ordinary-restart loss. |
| 29 Scale | One instance per necessary service; one local PostgreSQL server may host separate DBs/credentials; document later horizontal scaling. | Cluster now: more realistic operations, higher laptop/team cost. | **Medium:** multiple DBs on one server still require API boundaries and ownership. |
| 30 Infrastructure | **CONFIRMED:** RabbitMQ + MassTransit; MQTT device scope; Kafka deferred; Redis optional. SignalR is confirmed for Operator occupancy/gate/slot, 3D, Admin user-management/approval and notification-bell views. | Polling is the live-view alternative; broker selection is settled. | **High:** none is the authority for capacity; clients recover current state after missed updates. |
| 31 Operations | Health/readiness, correlation IDs, redacted structured logs, money/capacity/audit events and recoverable failed work. Production on-call/SLOs labeled separately. | Full 24/7 operations: costly and not meaningful for local demo. | **High:** C-20 retention still applies to design; synthetic time tests can verify expiry logic without claiming years of operation. |
| 32 AI/LPR targets | **Detailed evaluation deferred after v1.0 (§16.8).** Later evaluate a named model/version on permitted labeled representative data. Historical unapproved threshold proposal: >90 eligible for automated matching, ≤90/manual or invalid result requires review; high-confidence mismatch still stops automatic passage. | ≥90 changes equality; fully manual fallback reduces reliance but does not demonstrate model accuracy. | **High:** scores are not calibrated probabilities by definition. Existing 98%/95% targets cannot silently become achieved or be lowered. Record revised gates if approved. |
| 33 IoT scope | Preserve C-15 fixture-only hardware integration; keep scoped device records/permissions needed by FR-LOT-05. | Real camera/sensor integration: new hardware/security workload. | **Medium:** virtual inventory is not proof of live telemetry. |
| 34 Observation conflict | **CONFIRMED:** uncertain/unsuccessful LPR needs manual review; conflicting observations cannot automatically free occupied capacity. Assigned Operator correction retains reason/history. | Core observation ordering/staleness need specification; detailed LPR confidence equality/integration is deferred after v1.0. | **High:** recognition correction does not transfer global vehicle binding. |
| 35 Gate | Define separate simulated authorize/open/entry/departure events and idempotent operational commands; no real adapter promised. | Real gate adapter: greater realism, additional physical safety and reliability scope. | **High:** LPR result or SYNCED_TO_PARKING is not proof of entry/departure. |

For the confirmed core local targets and remaining proposed test details, record hardware and reserved resources, service build, database size, image sizes, workload mix, warm-up, percentile calculation and external dependency mode. Real-provider, sandbox-provider and deterministic-fixture results must be labeled separately.

## 7. Every architecture deferred item

| ARCH-DEF | Recommendation | Alternative: pros / cons | Impact and future conflict |
|---|---|---|---|
| 01 Boundaries | **CONFIRMED — SB-01:** six deployable services in §1.1, with domain-owned data/policies and internal capability modules. | Historical unselected alternatives: session ownership in old Parking/Facility; one service per operational capability. | **Critical:** ownership resolved; API/schema/repository migration remains OPEN. |
| 02 Chatbot | **CONFIRMED:** Assistant module and conversations in IoT & Recognition; no separate mandatory deployment. | Dedicated AI deployment is future extraction only. | **Medium:** tool categories, Gemini/OpenAI provider direction and Admin-only knowledge publication are confirmed; exact schemas/models/integration/evaluation are deferred after v1.0 (§16.8). |
| 03 IoT/LPR | **CONFIRMED — SB-01:** one IoT & Recognition deployment with separate device/observation and recognition/evidence modules. | Separate deployments retained as an unselected/future alternative if justified. | **High:** observations never grant gate/admission/payment authority. Device-free image direction is retained; detailed input/provider/integration/evaluation contracts are deferred after v1.0; real IoT remains deferred. |
| 04 Search | **CONFIRMED:** Search/discovery module in Operations, consuming Facility and Payment contracts/projections as needed. | Independent Search deployment is future extraction only. | **Medium:** ranking fixtures, freshness and query contracts remain design work. |
| 05 Availability | **CONFIRMED — SB-01/B01:** Parking Operations owns authoritative bookable/admission availability and all competing operational claims/visits. | Facility-based authority and separate Capacity deployment were not selected. | **Critical:** query freshness, observation reconciliation and capacity-change implementation remain OPEN; protocol direction is confirmed; all consumers use the same authority. |
| 06 Pricing | **CONFIRMED — SB-01/B02:** Payment & Pricing owns tariff/pricing/financial rules; all unrelated policies stay with their business domains. | Facility tariff authority, separate Pricing deployment and centralized global Policy service were not selected. | **High:** B03/B04 and immutable accepted-version principles are confirmed; remaining policy bounds and detailed contracts need specification; §16.1–2 settles the stated defaults. |
| 07 Auth | **OWNERSHIP CONFIRMED:** User & Access owns identity/authentication/current grants; consuming services enforce applicable resource access. | Gateway-only authorization remains unsuitable; the 2026-11-04 ADR selects local TOKEN validation and async Account-current REQUEST. Distributed authorization projections remain deferred. | **Critical:** gateway/service protocol and session/revocation implementation remain to specify. B08 token parameters and all-role email/phone OTP-login scope are confirmed in §16.5; SEC-01/02 makes TOTP current MVP; protected actions follow the 2026-11-04 freshness matrix with local resource/security safeguards. |
| 08 Events | **PRINCIPLES CONFIRMED:** owner publishes outcomes; origin durably captures important audit facts, Notification & Audit projects them asynchronously; notification failure does not undo business state. | Fire-and-forget and synchronous central audit prerequisite were not selected. RabbitMQ + MassTransit is CONFIRMED; MQTT device scope and Kafka deferral retained. | **High:** event schemas, publisher/consumer matrix, delivery attempts and deduplication/replay remain OPEN. |
| 09 Consistency | **PRINCIPLES CONFIRMED:** local Operations transactional invariants; HTTP/OpenAPI immediate requests and durable outcomes; one coordinator per workflow, no synchronous cycles. | Distributed transactions or eventual-only competing capacity decisions were not selected by this handoff. | **Critical:** individual coordinators, timeouts, pending/unknown/compensation and reconciliation contracts remain OPEN. |

Architecture alignment: SB-01 supersedes old SA-21 session placement and selects Payment-owned tariffs. The ownership guide confirms Search in Operations, Assistant/conversations in IoT & Recognition, General Support in Notification & Audit, Operations occupancy/credentials and domain-owned reporting. Monthly remains split by rights versus money, now available-only. RabbitMQ + MassTransit and core local targets are confirmed. SA-20 remains editorial: three retries after initial attempt means four total; UNKNOWN requires reconciliation. Unselected detailed policies and provider/model choices remain open.

## 8. Every AI dependency / unconfirmed AI implementation choice

**12 October disposition:** retain confirmed general directions; detailed tool/provider/LPR contracts, integration and evaluation below are post-v1.0 work under §16.8. They are not blockers to publishing the requirements baseline. No historical score/accuracy proposal is newly approved.

| AI-DEP | Proposed decision | Alternative and benefit / cost | Impact, affected parties and remaining gate |
|---|---|---|---|
| 01 Intent scope | **CONFIRMED:** FAQ, search, authorized reads and reservation preparation; normal UI confirms domain commands. Cancellation/refunds/security changes open ordinary screens. | Broader autonomous conversational writes not selected. | **High:** exact endpoint allowlist and negative tests remain; ordinary application capabilities are not removed. |
| 02 API/security | Versioned tool schemas over domain APIs, user identity propagation, resource authorization, bounded responses, timeouts, idempotency and result lookup. | Direct database tools: faster prototype but breaks boundaries and authorization. | **Critical:** cross-account negative tests; model output is never a permission grant. |
| 03 Discovery | Availability from B01 authority, price/terms from B02, freshness/version/requested-versus-allocated distinctions. | Cached static facts: cheap but misleading for booking. | **High:** stale output may be displayed with warning; mutation always revalidates. |
| 04 Confirmed writes | Bind explicit UI confirmation to exact terms and command; changed terms require reconfirmation; normal payment checkout follows. | Free-text “yes” without bound terms: easy UX but ambiguous authorization. | **Critical:** duplicate, unknown, expired and stale-form scenarios; no LLM-side rule engine. |
| 05 Knowledge | **CONFIRMED:** Admin-only publication authority; Admin/dev team maintains simple versioned approved configuration. Live values from APIs; exclude unresolved proposals. | Advanced publication lifecycle and Owner content-submission workflow outside MVP. | **High:** no new Developer business role; content version/scope/publication evidence required, not a CMS. |
| 06 Provider/data | **CONFIRMED DIRECTION:** Gemini and OpenAI; provider adapters and bounded execution. Detailed chatbot document may follow v1.0. | Exact models, routing/fallback, data sharing and budgets are explicitly post-v1.0 design/acceptance work (§16.8). | **High:** provider direction does not authorize unrestricted personal-data transfer or prove integration complete. |
| 07 Human support | **CONFIRMED:** asynchronous support tickets in N; lot issues to assigned Operator, account/platform and global plate disputes to Admin. | Live staffed chat not selected; support hours/response targets remain to declare. | **Medium:** acknowledgement is not resolution; transfer only authorized context. |
| 08 LPR | Device-free image contract, raw/canonical plate, result category, confidence scale/model version, audited correction and separate passage events. | Device-dependent recognition contract: convenient for future telemetry, blocks device-free image-upload MVP even within the approved combined host. | **High:** recognizer/dataset and threshold equality are deferred after v1.0; neither fixtures nor confidence alone prove recognition accuracy. |
| 09 Evaluation | Named Vietnamese/English task suite, authorization/prompt-injection/error fixtures, latency/cost budget and separately measured LPR evaluation. Use deterministic replay for demo regression; label production shadow/A-B practices separately. | Keep all original AI gates locally: stronger evidence, potentially larger experiment/data burden. | **High:** QA/team approval required for changed thresholds; safe fallback must remain available. |
| 10 Future AI | Retain personalized ranking, camera occupancy, forecasting and anomaly detection as future with separate data/consent/response plans. | Implement now: richer demo, conflicts with approved scope and available evidence. | **Medium:** not prerequisite for FAQ, deterministic search or confirmed reservation assistance. |


## Additional original exclusions retained

Native mobile app; autonomous-vehicle integration; loyalty points; national digital-map integration; full complaint/ticketing suite beyond the approved minimal asynchronous cases. Source promotional notification category is retained without introducing a promotions engine.

## RC3 / PAY-01 implementation disposition — approved 13 October 2026

| Work | Disposition | Completion evidence |
|---|---|---|
| payOS QR adapter | Current MVP, first implementation priority | Controlled low-value production collection/reconciliation; signed webhook and query behavior; actual build/evidence. NOT RUN. |
| Native VNPay | Retained separate planned option; may be simulated/deferred if resources are insufficient | Mode explicitly declared. No separate sandbox adapter is required by PAY-01. |
| Native MoMo / ZaloPay | Retained separate planned options; existing deterministic fixtures remain | Native integrations unfinished unless supported by actual evidence. payOS scanning does not close native integration work. |
| Payer-app compatibility | Verify before advertising any app as supported | Exact app/version/flow and successful payOS transaction evidence; not a native-provider completion claim. |
| Refund execution | Current financial requirements retained; provider capability validation pending | Original-route support, eligible recipient correlation, actual payout proof and unknown-outcome reconciliation. Separate payout service is not automatically accepted as equivalent. No new manual online-refund workflow approved. |
| Technical configuration | Implementation/design review pending | Merchant/payee mapping, credentials, provider limits, test budget/amounts, timeouts/reconciliation scheduling, SDK/API version and callback hosting. No invented numeric business defaults. |

Do not downgrade money/capacity/refund requirements because a native provider is deferred. If the approved payOS acceptance or required refund execution cannot be demonstrated, record the concrete blocker under PM-04; do not claim completion from fixtures.

## Authorization implementation and deferred work — 2026-11-04

The [ADR](../../02-architecture/architecture-decisions/authorization-freshness-and-current-access.md) and [matrix](../../01-requirements/srs/authorization-operation-classification.md) approve freshness, CQRS and numeric retry defaults. This supersedes older registry language leaving global live-lookup/projection selection open. Local UserService security/factor versions remain; distributed AccessVersion is deferred. Existing Payment business-attempt limits remain distinct from Saga middleware budgets.

| Item | Status / owner | Exit criterion |
|---|---|---|
| Runtime adoption and actor adapter | OPEN implementation; affected service owners | Inspect current local/auth implementations, preserve UserService local security guards, map real claims, migrate scoped behavior and demonstrate tests. |
| Six REQUEST families | APPROVED direction; Operations with User/Payment/Facility as applicable | Explicit API/Saga contracts, pending observation, allowed speculation/limits, join/gates, cancellation, attempts, retry overrides, idempotency/status, revocation race, pivot/compensation and manual review. |
| Reservation capacity holds and state machine | DEFERRED design; Operations | Explicit decision on pre-ALLOW holds, TTL/quota/isolation, authority and late/unknown cleanup. Existing payment hold does not approve speculative capacity. |
| Gate/checkout safety and invocation paths | OPEN use-case design; Operations/IoT/Payment | Distinguish real user, operator and machine origins; never strand exit on Account lock or erase obligations; define safety/authority exceptions. |
| Modify/reschedule and existing plan lifecycle mapping | OPEN use-case detail; Operations | Map real supported commands; no feature introduced by a classification row. New plan registration REQUEST; existing renewal/change/cancel TOKEN initially. |
| Broker trust and operation-status contracts | OPEN implementation/design; owning services | Trusted publishers/consumers, attempt correlation, durable idempotency and authoritative reconciliation or explicit manual review. No invented endpoint. |
| SignalR revocation UX | APPROVED direction; User/FE | Backend-targeted notification after security commit; safe forced logout and missed-delivery tests. Exact wire contract remains design work. |
| Stronger freshness/session continuity | DEFERRED | Separate approval for COMMIT/general WORKFLOW, exact-session reference/AccessHandle, AccessVersion or distributed authorization projection. |
| SignalR scale-out | DEFERRED until scaling | Backplane/managed service or equivalent design when multiple instances require it. |

Acceptance is [NOT RUN](../../04-testing/requirements-traceability/authorization-freshness-scenarios.md). Approved numeric policies are starter defaults, not measured SLOs; implementations document justified overrides and measured evidence.

### AV-21 operational follow-up

MVP headroom is advisory. The mandatory AV-E1b guard proposal is withdrawn. A future Operator warning, acknowledgement or override requires separate design approval. Turnaround fee treatment, grace periods and settlement remain open. Record actual parking independently. Allocation handles compatible recovery or definitive cancellation after a restriction or conflict. Wrong-parking fines require separate decisions on causation, legitimate earlier occupancy and unsuccessful recovery. No headroom value initiates these workflows. Negative public presentation and the Facility-composed resource view await contract review. [AV-21 decision](SPARK-272-Architecture-Decisions-v0.7.md)
