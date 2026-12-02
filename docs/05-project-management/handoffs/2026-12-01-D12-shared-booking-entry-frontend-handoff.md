# SmartParking — D12 shared booking entry handoff for frontend

**Date:** 1 December 2026\
**Approved by:** Technical Lead\
**Recipient:** Booking frontend owner (`BookingFlow`, `DriverDashboard`)\
**Integration partner:** AI Chatbot / Assistant owner (IoTService)\
**Status:** Q4 / D12 approved for the bounded frontend implementation below.\
**Target:** Finish before 3 December 2026 for integration and the 4 December demo.

## 1. Technical Lead request

The Technical Lead approved full D12 from `chatbot-demo-plan.md`. Provide the chatbot with **a shared entry point that opens the existing booking form by `siteId` with optional prefill**.

Keep this integration small. Prioritize a working, correct booking journey for the demo. Use the simplest mechanism supported by the existing architecture. Defer persistence, extensive hardening and qualification if they require substantial infrastructure. Preserve authorization, account isolation and business correctness.

The intended journey is:

1. The Driver searches through the chatbot using canonical Operations public discovery.
2. The user explicitly selects a real facility and reviews the intended booking details.
3. The user chooses to open the booking form.
4. The shared frontend entry resolves the actual facility by `siteId`, opens the existing `BookingFlow` and prefills valid fields.
5. The user supplies missing information, selects an actual CAR slot, obtains a quote and confirms through the existing flow.
6. Operations guarded admission and the existing Payment workflow execute the transaction.

Opening the form creates no reservation, hold or Payment order.

## 2. References and baseline

Repository: `Quangthm/Mock-Project-Smart-Parking`.

| Item | Baseline at the last review |
|---|---|
| Official develop (PR #122 merge) | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` |
| Chatbot branch | `cleanup-ai-chatbot` |
| Chatbot HEAD | `e44aa655b6a881de15ea4460dcf84f81cc93bb40` |
| PR #103 | Open, draft and unmerged. Develop ancestry verified. |

D11 was satisfied at the Git ancestry level. The SPARK-272 feature branch is no longer a dependency. Do not independently merge, cherry-pick, rebase or switch to a teammate’s branch. Verify the actual FE branch, HEAD/upstream and worktree before implementing. The table records the last independently verified review.

Applicable references:

- `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md` — D01, D03, D12, B01–B07.
- Use the [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) and [public parking-search specification](../../03-design/api/SPARK-272-parking-search.md) for availability. A real selected site and permitted prefill enter D12. Fresh slot identity and a guarded reservation quote/admission remain mandatory. Navigation-only fallback remains available when genuine resolution is unavailable. Counts or intent create no entitlement.
- `docs/03-design/api/SPARK-272-parking-search.md`.
- `SPARK-273-Architecture-Decisions-v0.8.md` and `2026-11-18-SPARK-273-reservation-contract-amendment.md`.
- SPARK-276 and applicable frontend integration handoffs, root and scoped `AGENTS.md` files, and the SmartPark Coding Skill.
- The 1 December chatbot handoff for Q1–Q5/C-D14/C-D15, especially Q4.

The latest Technical Lead decisions take precedence. Historical architecture cannot reinstate zone/capacity booking or QuoteVersion.

## 3. Ownership and integration boundary

| Component | Owner and scope |
|---|---|
| Search intent, search cards, user-selected siteId | Chatbot owner, consuming the public Operations API. |
| Temporary booking intent | Chatbot owner. Client-side review with a 15-minute lifetime. |
| Shared booking entry, lot resolution, form state | Booking FE owner. |
| Actual registered slot identities / structural evidence | Facility-owned approved contract. |
| Canonical availability, quote, admission, entitlement | Operations. |
| Identity/owned vehicles | UserService. |
| Financial execution | Payment. |

Chatbot reads data and prepares intent. BookingFlow belongs to the Booking FE owner. Keep Operations, Facility, UserService and Payment business behavior intact. If an approved existing source supplies the required data, the entry can proceed independently of AV-E2c.2/AV-22/AV-24, Facility migration and motorcycle qualification.

## 4. Minimum source preflight

Inspect the actual source for:

- `BookingFlow`, `DriverDashboard`, `FindParking`.
- Existing booking form types, state, navigation and open-form callers.
- Existing `ParkingLot` resolution, actual slot selection, quote/admission callers.
- UserService vehicle integration, authenticated Driver session, logout/account switch/login transition.
- Shared files that require coordination with chatbot (`assistantBookingPreview.ts`, the chatbot entry invocation and any necessary shared frontend types).

The chatbot teammate reported that `FindParking` uses the legacy `/api/discovery` and `mapDiscoveryLot` constructs slots from `availableCount`. The reviewer had not traced all FE callers at that review. Verify the actual source and identify an approved source that resolves the real lot by siteId.

**An aggregate availableCount supplies no slot identities.** Never use generated slots for booking or fabricate a `ParkingLot` or slotId. If no approved source supports lot resolution and slot selection, report the exact dependency immediately so the Lead can coordinate with its owner. Do not create an endpoint or duplicate data authority.

Identify the exact affected files and regression coverage before editing. A new comprehensive plan is unnecessary.

## 5. Shared entry contract (semantic proposal)

This example defines the approved interface semantics. The route, prop, event and storage mechanism remain implementation choices.

```ts
type BookingEntryIntent = {
  siteId: string
  vehicleType: "CAR"
  vehicleId?: string
  startAt?: string
  endAt?: string
}
```

| Field | Meaning and validation |
|---|---|
| `siteId` | Required. Use the actual public site ID selected from canonical search. Resolve the actual facility by ID. A lot name cannot establish identity. |
| `vehicleType` | CAR only for the reservation MVP. |
| `vehicleId` | Optional. Use an actual owned CAR vehicle ID selected by the user. Revalidate and return to normal vehicle selection if it is no longer valid. |
| `startAt`, `endAt` | Optional offset-aware times requested by the user. Apply existing form validation. Never invent endAt. |
| UX creation/expiry metadata (if needed) | Supports the temporary intent lifecycle only. It does not establish a hold or quote deadline. |

Derive the actor from the existing authenticated session. Never trust a supplied Account ID or accept quote, amount, deposit, availability, slot assignment, entitlement or payment state as authoritative prefill.

Agree on the exact entry interface and success/failure behavior with the chatbot owner immediately. Prefer existing navigation or component/form state. The task does not authorize a global event bus, router framework, state management package or session infrastructure.

## 6. Implementation scope

### Shared entry

Provide one reusable entry for normal discovery selection and chatbot-assisted booking. Integrate directly with the existing `BookingFlow` and reuse its form and state transitions. Keep the existing FindParking design and booking workflow.

- Resolve the actual facility by siteId through an existing approved source.
- Open the existing form only after an explicit user action.
- Prefill only valid optional fields. With siteId alone, the user can complete missing fields in the form.
- Report an unresolved or unavailable site or an invalid category. Never silently substitute a site.
- If the vehicle or time is no longer valid, use normal validation and user selection. Never silently replace either value.
- Select slots using actual registered identities and the existing approved flow. Never derive slots from `availableCount` or treat public capacity as guaranteed.

### Preserve SPARK-273

BookingFlow owns actual CAR slot selection, fresh quote acquisition and review, explicit confirmation, the reservation request and the payment flow. Keep the immutable QuoteId-only offer. Do not reintroduce QuoteVersion. Operations decides admission, holds and entitlements. Payment decides settlement.

Opening the form or receiving prefill must never create a reservation, hold, order or payment mutation. Never auto-submit after login or prefill. Preserve deposit, quote validity, conflict, timeout and expiry behavior. A search estimate cannot serve as a binding quote.

### Temporary intent and authentication

Under D03 the client-side intent has a 15-minute UX lifetime, independent of any reservation hold or payment deadline. Rendering or retrying cannot renew it. Expired intent requires user review and revalidation. Prefer existing navigation/form state. The demo need not persist the intent across reload. If the draft is lost, the user re-enters it.

Isolate data on logout and account changes. If Guest transition is enabled, require authentication before personal reads or booking. After login, revalidate site, intent and vehicle and require user review and explicit confirmation. Never transfer authenticated vehicle IDs between accounts. Keep GPS and vehicle IDs out of public URLs unless necessary. Do not introduce a DB draft, scheduler or background expiry.

## 7. Fallback if full D12 misses the demo

Full D12 remains the target. Report a blocker as soon as you identify a missing approved lot-resolution source or a lack of a viable integration point.

If the entry misses the demo, the chatbot may use C-lite through the existing `sp:dashboard-nav` to Search Parking and redisplay site/time for reselection. Label the CTA “Go to Search Parking” (localized example: “Đi tới màn hình tìm bãi”). Use “Open booking form” (“Mở form đặt chỗ”) only when the form actually opens. C-lite provides navigation only. It supplies no real prefill and cannot pass full D12/B01/B07/Checkpoint C.

Do not replace C-lite with fake slots, a synthetic ParkingLot, a duplicate quote/payment flow or an unofficial contract.

## 8. Outside this task

- Full FindParking redesign, general SPARK-276 completion or broad frontend refactor.
- Facility 3D, AV-22 private availability, future-point W, motorcycle reservation.
- New reservation/discovery/payment APIs, schema, cache, worker, service or infrastructure.
- A new booking workflow, financial behavior or broad state management migration.
- Changes to Operations, Facility, Payment or UserService production code, or global security/configuration changes to bypass a blocker.

Send the exact out-of-scope dependency or contract to the Technical Lead for coordination. Do not expand implementation independently.

## 9. Early handoff to the chatbot owner

Share the following as soon as it is available, before the entire implementation is complete.

| Item | Details to provide |
|---|---|
| Entry identifier | Exact function, event or route and the file/module that exports it. |
| Input type | Actual required and optional fields, validation and UX expiry handling. |
| Auth | Driver session requirements and Guest transition if supported. |
| Resolve source | Approved owner API or FE source for real slots. |
| Success | Existing form opened and fields actually prefilled. |
| Failure | Invalid or unavailable site, vehicle or time, login requirements and expired intent. |
| Invocation | Example with synthetic IDs and the exact chatbot import/call. |
| File ownership | Shared files approved for changes and coordination to avoid conflicts. |

Chatbot calls the shared interface. The Booking owner retains responsibility for BookingFlow internals.

## 10. Demo acceptance gate

Use existing frontend tests and a practical browser walkthrough. New test infrastructure and full production qualification are outside the demo requirement.

| Test ID | Expected behavior |
|---|---|
| B01 | An authenticated Driver selects a genuine CAR site in chat and explicitly opens the existing form. Verify the correct site, valid optional prefill and no mutation on open. |
| B02 (if Guest enabled) | Login precedes personal reads and booking. Review, revalidate and isolate accounts. Never auto-submit. |
| B03 | An expired 15-minute intent or a lost intent requires review and revalidation. It cannot automatically become a valid new draft. |
| B04 | Invalid/unavailable site, vehicle or time and actual slot/quote conflicts use existing validation and error UX. Never fabricate a replacement. |
| B05 | Normal booking without chatbot retains its entry, actual slot selection, quote, admission and payment behavior. |
| B06 | Chat and the entry cannot directly create, cancel, pay, add a vehicle or claim completion. The existing business flow retains explicit confirmation. |
| B07 | The shared `siteId` entry resolves the actual lot through an approved source. Unresolved lots produce an error. Never fabricate ParkingLot/slotId. Cover normal FindParking regression. |

Record actual commands, discovered/executed/pass/fail/skip counts and reasons. Distinguish fixture/component tests from actual browser/stack smoke results. Never mask errors, add temporary skips or count deferred cases as passes. Report the actual evidence level when runtime verification is outstanding. Run the real stack, Docker, database/broker or shared environment only on an authorized target. Obtain separate runtime approval if needed.

## 11. Schedule, report and stopping point

| Date | Deliverable |
|---|---|
| 1 Dec | Complete source preflight, verify the lot-resolution source and agree on the entry contract with the chatbot owner. |
| 2 Dec | Bounded shared entry implementation. |
| 3 Dec | Hand off the invocation, integrate with chatbot, run focused regressions and report full D12 readiness or the blocker/C-lite fallback. |
| 4 Dec | Joint acceptance and rehearsal on the authorized demo target. |

These dates are delivery targets. Report a missing dependency promptly.

In the completion report, include the actual baseline/worktree, exact files added/modified/deleted/retained and rationale, shared entry contract, approved resolution source, supported prefill fields, chatbot invocation, actual tests and normal booking regression, limitations/deferred hardening and full D12 readiness. Claim manual or integration success only for executed checks.

The bounded frontend D12 implementation is approved. Settled decisions require no further approval. Do not independently stage, commit, push, merge, rebase, edit Jira/PR metadata, change credentials or infrastructure, or change another owner’s code. Stop after the handoff and report. The Technical Lead retains final Git, integration, runtime and acceptance authority.
