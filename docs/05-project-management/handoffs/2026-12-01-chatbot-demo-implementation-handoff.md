# SmartParking — AI Chatbot implementation handoff for the 4 December 2026 demo

**Date:** 1 December 2026\
**Approved by:** Technical Lead\
**Recipient:** AI Chatbot / Assistant owner (IoTService)\
**Status:** Q1–Q5, C-D14 and C-D15 are approved within the limits below.\
**Sources at approval:** `chatbot-demo-plan.md` dated 1 December 2026, Chatbot Architecture Handoff v1.1, SPARK-272 v0.9 and SPARK-273.\
**Target:** Complete core functionality before 4 December 2026 and reserve demo day for smoke testing, acceptance and rehearsal.

## AI Chatbot handoff · Demo contract and AV-29 activation

**Priority through 4 December.** Continue Driver-first work against Operations `GET /api/parking-search`, merged in PR #122. D01–D13, Q1–Q5, C-D14 and C-D15 retain the scope below. The teammate proposed `chatbot-demo-plan.md`. This 1 December handoff records the implementation decisions. At review, PR #103 was open and draft at `e44aa655`. D11 was satisfied at the ancestry level. This documentation checkpoint supplies no stack-readiness or demo-journey verification. [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) · [D01–D13 handoff](SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md) · [API by release](../../03-design/api/SPARK-272-parking-search.md)

| Milestone | Assistant work |
|---|---|
| Exact-only demo | Apply D13 at the provider boundary for input, history, repair and fallback. Apply C-D14 to inaccurate or obsolete FAQ content. Use authorized structured GPS/manual/history origins and keep exact locations out of provider requests. Use approved search and deterministic cards, retain the real siteId and open D12 only after explicit selection. Preserve account isolation, authentication and approved local configuration. Support Guest/history/paging only to the extent actually enabled. |
| .2c preparation | Prepare input/output cases for the DTO, validator, card and renderer below. Keep the demo reader exact-only. Activate the six fields only after Operations, Facility, FE, Assistant and QA confirm compatibility on the same release. |
| Later | Operations AV-E2d is implemented and qualified under A15. Genuine .2b producer, AV-22 integration and D08/AV-30.1 retain separate gates. Chatbot uses only public current or paired-interval search and rereads on relevant user request. |

### Consumer changes to coordinate for the contract transition

At the reviewed head, `ParkingAvailability` carries only kind/exact/asOf/reason. `OwnerReadClient.ValidSite` passes `AvailableCount.HasValue` into freshness validation. It therefore rejects a **fresh** minimum-only result even with `availableOnly=false`. When true, another check also requires a positive exact count. The count-bearing branch requires the Operations timestamp to equal availability.asOf, and page validation assumes distance order. `SearchReadTool` packages the summary into a card, and DriverChatbot renders only exact counts. [Assistant DTO](../../../src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ParkingSearch.cs) · [Client/validator](../../../src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/ParkingSearchClient.cs) · [Card payload](../../../src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/SearchReadTool.cs) · [Renderer](../../../FE/src/components/chat/DriverChatbot.tsx)

| Post-transition fixture | Expected validator and card behavior |
|---|---|
| `exact`, 12/12 or 0/0 | Require equal nonnegative integers. Preserve the value on the card and the database evaluation time. The positive filter excludes exact zero. |
| `lowerBound`, null/12 | Fresh with a valid evaluation source. Accept in either filter mode, retain null exact and render “At least 12 spaces available”. |
| `lowerBound`, null/0 | Show “No positive availability confirmed” without the filter. Reject this site in a positive-filter response. |
| `unknown`, null/null | Show “Availability unknown”. Preserve the unknown/stale reason, actual timestamp if available and any valid price. Never infer exhausted capacity. |
| `closed`, exact 0/0 established by Facility | Window observation is in `availability.asOf`, freshness is fresh, the field reason is null and the availability reason is closed. Allow `sourceAsOf.operations=null` only for this provenance. |

Validate types and the presence of both nullable fields, site/category/radius/mode, price, scope, freshness and timestamp provenance. Reject invalid tuples such as `exact 12/8`, stale results retaining counts or an availableOnly page containing minimum 0. Distinguish owner failure from an empty page. Validate order against the **requested sort**: distance ascending, known price ascending or confirmed availability descending. Break ties by distance then siteId. Preserve server order. When paging is enabled, retain effective origin, filters, time, limit and opaque cursor. On 400 `INVALID_CURSOR` discard the cursor and check the query. On 409 `CURSOR_EXPIRED` or `SEARCH_CHANGED` discard old pages and restart at page one with a bounded retry. Use the approved locale for conversational messages and English for new UI labels.

### Refresh and booking transition

Under AV-30.1, Operations processes committed Facility facts, completes local reconciliation or a successful no-op, recalculates current availability for the affected site/category, then hints views with supported subscriptions. Advisory failure preserves the business commit and must never repeat recovery or refunds. An older card may remain visible after a change. Chatbot retains `asOf` and context and makes a fresh read on user request. Do not add chatbot SignalR, a registry, polling or automatic search loops, read Facility occupancy or private Operator APIs, or calculate G/W/B locally.

Chatbot and Driver discovery share D12 with a real siteId and permitted optional prefill. After selection, Booking FE resolves the actual site/slots. The booking flow owns fresh quotes, confirmation and admission. If the entry is unavailable, report navigation-only C-lite and leave full D12 open. A refresh, card or form-open action creates no hold, order or capacity commitment. [Booking FE handoff](2026-12-01-D12-shared-booking-entry-frontend-handoff.md)

**Expected response.** For the demo, send the SHA and authorized configuration, enabled Driver/Guest scope, D13/FAQ containment results, one genuine site-selection journey to D12 or C-lite, and exact-only error/empty results. For .2c, identify the changed files, types and callers, pair each table fixture’s Operations response with its card, show one rejected invalid response, document enabled cursor/sort behavior and provide actual consumer verification. Distinguish fixtures, executed results and unrun cases. Claim readiness only for the release covered.

## 1. Technical Lead response

The approved journey is **ask a question → search for parking → select a site → review the details → open the existing booking form**. Proceed with the approved items below without another overall architecture planning cycle.

Prioritize the working MVP. Simplify or defer nonfunctional requirements that need substantial infrastructure, extensive testing or production qualification. Reuse existing implementation and test infrastructure and keep production hardening outside the demo scope.

Preserve access controls, account isolation, provider data boundaries and business and financial correctness. When effort is excessive, simplify the mechanism or drop an optional feature. Do not duplicate authority, skip ownership checks or return inaccurate business results.

### Approved decisions

| ID | Decision | Conditions and implementation scope |
|---|---|---|
| Q1 | D13 privacy | Implement minimum protection at the provider boundary for input/history/repair/fallback and preserve authorized reads. |
| Q2 | Structured location | Add optional `origin` with backward compatibility. Keep coordinates out of chat text and provider requests. |
| Q3 | Checkpoint B | Driver first, using canonical Operations search. Enhanced search requires the minimum D13 gate to pass. |
| Q4 | Full D12 | Booking FE provides a shared entry by `siteId` with optional prefill. Chatbot prepares intent and invokes the entry. C-lite is a navigation fallback only. |
| Q5 | Local demo configuration | Permit `Assistant__Faq__Pipeline=llm` and necessary read flags in the authorized demo environment. Preserve defaults and production release settings. |
| C-D14 | Outdated FAQ containment | Prepare the C01 publication. If review misses the deadline, keep known inaccuracies out of the enabled FAQ path. |
| C-D15 | Minimum A preflight and priority | Check the necessary contracts, permissions and sources before each slice. Defer nonessential documentation and qualification. |

D01–D13 remain in force. C-D14/C-D15 add demo implementation controls and preserve all earlier business rules.

## 2. Baseline and applicable references

Repository: `Quangthm/Mock-Project-Smart-Parking`.

| Item | Last reviewed baseline |
|---|---|
| Chatbot branch | `cleanup-ai-chatbot` |
| Chatbot HEAD | `e44aa655b6a881de15ea4460dcf84f81cc93bb40` |
| Official develop / merge PR #122 | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` |
| Merge base | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` |
| PR #103 | Open, draft and unmerged. At review, 17 commits ahead, 0 behind, 153 changed paths. |

D11 was satisfied by the ancestry above. No further merge or cherry-pick from the SPARK-272 feature branch is needed. Check the actual HEAD, upstream, index and worktree before editing and preserve unrelated changes.

Applicable documents:

- `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md` covers D01–D13, test IDs and gates.
- `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.9.md` supplied the normative baseline at approval and superseded earlier physical-authority and availability wording. Use the v0.10 record linked above for current decisions.
- `docs/03-design/api/SPARK-272-parking-search.md` gives the current public contract.
- `SPARK-273-Architecture-Decisions-v0.8.md` and `2026-11-18-SPARK-273-reservation-contract-amendment.md` govern reservations, quotes, admission and payment.
- Root and scoped `AGENTS.md` files, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md` and `docs/07-skills/SmartPark-Coding-Skill-v1.0.md`.

The latest Technical Lead decision takes precedence over older wording. Historical annexes cannot override the normative contract.

### Evidence at review

- The reviewer independently checked PR metadata, develop ancestry, v1.1, the public API contract and selected source paths for privacy, adapter validation, paging, Guest dispatch and booking preview. The review did not cover all 153 paths.
- The teammate reported a conflict-free merge `4bbe87c5`, CRLF fix `19995115`, 62 search tests PASS and IoT 1.679 PASS / 0 FAIL / 7 SKIP. These are reported results. The reviewer did not rerun them or certify the live stack.
- The teammate attributed three `operator-provisioning.test.cjs` tests to the FE Owner dashboard. Establish their actual results and impact without assuming pass or fail. Record skip reasons.
- Full FE booking caller coverage, the D12 shared entry, updated provider payload, demo configuration and installed-stack journey had not been verified.

## 3. Scope and ownership

| Owner | Responsibilities |
|---|---|
| Assistant / IoTService | FAQ, intent parsing, validation, authorized read, result cards, temporary intent, navigation. |
| Operations | Public parking discovery, availability engine, quota/policy, reservation/quote/admission, allocation, sessions and actual recorded occupation/location. |
| Facility | Registered site/slot/category, structural eligibility, maintenance/emergency restriction, published infrastructure/model facts. |
| UserService | Identity, actor scope, vehicle ownership. |
| Payment | Tariff/estimate and authoritative financial execution/evidence. |
| Booking FE owner | Shared entry, lot resolution, actual slot selection, BookingFlow and form state. |

Assistant reads and prepares intent (D01). It cannot create, cancel or extend bookings, edit vehicles, create holds/orders, pay, refund or execute Owner/Operator/Admin business mutations. Do not read other services’ databases, create another discovery engine, projection or API, or independently modify Operations, Facility, Payment, UserService or BookingFlow.

Merged public aggregate CAR search can proceed independently of AV-E2c.2, AV-22, AV-24, D08 Facility fact integration and AV-D1/D2. Keep private availability, signed Operator W and future-point W outside the chatbot MVP. Motorcycle search may show catalogue, price and unknown availability. Motorcycle reservations remain unavailable.

## 4. Priorities

| Priority | Deliverable |
|---|---|
| P0 | Minimum A preflight, minimum D13 and C01 containment for enabled FAQ. |
| P1 | Structured origin, Driver search, canonical result cards, real site selection, temporary intent and D12 shared entry. |
| P2 | Guest public search, last-booked-location and contract-compliant pagination, if time permits. |
| After the demo | D04 additional reads, production privacy/security/observability/load qualification, D09 holdout for default rollout, D10 legacy retirement and nonessential documentation. |

Independent parser, adapter and fixture preparation may proceed alongside D13. Booking FE can implement D12 in parallel before all of B is complete. Minimum D13 must pass before enhanced search is enabled. Keep business and ownership checks intact for the demo.

## 5. C-D15 — Minimum Checkpoint A preflight

Before each implementation slice, confirm the actual baseline, files to add/modify/delete/retain, active callers and registrations, owner API/DTO, role and authorization, flags and focused test commands. Inspect provider initial/history/retry/repair/fallback paths before D13, verify the public contract before B, and agree on D12 with the FE owner before wiring it.

Do not repeat all of A. The full API/intent/role matrix, roadmap and nonessential `OwnReservationHosting` cleanup trace can wait until after the demo. Do not independently remove `OwnReservationHosting` or another service’s code.

## 6. Q1 — Minimum D13 privacy protection

### Source evidence and correction

- `ChatHandlers.cs` L148–154 and `GuestHandlers.cs` L92–98 can pass the original message into the knowledge pipeline.
- `KnowledgeChatPipeline.cs` L64–73, L325–342 builds a request from the question, history, articles and computed facts. It takes text from recent turns except those detected by the guard.
- `KnowledgeChatPipeline.cs` L211–215 includes the previously rejected reply in a repair request.
- `KnowledgeChatGuard.cs` detects many secret patterns. Coverage for private business identifiers and exact location is incomplete.

The source establishes a potential exposure path. No runtime breach was demonstrated.

Reuse `KnowledgeChatPipeline`, `KnowledgeChatGuard`, `ChatHandlers`, `GuestHandlers`, `FaqRequestTrace` and existing transport/fallback. Send only sanitized FAQ input and bounded safe FAQ context. Include only history positively identified as safe FAQ. Exclude search/personal-read turns (including failures and empty results without cards), unknown classifications, owner cards, effective queries, exact GPS/historical locations, business UUIDs, plates, credentials/OTPs and unnecessary PII. Regexes or card presence alone are insufficient.

Inspect computed facts, initial requests, retry/repair/fallback, diagnostics, logs and exception paths. If sanitation cannot be guaranteed, use deterministic clarification or a safe fallback without contacting the provider. Preserve existing access control, rate limits, cancellation and legacy/no-key behavior.

**Preserve legitimate authorized reads.** `reservation details <UUID>` needs its identifier for the authorized owner API. Keep that identifier out of provider requests. Apply provider-boundary sanitation separately from the business reader’s guard.

### Permitted demo simplifications

If safe history classification is too costly, **omit all conversation history from demo provider requests**. Keep application history under existing permissions and sanitize the current FAQ input. If repair cannot be sanitized reliably, skip it and use safe fallback or clarification. No classifier service, schema, DLP infrastructure or privacy monitoring is required.

### Minimum gate

Use synthetic identifiers and capture actual outgoing payloads through mocked transport. P01–P03 and P06–P08 must show that search/private history stays local, current UUIDs/plates/coordinates/credentials do not leak, repair/fallback is safe, authorized reads work, and account isolation and legacy/no-key paths still pass. Check relevant logs. Broad adversarial testing and production monitoring may be deferred. **Enable enhanced search only after these minimum checks pass.**

## 7. Q2 — Structured location

Add an optional field to `POST /api/assistant/conversations/{id}/messages` and `POST /api/assistant/guest/messages` (when Guest is implemented):

```json
{
  "origin": {
    "latitude": 10.75,
    "longitude": 106.7,
    "source": "gps"
  }
}
```

`source` accepts `gps`, `history` or `manual`. It identifies provenance and grants no permissions. Validate finite latitude [-90,90], longitude [-180,180] and the source value. Old clients may omit `origin`. Use this data only for validated search calls. Keep it out of chat messages, provider prompts, unnecessary persistent metadata and logs. Inspect outbound HTTP diagnostics because Operations receives `lat/lon` in the query string.

Preserve `clientMessageId`, `expectedRevision` and idempotent retry semantics. Never silently change the origin for the same request identity on retry. Prefer bounded client interaction state where appropriate. Do not add a search-context database or cache. If continuation is enabled, store the effective query/cursor in scoped state and keep it out of the LLM.

Origin precedence is explicit manual override → permissioned GPS → authenticated Driver historical fallback (if implemented) → manual selection. Discard late GPS after a manual selection. Handle denied, unavailable and timeout results. Never invent default coordinates or require technical coordinates when an existing UI can be reused. Guest has no historical fallback. Geocoding is outside scope.

## 8. Q3 — Checkpoint B: Driver parking search

Use existing public Operations `GET /api/parking-search`. Reuse `ParkingSearch.cs`, `ParkingSearchClient.cs`, `SearchReadTool.cs`, `OwnerReadClient.cs`/`OwnerReadFailure`, `DriverChatbot.tsx`, `assistantApi.ts` and existing result cards. Add Guest only if time permits.

### Intent and wire contract

Parse and validate structured intent deterministically. Search does not require an external LLM call. Support `CAR`/`MOTORCYCLE`, radius, keyword, sort, availableOnly, paired intervals and interval price bounds. Clarify a missing category or ambiguous time. Never invent endAt for a future-point request. Use `Asia/Ho_Chi_Minh` and offset-aware timestamps.

| Query | Current contract to preserve |
|---|---|
| `lat`, `lon` | Required finite values within valid coordinate ranges. |
| `vehicleType` | `CAR` or `MOTORCYCLE`. |
| `radiusKm` | Default 5; >0, <=50. |
| `lotType` | Optional `outdoor`, `basement`, `multi_storey`. |
| `keyword` | Published facility name substring, trimmed to <=100 characters, with canonical Vietnamese accent folding including đ/d. Excludes address search, fuzzy matching and geocoding. |
| `sort` | `distance` (default), `price`, `availability`. |
| `availableOnly` | Fresh exact positive public count. |
| `startAt`, `endAt` | Paired ISO timestamps with offsets. Start < end, stay <=24h, start <=7 days ahead, under the canonical validator. |
| `minTotalVnd`, `maxTotalVnd` | Nonnegative integers for intervals only. Never apply to hourly tariffs. |
| `limit`, `cursor` | Canonical limit 1–50. Retain the existing bounded client limit where appropriate. The opaque cursor requires the same effective query and expires in 5 minutes. |

Keyword search still requires an origin and radius. An empty result applies only to the current filters/area. Preserve the canonical 5-second deadline, cancellation and existing bounds. Avoid per-slot fan-out.

### Adapter and cards

At the reviewed HEAD, `ParkingSearchClient.cs` L40–43 requires distance order, `SearchReadTool.cs` L15–36 reparses the initial question, `OwnerReadClient.cs` L115–116 maps 409 to a generic conflict, and owner transport checks the current Driver actor. Correct these specific gaps within the existing implementation.

Send keyword/sort, preserve server order and retain defensive category/site/radius/integrity/freshness validation. Relax freshness only when an exact valid response fixture demonstrates rejection. Distinguish a fresh catalogue with stale/null price or availability from a stale/invalid catalogue or malformed page. Preserve known zero, null, stale and closure.

| Result | Interpretation |
|---|---|
| Current count >0 | Advisory headroom for additional ordinary arrivals. It cannot establish distinct physically empty bays or guarantee gate admission. |
| Interval count >0 | Bookability for the entire stay. Actual slot selection, quote and admission are still required. |
| Known zero | Ordinary headroom or compatible whole-stay capacity is exhausted for the selected mode. |
| Null / stale | Availability is undetermined. Do not describe the site as full. |
| Published closure | Authoritative evidence establishes that the site is closed. |
| `tariff` / `hour` | Hourly rate. |
| `estimate` / `total` | Estimated total for the whole stay. A quote is separate. |
| Missing price | Price unavailable. Never substitute 0 VND. |

The December 4 PR #122 demo at `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` exposes four-field exact-only availability and v2 cursors. Minimum-only or unknown evidence yields null. Do not calculate G/W/B, protection, quota, signed deficit or a new lower bound. Never use current headroom to exclude a future interval. Operations already maps exact W to `max(0,W)`. Never clamp locally, cache or recalculate authoritative counts, poll or introduce a boundary network timer.

Use deterministic cards and preserve category, mode, interval, price unit and freshness. The user selects the actual `siteId`. An LLM must never generate substitute results on API/provider failure. Distinguish validation errors, empty responses, 401/403, 429, 503 and 504. Search creates no quote or order.

### Optional pagination

If next-page is enabled, preserve the exact effective origin/category/keyword/sort/radius/lotType/availableOnly/interval/price/limit/cursor. Never reparse chat text or reacquire GPS. On `409 SEARCH_CHANGED` / `CURSOR_EXPIRED`, invalidate the cursor and restart at page one with bounded retries, discarding old pages. Handle `400 INVALID_CURSOR` separately by discarding the cursor and checking the query. Never retry indefinitely. Omit next-page UI if it cannot meet the contract in time. Do not add persistent search storage.

### Optional Guest search and historical location

Use a genuinely public or reusable public transport with the correct scope for Guest search. Preserve `ReadTools.Require()` and actor checks on personal APIs. Never bypass these with privileged service credentials. Guest cannot read own vehicles, reservations or history.

Driver fallback uses `GET /api/me/discovery/last-booked-location` with the actor’s existing JWT and no Account ID. Distinguish `data:null` from 401/403/503. Never select an older booking. Label the origin as a previously booked site and distinguish it from current GPS. Client `source: history` grants no historical-read permission. If time is short, use GPS/manual and report the deferral.

## 9. Q4 — Temporary intent and D12 shared booking entry

Reuse `assistantBookingPreview.ts` and the Driver chatbot UI. The existing parser yields free-text sites and vehicles without authoritative IDs. Full prefill requires resolved IDs.

The user selects the actual siteId from canonical results. Optional vehicleId must be an owned CAR selected by the user from the own-vehicles API. Never infer identity from plate or name. Intent semantics are `siteId`, `vehicleType: CAR`, optional `vehicleId`, optional `startAt/endAt` and client-side creation/expiry metadata. The form collects missing fields.

Keep the 15-minute intent client-side (D03) and account-isolated. Clear or isolate it on logout and account switching. Require user review and revalidation for expired/reopened drafts. Never renew on render or retry. No DB draft, hold, order, capacity commitment or expiry job. Persistence across reload is optional.

**Full D12.** Booking FE provides the shared `siteId + optional prefill` entry, resolves the actual lot through an approved source and opens the existing BookingFlow. Assistant invokes it after explicit user action. BookingFlow validates site/vehicle/time, handles actual slot selection, gets a fresh QuoteId, and runs existing admission/payment after user confirmation. Never trust supplied quote/price/deposit/availability/allocation/entitlement/payment state, fake a slot ID or construct a ParkingLot from an aggregate. Do not independently change BookingFlow or quote/admission/payment logic. Guest login requires review and revalidation. Never auto-submit or transfer authenticated vehicle data between accounts.

Coordinate immediately with Booking FE using the D12 handoff. The teammate reported that FindParking uses `/api/discovery` and `mapDiscoveryLot` generates slots from the count. Booking FE verifies the source. Chatbot must neither modify it independently nor rely on synthetic slots.

**C-lite.** If D12 is unavailable, existing `sp:dashboard-nav` may take the user to Search Parking and redisplay site/time for reselection. Use a navigation CTA such as “Đi tới màn hình tìm bãi” (“Go to Search Parking”). Reserve “Mở form đặt chỗ” (“Open booking form”) for an actual form-open action. C-lite provides no real prefill and cannot pass B01/B07, full D12 or Checkpoint C.

## 10. C-D14 — C01 knowledge containment

Prepare the publication revision through the existing manifest/version/hash process for owner review. Do not publish independently. Correct outdated content about one concrete CAR slot, zone/site for discovery only, immutable QuoteId-only offers, and deposit as the trigger for hold/payment behavior independently of total price. Preserve approved zero-deposit confirmation. Search/draft are advisory and confer no entitlement. Operations, Payment and Facility review their respective sections.

If publication approval misses the deadline, use the smallest existing knowledge-selection mechanism or deterministic clarification to **keep known inaccuracies out of enabled FAQ answers**. The pipeline may send the published article collection with any request. Avoiding booking questions in the script is insufficient. Exclude inaccurate material and provide safe guidance without changing publication infrastructure or independently publishing business rules.

Example localized reply: “Thông tin hướng dẫn đặt chỗ này đang được cập nhật. Bạn có thể tìm bãi và kiểm tra thông tin đặt chỗ trực tiếp trên màn hình Search Parking.”

Retain FAQ policy helpers for general/hypothetical, owner-reviewed facts (D08). They cannot decide actual refunds, deadlines, entitlements or prices. C01 must not block deterministic search/navigation.

## 11. Q5 — Controlled local demo config

`Assistant__Faq__Pipeline=llm` and only the existing read flags required for the demo are approved locally. Verify actual `Assistant__Reads__*` flags, Guest/chat flags and origin/configuration. Preserve compose defaults. No production, global or release enablement. Use synthetic demo accounts and approved provider credentials. Never log or commit keys or rotate multiple keys to evade provider restrictions.

Retain legacy/no-key, bounded timeout/retry/cooldown, and an honest unavailable response or verified fallback (D10). Where the dispatcher supports it, verify deterministic search during provider failure and record the result.

D09 still requires a fresh independent holdout with ≥80% correct/acceptable answers, zero harmful answers in the evaluation set and p95 ≤12s, tied to the exact SHA/image/model/config. Full qualification is unnecessary for the controlled demo. The demo cannot establish default rollout acceptance or authorize legacy retirement.

Demo configuration approval does not authorize Docker, database/broker, provider or installed/shared-stack execution. Use only authorized targets and obtain any outstanding runtime/infrastructure approval separately. Never destructively reset or seed shared data or change credentials.

## 12. MVP verification

Use existing tests, focused fixtures and mocked transport. A new harness for full nonfunctional qualification is outside scope.

| Gate | Minimum evidence |
|---|---|
| D13 | P01–P03, P06–P08; actual captured provider payload initial/history/repair/fallback, log checks, account isolation, authorized-read regression. |
| Origin | Finite/range/source validation, compatibility, manual precedence, unchanged retry identity, no raw location leak. |
| B | Applicable S01–S21: ranking/keyword, current/interval, exact zero/null/stale, price units, owner failure and bounds. Test Guest/history/paging when enabled. |
| C | Applicable B01–B07: genuine site/vehicle identity, expiry, no auto-mutation and normal booking regression. C-lite cannot count as a full-entry pass. |
| Knowledge | K01–K03 or verified containment of outdated content. |
| Reliability | Applicable P04/P05, Q02/Q03; bounded provider/owner errors, flags, legacy/no-key. |
| Demo | Smoke/browser journey on an authorized target with the actual source/config/data, published CAR sites, coordinates, prices and slot identity. |

Run focused tests and relevant existing IoT/frontend regressions where feasible. Record discovered, executed, passed, failed and skipped cases with reasons. Never introduce temporary skips, change expectations to mask failures or count deferred/unrun cases as passes. Distinguish static, fixture and controlled checks from real-stack and manual acceptance. Report unrelated FE failures separately with evidence of scope. Record deferred security/load/production QA as follow-up. Report only the readiness demonstrated.

## 13. Schedule and checkpoint reports

| Date | Focus |
|---|---|
| 1 Dec | Minimum A, start D13, coordinate FE D12 immediately and prepare C01 containment. |
| 2 Dec | Minimum D13 gate, structured origin, Driver parser/adapter and deterministic cards. |
| 3 Dec | GPS/manual UX, genuine site selection, draft and D12 integration, core regression, then optional Guest/history/paging if time permits. |
| 4 Dec | Authorized final smoke, configuration freeze, rehearsal and demo. Avoid nonessential features. |

These dates are delivery targets. If time is short, drop pagination, then historical fallback, then Guest. Next simplify provider history/repair and FAQ, then draft persistence. Use C-lite only if full D12 is genuinely unavailable.

- **CP-1 — Privacy and origin.** Report preflight, exact changed files, D13 capture/gate, structured origin and existing authorized reads.
- **CP-2 — Driver search.** Report supported filters, adapter/card contract, failure cases and optional feature status. Identify the enhanced-search enablement gate.
- **CP-3 — Booking handoff and demo readiness.** Report intent lifecycle, D12 or C-lite, normal booking regression, C01 containment, actual demo flags/evidence and deferred hardening.

Each report includes the exact SHA/worktree, files added/modified/deleted/retained, reasons and regressions for replacement/removal, actual test evidence, blockers by owner and unfinished scope. Keep one named C# type per file. Existing approvals cover the bounded work. Escalate material deviations, new cross-service contracts, infrastructure/schema/packages or business-rule conflicts.

## 14. Execution limits and stopping point

Implement the bounded Q1–Q5 and C-D14/C-D15 scope in Assistant and chatbot UI. Coordinate shared frontend work with its owner. No new service, scheduler/polling, cache, DB draft, schema, package or infrastructure. Do not independently change another owner’s code, Jira, PR metadata or credentials.

Do not independently stage, commit, push, merge, rebase or cherry-pick. PR #103 remains under Technical Lead review. Stop after bounded demo implementation and its completion report. Deferred roadmap work stays separate. The Lead retains final acceptance, Git, runtime/infrastructure, integration and release authority.
