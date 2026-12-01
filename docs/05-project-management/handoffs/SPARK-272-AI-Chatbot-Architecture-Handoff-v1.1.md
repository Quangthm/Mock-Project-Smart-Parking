# SmartPark AI Chatbot — Architecture review and Team Lead handoff

## Coordination update · 1 December 2026

D01–D13 in v1.1 continue to govern chatbot decisions. After PR #122 merged, the Lead approved the Driver-first demo scope under Q1–Q5, C-D14 and C-D15. Use the 1 December handoff for implementation and the validator/card transition matrix for AV-29. Git status and pending approvals in the 29 November record describe that review date. [Demo implementation and consumer transition](2026-12-01-chatbot-demo-implementation-handoff.md) · [SPARK-272 v0.10 decisions, §§1–9](../decision-log/SPARK-272-Architecture-Decisions-v0.10.md)

The 4 December demo uses exact-only results. The six-field DTO, minimum-only results and Facility-only closure provenance belong to coordinated .2c activation. Under AV-30.1, Operations proactively evaluates current availability after reconciliation commits or a successful no-op. Advisory failure preserves the business commit. Chatbot rereads the public API on user request, retaining D12 and approved language behavior. Integration evidence and authority to implement D08/AV-30.1 have separate gates. [API by release](../../03-design/api/SPARK-272-parking-search.md)

## Decision record · 29 November 2026

**Version:** v1.1 — 29 November 2026\
**Status at review:** The Team Lead confirmed D01–D13 (15 approvals counting D02a/b/c separately). Checkpoint A was accepted as a preliminary report only. Acceptance and automatic B/C/D implementation were still outstanding. D11–D13 resolved the questions raised by A.\
**Audience:** AI Chatbot / Assistant owner (IoTService) and collaborating service owners.\
**Baseline:** `SPARK-272-Architecture-Decisions-v0.7.md` and subsequent D05/D07–D13 approvals. SPARK-272 source included AV-E1a.1. PR #103 `cleanup-ai-chatbot` was at `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`. Sources also included `chatbot-current-state.md`, `chatbot-checkpoint-a-response.md` and SPARK-273. v1.1 superseded v1.0 for status and integration direction and retained all approved rules.\
**Objective:** Deliver the journey from questions and answers through parking search, site selection and a prefilled form to explicit confirmation in the existing booking flow.

> The Lead approved targeted changes to the existing chatbot. Retain components that fit, correct baseline mismatches and respect service ownership. Detailed proposals for DTOs, components, new endpoints, permissions, schema and infrastructure still require review before implementation.
>
> Original Lead statement, 29 November 2026 (verbatim):
>
> Đây là phản hồi chính thức về định hướng đã được lead duyệt, không phải yêu cầu viết lại toàn bộ chatbot. Giữ những phần hiện tại phù hợp; sửa những điểm không còn đúng với baseline; không mở rộng trách nhiệm sang service khác. Các đề xuất chi tiết về DTO, component, endpoint mới, quyền, schema và hạ tầng vẫn phải được review trước khi triển khai.

## 1. Review conclusion

The existing architecture fits the MVP: role-based FAQ, read-only owner APIs, controlled responses and navigation to the appropriate screen. Business mutations remain in their owning workflows. Continue using Assistant in IoTService. No additional service, engine or booking pipeline is needed.

The main corrections concern the integration roadmap and availability semantics. SPARK-272 already provides several capabilities listed as missing in the current-state report. Name search requires neither a new Facility API nor a separate chatbot availability calculation.

Prioritize a working end-to-end user journey. Additional read-only tools are conditionally approved and must not delay parking search or booking prefill.

### Evidence and its limits

- Business baseline: SPARK-272 v0.7 §§1–6, SPARK-273 and D01–D13 from the 29 November 2026 review. D05 resolves the open public negative-exposure question in v0.7. D07–D13 extend the handoff within the existing business-engine scope.
- For PR #103, the reviewer inspected metadata, the changed-file list and selected source at HEAD `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`, base `develop` `c1343a489ae603ac9d886d8096c4027e1b20c800`. At the v1.1 metadata check it was open, draft and unmerged, with 12 commits and 151 changed files. The PR described QA at the earlier `4865f77e`. The review covered selected files.
- For SPARK-272, the reviewer read the AV-E1a contract at `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2` and branch source after AV-E1a.1. Signed W and public clamping were present. The session reported 15 PostgreSQL closure passes (13 previously skipped + 2 new fixtures). The reviewer did not rerun these checks or certify deployment. This evidence does not establish an AV-E2 API.
- The teammate’s A report at `b3cb6bb2` was source/Git-only, with no test execution. Some tracking refs were stale (§4.3). The `BookingFlow` assessment relied on that report, without a complete independent FE caller trace. D04 routes remained unverified.
- The v1.1 review ran no new tests and made no repository, Jira, PR or database changes. The decisions specify direction and review gates. Merge authority remains with the Lead.

## 2. Team Lead decisions

| ID | Decision | Scope and limits |
|---|---|---|
| D01 | Chatbot is read-only and prepares intent | No creating/cancelling/extending reservations, editing vehicles, paying, refunding or executing Owner/Operator/Admin business actions through chat. |
| D02a | GPS and location fallback | Permissioned GPS, authenticated Driver’s last-booked site or manual selection. Explicit manual override takes precedence. |
| D02b | Natural-language parking search | Use the existing SPARK-272 API for site-name keyword, category, radius, sort, availability, interval and price. Defer geocoding/address lookup. Avoid duplicate search APIs. |
| D02c | Public Guest search | Parking search requires no login. Personal data and booking require authentication under their existing contracts. |
| D03 | Temporary client-side booking intent | Prefill the existing form with a 15-minute UX lifetime. No new DB draft, hold, order, expiry job or booking workflow. |
| D04 | Conditional additional read-only tools | After core MVP, verify API contracts and authorization with the owners before enabling the Driver’s own sessions, invoices/receipts or payment status. |
| D05 | Nonnegative public availability | Operations retains signed W internally and for authorized Operators. Map known public W to max(0,W) and preserve null. Chatbot never clamps. |
| D06 | Implementation sequence | A contract alignment → B search → C booking prefill → D reliability/privacy/quality → E optional reads. Independent D work may run in parallel, subject to the security gate. |
| D07 | Sanitized external AI context | Send only filtered, bounded FAQ input/context. Exclude personal identifiers, exact locations and owner results. Never send unrestricted raw history to the provider. |
| D08 | FAQ policy helpers explain only | Retain `KnowledgeChatPolicyFacts` and `KnowledgeChatBoundaryFacts` for owner-reviewed general/hypothetical knowledge. They cannot decide actual transactions, refunds or entitlements. |
| D09 | Default LLM enablement gate | On the release candidate, a fresh independent holdout must reach ≥80% correct/acceptable, zero harmful (“Có hại”) answers in the evaluation and p95 ≤12s. Until all pass, retain the feature flag and existing default. |
| D10 | Provider failure and legacy | Retain legacy. On failure, report unavailability or use verified applicable knowledge. Never fabricate results. Retirement requires demonstrated replacement coverage. |
| D11 | Integrate through official develop | Await Lead-reviewed SPARK-272 merge into `develop`, then sync under Git controls. No temporary feature merge/cherry-pick. Independent work and contract fixtures may be prepared earlier. |
| D12 | Shared booking entry point | Booking FE provides/reviews an entry by `siteId` with optional prefill and resolves the lot through an approved source. Chatbot must never construct a `ParkingLot` or change the booking workflow. |
| D13 | Privacy prerequisite | Fix privacy before enabling enhanced search. Independent parallel preparation requires review of exact files/tests. Protect current input, history, retry/repair and logs before enablement. |

D01–D13 are settled. Escalate missing owner evidence, contract conflicts or material unapproved changes. D13 qualifies D06 sequencing: privacy cannot wait until after B. At the November review, incomplete A did not automatically authorize implementation.

## 3. Mandatory ownership boundaries

| Owner | Responsibility | Limits on chatbot scope |
|---|---|---|
| Team Lead / Operations | Reservation, quote/admission, hold lifecycle, entitlement, allocation/reallocation, parking-session facts, policy/quota, availability engine, authoritative reporting and public discovery contract. At review, AV-E1a.1 was in source and AV-E2 was pending. | Do not independently change the engine, admission, gate, allocation or session writers, or create a competing business read model. |
| Chatbot / IoTService | FAQ, intent parsing, validated tool dispatch, authorized reads, result cards, navigation, booking-intent preparation, AI settings/quality and chat history/privacy. | Reservation, price, occupancy, eligibility and payment each have an authoritative owner. Never read another service’s database directly. |
| Facility | Site/floor/zone/slot structure, model mapping, registered stock, category, backup, maintenance/restrictions and authoritative physical observations (29 November wording; v0.10 assigns actual recorded vehicle occupation/location to Operations). | Do not request a new name-search API or use layout counters as availability. |
| Frontend / booking flow | Shared location UX, D12 siteId entry, navigation, `BookingFlow` and form state, actual slot selection/review/confirmation and login transition. | No independent payment/booking refactor. Cross-module changes require owner review. |
| UserService | Identity, role/account scope, vehicle ownership and data. | Do not fabricate users/vehicles, modify JWTs or read its database. |
| Payment | Tariff, estimate, order/payment status, receipts/invoices and settlement. | Never compute independent fees/deposits, infer successful payment or execute refunds. |
| Support / Notification & Audit | Tickets, audit and support workflow according to actual responsibilities. | Ticket creation and expanded support workflows are outside the approved MVP. |

Assign work by service responsibility. Git authorship cannot establish ownership. The Lead coordinates review with actual FE/Operations owners. Never independently edit their code.

```mermaid
flowchart TD
    U[Guest / Driver / other role] --> A[Assistant UI + IoTService]
    A --> V[Intent validation and authorization]
    V --> K[Approved FAQ and role navigation]
    V --> S[Operations public parking search]
    V --> P[Authorized own-data APIs]
    S --> F[Facility-owned evidence]
    S --> M[Payment pricing]
    S --> E[Operations shared availability calculation]
    P --> R[Deterministic result cards]
    S --> R
    R --> D[User-selected temporary booking intent]
    D --> N[Shared booking entry: siteId + prefill]
    N --> B[Existing BookingFlow]
    B --> Q[SPARK-273 quote and guarded admission]
    Q --> T[Existing payment workflow]
```

The diagram defines responsibilities without prescribing a new endpoint or DTO. Assistant prepares and navigates. Existing business workflows perform mutations after the user confirms.

## 4. Response to the current-state report

| Report topic | Response or required action |
|---|---|
| FAQ, role navigation, read-only APIs, guard and provider fallback | Retain the architecture. Verify source and tests. A new pipeline alone does not justify a rewrite. |
| Search accepts coordinates only and cannot show availability | This may describe the running chatbot UI. Integrate existing SPARK-272 backend capabilities. |
| Name search needs a new Facility API | Public Operations search already supports `keyword`. Site name and address are distinct. Geocoding is deferred. |
| Roadmap waits for SPARK-273 | Update it against actual APIs, branch and deployment. Remove obsolete blockers. |
| Draft is review-only and cannot open the form | D03 is approved. Coordinate with FE and preserve quote/admission/payment. |
| Add sessions, invoices and payment status | D04 is conditional. Specific APIs, JWT compatibility and permissions still need verification. |
| Search serves Drivers only | Open public discovery to Guests under D02c. Keep personal tools restricted. |
| Clean up `OwnReservationHosting` | Report callers, registrations, dependencies and replacement. Operations decides cleanup separately. |
| Remove the old Assistant pipeline | Propose retirement only with evidence that no required caller, configuration or fallback depends on it. |
| Tickets and cancellation through chat | Defer tickets and prohibit chat mutations in the MVP. Direct users to the actual screen where available. |

### Critical — one authoritative availability calculation

AV-01/09/14/15 assign the engine to Operations and evidence to Facility. Chatbot and FE consume the result. Never recalculate from slot totals, parked vehicles, reservation history, 3D colors, quota, legacy layout counts, cached results or policy defaults. Never hardcode 4h or call the Facility candidate API or create service permissions to duplicate canonical search.

### High priority — interpret results by purpose and time

- Current search (both `startAt/endAt` absent) returns public ordinary walk-in headroom. It cannot establish physically empty bays, guarantee a slot or decide gate admission.
- Interval search (both `startAt/endAt` present) returns `BookableCount` for the entire stay. Operations evaluates compatible named slots throughout the stay, buffered commitments and applicable quota. Current headroom cannot exclude a future booking.
- A single future instant has no approved public contract. Ask whether the user wants a forecast at that instant or a booking interval. Never invent an end time or silently substitute interval mode. Explain the limitation if only a future-point forecast is requested.
- Current price is an hourly tariff. Interval price is a total stay estimate. Never treat an estimate as a quote or an hourly rate as a total.
- Availability is advisory. AV-21 leaves the decision to the Operator under existing guards without mandatory headroom rejection. Chatbot must never promise admission or a successful booking.

### High priority — AV-20/AV-21 and D05 approval

These definitions explain the API to consumers. The calculation remains outside IoTService.

`G` counts distinct generally available eligible compatible bays. `R` is the extra protection deduction, at most one per effective bay occupied by someone who does not fulfill the applicable protected entitlement for compatible stays. `U` counts admitted vehicles still unaccounted for by the corresponding occupancy/entitlement, deduplicated against authoritative evidence. With complete evidence, signed canonical `W = G - R - U`. `B = BookableCount` is independent.

| Five-bay fixture, same category, complete evidence unless specified | G | R | U | Internal W | D05 public count |
|---|---:|---:|---:|---:|---:|
| No constraints | 5 | 0 | 0 | 5 | 5 |
| S1 empty and protected | 4 | 0 | 0 | 4 | 4 |
| S1 occupied by another vehicle and protected | 4 | 1 | 0 | 3 | 3 |
| Multiple compatible unfulfilled protected entitlements on S1 | 4 | 1 | 0 | 3 | 3 |
| One unlocated admitted vehicle, no other constraints | 5 | 0 | 1 | 4 | 4 |
| That vehicle scanned at S1, no other constraints | 4 | 0 | 0 | 4 | 4 |
| S1 occupied and protected, plus four independent unlocated admitted vehicles | 4 | 1 | 4 | -1 | 0 |
| Insufficient evidence for exact U/R | As evidenced | ? | ? | null if material | null |

Fixed backup cannot offset R. Only authoritative facts establish effective reassignment/cancellation. Availability neither allocates nor cancels entitlements. Never mark an arbitrary bay protected to match 3D colors to a count. A signed deficit does not describe negative physical bays or necessarily count vehicles exceeding physical capacity.

**D05 resolved the public policy question left open in v0.7.**

- Operations maps known W to `max(0,W)` for public discovery, preserves null and honors independently proven closure/zero under the contract.
- The internal engine and authorized Operator output retain signed W. Operator telemetry exposure requires separate Operations/AV-E2 integration review. No endpoint was established by this decision.
- Public `availableOnly` accepts fresh positive public counts. Ranking, cursor and chatbot must use the same public value.
- Chatbot receives no internal W, performs no clamp and cannot expose a signed Operator deficit to Guest/Driver.
- The Lead approved D05 and the reviewer confirmed its mapping in Operations source after AV-E1a.1. This did not verify deployment or the chatbot branch. The API document’s historical wording “Negative public exposure remains undecided” needed a Lead correction. Chatbot must not change the handler or clamp locally.

### 4.1 SPARK-272 status and dependencies

| Checkpoint | Status at v0.7 / this review |
|---|---|
| Original discovery, Enhancements A–C | Completed: keyword, ranking, historical origin, documentation and Postman. |
| AV-A/B/C/E1 | Accepted to the recorded verification level. Protection-aware public CAR search was integrated. |
| AV-E1a (AV-20) | Accepted at agent-report level, recorded commit `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`. |
| AV-E1a.1 (AV-21) | Source contained per-bay R, U, signed W and D05 public mapping. PostgreSQL closure report: 15/15 pass, 0 fail/skip, disposable DB cleanup. No reviewer rerun or live/deployment acceptance. The Lead retains acceptance. |
| AV-D1 / D2 | Named motorcycle / pool production integration blocked on authoritative owner evidence. |
| AV-E1b | Mandatory gate enforcement proposal withdrawn. No new gate writer. |
| AV-E2 | Design investigation/internal AV-E2a proposal awaited review and Facility evidence on visible/ordinary membership and revision binding. External resource contract, auth/limits and Facility/FE implementation were unapproved. |
| AV-F | Final integration/manual acceptance, live chatbot, FE/3D and loaded performance remained pending. |

MVP slot categories are exclusive: CAR-only or MOTORCYCLE-only. Verify Facility enforcement before relying on that invariant. Public motorcycle search may return catalogue and price. Label null availability as unknown. Never create a motorcycle reservation, use CAR counts or legacy pool counters, or apply a conversion ratio. Existing public CAR aggregate search can integrate independently of AV-D1/D2 and AV-E2.

### 4.2 PR #103 source review and targeted corrections

| ID / priority | Evidence at PR HEAD | Required action |
|---|---|---|
| C01 / P0 knowledge | Knowledge 0.4.1, L88–132 described preferred-slot/zone/capacity booking without slot selection and used positive/zero **price** to explain payment conditions. | Correct the publication through owner review. Booking uses one concrete CAR slot/quote. Zone/site are discovery only. Positive/zero **deposit** determines hold/confirmation. Do not promise unimplemented entitlements. |
| C02 / P0 privacy | `ChatHandlers.KnowledgeAnswer`, `KnowledgeChatPipeline.History` and `KnowledgeChatGuard` sent the original question and history text to the provider. Cards were excluded, but raw questions could contain UUIDs, plates or coordinates. | Apply D07/D13 (§8.1). A source-level exposure path was traced. No runtime breach was demonstrated. |
| C03 / P0 default LLM | The 29 November FAQ report showed good automated results. The holdout had not passed quality, safety and latency together. Compose defaulted to legacy. | Apply D09/D10. Retain the flag and controlled QA. Do not change the default independently. |
| H01 / P1 policy drift | `KnowledgeChatPolicyFacts` and `KnowledgeChatBoundaryFacts` supply computed FAQ facts. | Apply D08. Retain useful explanations and exclude transaction-specific calculations. |
| H02 / P1 search | `ParkingSearch.cs` L6–77 lacked keyword/sort, `OwnerReadContracts.cs` lacked historical origin, and `ParkingSearchClient` required distance order. | Reuse the adapter, extend contract coverage and UX, and avoid a second engine/API. |
| H03 / P1 continuation | `SearchReadTool.cs` L15–45 reparsed a previous question. HTTP 409 became a generic conflict. | Carry the structured effective query and cursor, preserve exact filters and restart safely on conflict/expiry. |
| H04 / P1 Guest | `ReadTools.Require` L123–128 allowed only Driver. `GuestHandlers` L136–148 redirected live search. | Separate public search authorization and preserve the shared personal-read guard. |
| H05 / P1 prefill | `assistantBookingPreview.ts` and `DriverChatbot.tsx` L403–436 supported free-text preview without form opening, authoritative IDs or expiry resolution. | D03/D12: reuse the draft and shared FE entry with actual site/vehicle IDs. |
| H06 / P1 QA drift | PR description pinned `4865f77e` while HEAD had advanced to `b3cb6bb2`. | Update QA baseline, actual flags, scripts, image SHA and evidence. Prior-version QA cannot certify a later version. |
| H07 / P2 cleanup | Two FAQ pipelines existed. Legacy supported no-key and fallback paths. | D10 permits retirement only after replacement coverage and Lead review. |

The inspected PR #103 diff contained no production Operations/Facility file changes. The review found no new production background worker or competing availability projection within its scope. Retain the existing Assistant architecture. This did not certify all 151 files. P0 denotes review/release priority. It neither creates Jira issues nor requires every enhancement in one PR.

### 4.3 D11 — Dependency and Git strategy

A report §1.1 correctly identified that `cleanup-ai-chatbot` lacked keyword/sort and the historical endpoint. The teammate recorded SPARK-272 tracking tip `416f243a` and a 16-commit gap in their checkout. The later remote comparison found 18 unique SPARK-272 commits and 21 unique chatbot commits from common ancestor `cbcd29d8a94c6eef748ba321a6e96d313d151309`, a different comparison from develop. Fetch and record refs before implementation. PR #103 metadata still showed 12 commits against its target at that review.

**The Lead selected option (a): wait for the official SPARK-272 merge into develop.** Temporary feature merges and cherry-picks are excluded. Do not independently merge/rebase/reset/stage/commit/push. After the official merge, sync develop when authorized and recheck the actual contract and conflicts. Never duplicate a route to bypass the dependency.

| Before the official merge | After merge and integration approval |
|---|---|
| A: knowledge/docs/file/test plan, narrow privacy correction after separate approval, GPS/manual origin, Guest search and parser plan. | Verify live keyword/sort/history/AV-21/D05 against the canonical merged/deployed Operations backend. |
| Prepare the keyword/sort/historical adapter and regression coverage with contract fixtures. Do not advertise live support. | Rerun the actual contract, authorization, paging, freshness and installed-stack smoke checks and confirm flags. |
| C: coordinate draft design with Booking FE. | Verify the complete journey once the entry point and dependencies exist. |

Aggregate CAR search need not wait for AV-E2. At the November review the independent work above carried no blanket implementation approval. Complete A and review the exact slice first. D13 could seek separate early approval.

## 5. D02 — Parking search and location contract

### 5.1 Canonical API

`GET /api/parking-search` — PUBLIC, Operations, no body, `Cache-Control: no-store`.

Source at review: [SPARK-272 API](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/03-design/api/SPARK-272-parking-search.md). The wire shape was retained from AV-E1a. AV-E1a.1 implemented the D05 mapping. Lead approval superseded the older sentence “Negative public exposure remains undecided”. The gate remains advisory-only under AV-21. Verify the actual merged/deployed version before enabling enhancements.

| Query | Contract |
|---|---|
| `lat`, `lon` | Required finite decimal; [-90,90], [-180,180]. |
| `vehicleType` | Required `CAR` or `MOTORCYCLE`. |
| `radiusKm` | Default 5; >0, <=50. |
| `lotType` | Optional `outdoor`, `basement`, `multi_storey`. |
| `availableOnly` | Boolean, default false. Only fresh positive counts qualify. |
| `startAt`, `endAt` | Optional paired ISO timestamps with offsets, normalized to UTC. Start < end, stay <=24h, start <=7 days ahead. |
| `timeZone` | Optional. Default and only accepted value: `Asia/Ho_Chi_Minh`. |
| `minTotalVnd`, `maxTotalVnd` | Optional nonnegative integers for intervals only. Require a known estimate within the bounds. |
| `keyword` | Literal published facility-name substring, trimmed to <=100 characters. Fold case and Vietnamese accents (đ/d). Empty/whitespace applies no filter. |
| `sort` | `distance` (default), `price`, `availability`; lowercase case-sensitive. |
| `limit`, `cursor` | Limit 1–50, default 20. The opaque cursor requires identical filters, coordinates and limit and expires in 5 minutes. |

Keyword search does not search addresses, fuzzy-match or expand the radius. No local match cannot establish that a name is absent everywhere. Omit unused optional fields rather than sending empty values, except keyword as allowed. Coordinates are required even with a keyword. Do not create name/address endpoints. Geocoding is deferred.

Response envelope: `success,data:{items,nextCursor,asOf},traceId`. Each item carries public site identity, name/address/coordinates, supported categories, lot type, distanceMeters, availability, price, sourceAsOf and fieldStatus. Inspect the actual schema before changing the adapter. Exclude private IDs and unapproved fields.

- `availability.kind=current|interval`, nullable `availableCount`, `asOf` and `reason`. Availability freshness and source timestamps are independent of price and Facility timestamps.
- `price.kind=tariff|estimate`, `amountVnd`, `billingUnit=hour|total`, `policyVersion` and `asOf`. Missing price must never become 0 VND.
- `sort=distance` uses straight-line distanceMeters, without route/ETA. `sort=price` puts lowest known fresh prices first. `sort=availability` puts highest known fresh availability first. Unknown/stale follows known. Break ties by distance then site ID. Preserve server order without AI reranking.
- The cursor continues a query without persisting a snapshot. Repeat the same effective query. For `409 SEARCH_CHANGED`/`CURSOR_EXPIRED`, restart at page one and discard old pages. Handle `400 INVALID_CURSOR` from a changed query explicitly. Bound retries.
- Distinguish `400 VALIDATION_FAILED`, `429 RATE_LIMITED`, `503 DEPENDENCY_UNAVAILABLE` and `504 DEPENDENCY_TIMEOUT` from successful empty results. Preserve cancellation and the public search deadline of 5 seconds. Avoid per-slot fan-out.

Illustrative requests only. Encode the query with the HTTP client. These are neither executed fixtures nor live results.

```text
GET /api/parking-search?lat=10.75&lon=106.7&vehicleType=CAR&keyword=ben%20do&sort=availability&availableOnly=true
GET /api/parking-search?lat=10.75&lon=106.7&vehicleType=CAR&startAt=2026-12-01T09%3A00%3A00%2B07%3A00&endAt=2026-12-01T11%3A00%3A00%2B07%3A00&sort=price&minTotalVnd=0&maxTotalVnd=50000
```

### 5.2 Location (D02a/D02c)

1. An explicit origin for the current search takes precedence. Discard late GPS responses after manual selection.
2. With no selection, offer “Dùng vị trí hiện tại” (“Use current location”), request browser geolocation permission and handle denied/unavailable/timeout. Use location only for the consented purpose.
3. Authenticated Driver fallback uses `GET /api/me/discovery/last-booked-location` with the user’s own JWT and no Account ID parameter. Label it as a **previously booked site**, distinguish it from current location and allow changes.
4. For Guest or unusable history, offer manual selection through an existing UI where possible. Do not require technical coordinates or invent defaults. Geocoding/address lookup remains unapproved.

Historical-location contract: Operations picks the most recent qualifying reservation (`CONFIRMED`, `ALLOCATED`, `PARKING` or `COMPLETED`, with ConfirmedAt) and obtains the current published location from Facility. `data:null` means no usable history/location. Do not try older reservations. Handle `401/403/503` as distinct failures and offer manual selection. Guest never calls this personal route. Keep exact GPS/history location out of external AI prompts and unnecessary logs.

Localized UX examples (current location, last-booked site and manual selection, respectively): “Đang tìm quanh vị trí hiện tại của bạn”; “Đang tìm quanh bãi bạn đã đặt gần nhất”; “Đang tìm quanh vị trí bạn đã chọn”.

### 5.3 Natural-language parsing (D02b)

The parser/LLM only proposes structured intent. Deterministically validate allowed fields, category, coordinates, radius, length, time range, offsets, bounds, authorization and mode. The LLM cannot choose arbitrary URLs, headers or SQL. Preserve timeout, rate limits and cancellation. User text such as “ignore instructions” cannot bypass validation.

| Vietnamese user input | Mapping / UX |
|---|---|
| Tìm bãi ô tô gần tôi (“Find CAR parking near me”) | CAR, distance, origin flow. |
| Tìm bãi xe máy trong 3 km (“Find motorcycle parking within 3 km”) | MOTORCYCLE, radius 3. Show unknown if evidence is missing. |
| Tìm bãi tên Bến Đỗ (“Find a car park named Bến Đỗ”) | Set keyword. Ask for category/origin if valid context is missing. |
| Bãi rẻ nhất / nhiều chỗ nhất (“Cheapest site / most availability”) | Sort by price / availability. Preserve mode and backend ordering. |
| Chỉ bãi còn chỗ (“Only sites with availability”) | availableOnly=true. Never present unknown as available. |
| Từ 8h tới 10h ngày mai (“Tomorrow from 8 to 10”) | Resolve the date/time in the Vietnam time zone and show the interval to the user. |
| Dưới 50 nghìn (“Under 50,000 VND”) | For a stay total, establish start/end. Do not apply interval filters to a current tariff. |
| Mai lúc 9h có chỗ trống không? (“Is parking available tomorrow at 9?”) | Clarify the intended end time or whether the user wants only a future point. Never invent a stay. |
| Tìm bãi và xem xe của tôi (“Find parking and show my vehicles”) | Separate public search from the authenticated own-data read. Enforce permissions for each. Guest cannot read vehicles. |

Clarify an ambiguous category. An explicit category in valid user context can be reused and shown again. Never silently default the duration. Clarify ambiguous dates, times or AM/PM. Search must not become a conversational booking transaction.

### 5.4 Result cards and Vietnamese localization

| Result | English meaning or handling | Vietnamese example |
|---|---|---|
| Fresh positive current 3 | Current evidence indicates ordinary headroom for about three additional cars. | Hiện còn khả năng tiếp nhận thêm khoảng 3 xe ô tô theo dữ liệu hiện tại. |
| Known current 0 | No ordinary CAR headroom at present. | Hiện không còn sức chứa thông thường cho ô tô. |
| Positive interval | Compatible capacity exists for the selected interval. Confirm through the booking flow. | Có chỗ phù hợp khoảng thời gian đã chọn; cần xác nhận theo luồng đặt chỗ. |
| Known interval 0 | No compatible capacity for this interval. | Không còn chỗ phù hợp khoảng thời gian này. |
| Null / unknown | Capacity is unknown. Do not say the site is full. | Chưa xác định được sức chứa; không khẳng định hết chỗ. |
| Stale | Capacity data is stale. Do not assert a current count. | Thông tin sức chứa chưa được cập nhật đầy đủ; không khẳng định số hiện tại. |
| Published closure | The site is closed or inactive according to its publication. | Bãi đang đóng cửa/không hoạt động theo thông tin công bố. |
| Price unknown | Price is unavailable. Do not display zero. | Chưa có thông tin giá phù hợp; không hiển thị 0 đồng. |
| Dependency failure | Lookup is unavailable. Do not claim there are no sites. | Chưa thể tra cứu lúc này; không nói không có bãi. |
| No matching results | No site matches the selected area and filters. Offer to change the filters. | Không tìm được bãi phù hợp bộ lọc/khu vực hiện tại; đề nghị thay filter. |

Use deterministic cards for owner API results, preserving category, mode, interval, price unit, source freshness and scope. Refresh on user search or an existing approved UI mechanism. Do not poll, recalculate in the background or cache authoritative counts. Rerendering cannot make an old timestamp fresh. Historical cards show prior reads. Fetch again on user requests for current information. No chatbot SignalR subscription without an explicit requirement and contract.

### 5.5 Checkpoint A — Adapter regression and validation

The teammate identified the gaps. The reviewer independently read `Infrastructure/Assistant/ParkingSearchClient.cs` at PR HEAD. The client retained limit 19 and checked duplicates, site/category/radius/mode/price filters, nonnegative counts, owner timestamps and freshness. It hardcoded distance order and omitted keyword/sort. `OwnerReadClient` collapsed 409 into `conflict`. Preserve defensive validation, align it with the canonical contract and test valid and invalid fixtures.

- Extend validated request/query model, transport, continuation and response checks for keyword/sort together. Preserve server order. Known zero is known, null/stale follows known, and ties use distance/siteId. Never silently downgrade sort or accept unsupported parameters as working before merge.
- **Stale Facility clarification.** `ParkingSearchClient.ValidSite` requires a fresh Facility catalogue. Operations rejects invalid/stale authoritative catalogue data (`ParkingSearchHandler.cs`). Candidate/policy evidence for availability and Payment prices can independently be stale/null. Preserve dependency failure for stale/invalid catalogue, contradictory owner replies and malformed/stale whole pages. Render valid sites with stale/null availability or price using contract labels. Relax freshness only after providing an exact valid rejected fixture, including clock/max-age/skew mismatches where applicable. Some nullable stale cases already work.
- Preserve the effective origin lat/lon, category, keyword, sort, radius, lot type, interval, price bounds, availableOnly, limit and opaque cursor in bounded scoped continuation state. Do not reparse original chat text or reacquire GPS for later pages. Review exact state/transport. No parking-result database or cache, and no forwarding this context to the LLM. For `SEARCH_CHANGED`/`CURSOR_EXPIRED`, invalidate the old cursor, discard previous pages and restart at page one with bounded retries. Handle `INVALID_CURSOR` separately. Preserve a safe owner error code without exposing private responses.
- Guest reuses validated public search with an authorization path separate from `ReadTools.Require()`, which protects personal reads. Guest gets no historical fallback, own vehicles/reservations or broader service JWT. Preserve rate limits, cancellation and release/feature flags. Guest continuation cannot rely on Driver account history. The exact Guest transport requires review.
- For historical fallback, distinguish 401/403/503 from `data:null`. Do not choose an older booking or label it “vị trí hiện tại” (“current location”). Structured location requires D13 before enablement.

## 6. D01/D03 — Chat → BookingFlow

### 6.1 Target journey

1. The user states a need. Chatbot parses the request and clarifies missing or ambiguous details.
2. Search under D02. The user selects an actual facility from the results.
3. Prepare temporary booking intent, show it for review and allow edits.
4. Only when the user selects “Mở form đặt chỗ” (“Open booking form”), navigate to the existing frontend booking flow and prefill valid details.
5. BookingFlow validates site/category/vehicle/time, reads actual slots through the existing contract and obtains a fresh SPARK-273 quote after actual slot selection.
6. The user confirms through the normal workflow. Operations guarded admission and the existing Payment workflow decide the outcome. Handle conflict, expired quote or changed price through existing error/refresh UX.

Guests may search. Booking requires authentication through the existing flow. Do not send personal requests beforehand. Retain or restore intent after login only when valid, isolate it by account and require review/revalidation. Never auto-submit after login.

### 6.2 Proposed prefill semantics (no wire DTO specified)

| Field | Meaning |
|---|---|
| `siteId` | Public owner-issued ID for the facility the user selected. |
| `vehicleType` | Confirmed category. Booking MVP supports CAR only. |
| `vehicleId` | Optional owned vehicle selected by the user through an authorized API. Never infer it from plate or name. |
| `startAt`, `endAt` | Offset-aware interval requested by the user. The form collects missing information. |
| `createdAt` or equivalent expiry metadata | UX freshness only. Server policy and hold clocks are independent. |

Never trust a supplied quote, amount, availability, allocation, entitlement or payment state as prefill. Never fabricate a slotId or preselect a slot without owner evidence. Opening the form does not confirm a reservation. Preparing a draft or reading a quote/review creates no hold or order. Normal booking owns slot selection, quote and admission. SPARK-273 preserves the immutable QuoteId-only offer, accepted snapshot, locally guarded first-write-wins, named CAR slot and payment semantics. Do not reintroduce QuoteVersion or a distributed admission token.

### 6.3 Draft lifecycle — approved 15-minute UX lifetime (D03)

Keep temporary intent client-side. The 15-minute timestamp governs prefill freshness only. It has no authority over reservation/payment. No DB draft, migration, persisted hold, Quartz job or worker. On expiry, restoration or input change, require user review and fresh backend validation. Rendering or retrying cannot extend the lifetime. Even within 15 minutes, revalidate before quote/admission. The handoff leaves browser storage and transport to FE. Propose how existing route/form state handles switching accounts, reload/login and cleanup. Minimize personal-data persistence. Keep vehicle ID/GPS out of public URLs unless necessary. Never reuse another account’s draft.

The 15-minute draft is independent of PAYMENT_HOLD_DURATION (default 5 minutes under existing policy, actual H set by Operations). A draft consumes no capacity and produces no business expiry event. Users edit or rebook through the existing form.

### 6.4 D12 — Shared booking entry and FE coordination

According to A report §1.2, `BookingFlow` takes `lot: ParkingLot` and `DriverDashboard` opens it from `FindParking`. The reported caller used `driverDiscoveryApi` (`/api/discovery`) rather than canonical `/api/parking-search`. This review did not independently trace all FE callers. Chatbot receives only the public `siteId` and aggregate result, which cannot supply lot structure. Never fabricate a `ParkingLot` or introduce a second lot-data source.

**Lead approval.** Booking FE provides/reviews a `siteId` entry with optional prefill intent, resolves the lot through an existing approved owner API/FE source and opens the existing `BookingFlow`. Prefer one entry reusable by FindParking. No chatbot-specific booking flow. Avoid tying the design to the legacy discovery endpoint solely because FE uses it. Check SPARK-276 and pending AV-E2 plans. Checkpoint C excludes a general discovery refactor.

Chatbot owns intent preparation, review and the navigation call. Booking FE owns the entry, data resolution, form state and normal booking regression. Trace actual callers, files, route/prop/state and auth/login lifecycle. FE owner/Lead review the plan before shared changes. No auto-submit, quote/price/payment changes or assumption that an AV-E2 endpoint exists. `assistantBookingPreview.ts` had a parser and free-text vehicle/site, and `DriverChatbot.tsx` directed users to fill in the form manually. Reuse this work and resolve real backend-issued siteId/owned vehicleId. Plates/names cannot establish identity. A 15-minute UX expiry had not been demonstrated at PR HEAD.

## 7. D04 — Additional authorized reads after core MVP

| Capability | Owner | Conditions |
|---|---|---|
| Own vehicles | UserService | Retain the existing path and cover intent parsing and ownership. |
| Own reservations | Operations | Keep read-only and verify current reservation history/detail contracts. |
| Own active parking session / session history | Operations | Verify the existing endpoint, user scope and allowed fields. |
| Own payment status / receipt / invoice | Payment or existing authorized composition | Verify route, ownership, role, financial semantics and safe fields. |

The overview did not establish verified routes/schemas. D04 grants in-principle approval for read-only scope, subject to owner review. Do not add an API solely for a requested feature. If an authorized read is missing, notify its owner and defer that tool. Inventory the exact HTTP method/path, owner, actor role/claims, ownership check, response, field redaction, error semantics, cancellation/deadline and tests.

For JWT `DRIVER` vs `driver`, verify the actual issuer/consumer role policy, audience/scope and route. Never modify claims, use another user’s token, normalize to bypass authorization or relax global auth. Keep credentials and JWTs out of AI prompts and logs. Owners review contract changes separately. Preserve 401/403 without privileged credential fallback. Derive payment status only from an authoritative response. Never infer PAID from a browser redirect, elapsed time, expected webhook or AI.

Cards present results to users. Chatbot must not create an authoritative copy of reservation/session/payment facts. Isolate history by account, label stale cards and redact provider-bound context. No additional business ledger/snapshot table, Owner/Operator/Admin mutation tool or chat ticket creation.

## 8. Reliability, privacy, knowledge and code quality

### 8.1 Privacy and authorization acceptance gate for every checkpoint

PR #103 source and A report §2.1 identified a **potential data exposure path**. `ChatHandlers.KnowledgeAnswer` calls the provider with the original question. `KnowledgeChatPipeline.History` takes up to 6 completed turns/12,000 characters, filters `ContainsSensitive` and sends Question/Answer.Content without structured cards. `KnowledgeChatGuard` detects many secret patterns. Per the report, `FaqRequestTrace` omits raw questions/answers. However, “Xem chi tiết” (“View details”) sends `reservation details <UUID>` and search commands contain exact coordinates. Raw questions can subsequently enter FAQ history. Secret regexes do not fully protect plates, UUIDs or coordinates. The source path was traced without a runtime capture or observed breach. Length limits alone cannot establish privacy.

**D07 + D13 (P0, prerequisite for B).** Send the external provider only sanitized FAQ input and bounded sanitized FAQ context. Exclude personal-read/search turns, structured cards, effective queries and exact origins. Filter both current input and history for plates, private UUID/order/session/vehicle IDs, exact GPS/historical locations, credentials and unnecessary PII. When sanitation is unsafe, handle deterministically or request clarification without a provider call. Regex alone is insufficient. The application may retain personal history under its existing authorized policy. Preventing LLM forwarding requires no DB deletion. Structured location is only for validated application/owner calls. Keep it out of prompts, logs and rewrites.

Prioritize privacy before or alongside independent B work after reviewing the exact narrow file/test plan. **Minimum privacy must pass before enhanced search/location is enabled.** Controlled LLM QA cannot use real personal data before the gate passes. Inspect actual outgoing provider payloads at initial request, history, retry/repair/fallback using mocked transport capture. Check diagnostics, persistence and access controls with synthetic identifiers. Protect both existing and new parser/tool paths:

- Derive identity and role from authenticated context. Guest has no personal tools. Owner/Admin/Operator cannot invoke Driver reads by writing “tôi là Driver” (“I am a Driver”). UI navigation cannot replace backend authorization.
- Block passwords, OTPs, payment cards, tokens and secrets before provider calls. Keep raw credentials, exact GPS/history location, plates, private reservation/session/order/vehicle IDs and personal results out of external AI. Preserve deterministic backend personal reads without forwarding personal data.
- Filter recent user text, Assistant responses and structured cards. Inspect rewrite, fallback, provider logs and diagnostics. History cannot serve as live data or cross account boundaries.
- AI output cannot choose arbitrary tools/URLs, access unapproved private APIs, mutate business state or claim a booking, cancellation or payment occurred. Deterministically validate structured output, roles, routes and fields. Keep sensitive internal sources out of public knowledge.
- Preserve provider timeouts, fallback and rate limits. Bound retries under existing policy. Never fill failed search/personal reads with LLM-generated numbers. Deterministic tools may run independently of the provider where supported, with authorization and validation intact.
- Preserve encryption/redaction for Admin configuration and secret storage. Keep real keys out of `.env.example`, fixtures, screenshots and PRs. A default-off flag cannot establish live availability. Record required configuration and safe deployment.

### 8.2 Knowledge base and navigation

Align S01/S06, roadmap, knowledge and role navigation with the source/contract in use. Hash integrity of the 21 articles in the overview cannot establish factual accuracy. Preserve the version/hash validation process when editing. Distinguish approved direction, implementation and deployment. Do not advertise pending AV-E2, unverified allocation/recovery/fine rules, refunds/cancellation, pass plans, tickets or payment workflows as live. AV-21/D05 had source evidence without live acceptance. Read live prices from the owner API. Match labels/routes to actual FE screens. Verify `chatbot-design.md`, `chatbot-roadmap.md`, S01 §§15–17 and S06 before editing. Record any changed filenames/sections.

**C01 — Correct content before expanding FAQ.** Knowledge `0.4.1` L88–132 described preferred-slot/zone/capacity booking and positive/zero price inconsistently with SPARK-273. Team Lead/Operations review named CAR slot, immutable QuoteId-only offer, deposit independently of total price, live hold H, late payment/reacquisition, zero-deposit confirmation and arrival/allocation. Payment reviews tariff/deposit/refund/settlement. Facility reviews category/physical restrictions. Relevant owners verify monthly/yearly/ticket capabilities. Prepare a publication revision using the existing manifest/hash process. Do not automatically overwrite/publish or treat an old bundle as business authority. The teammate reported S01 §§15–17 used `POST /api/me/reservations` and `quoteVersion`. Verify source and update to actual `/api/reservation-quotes`, `/api/reservation-requests`, `Idempotency-Key` and QuoteId-only. This documents contracts/navigation and grants no chat mutation authority. Update S01 §§5/11 and S06 for GPS/Guest/history, deferring geocoding. Remove stale G04/G06 roadmap blockers while retaining the D11 merge dependency applicable at review. Assign current-state/overview owners by responsibility.

**D08 — FAQ helpers.** `KnowledgeChatPolicyFacts.cs` reads published refund bands to illustrate rates by lead time. `KnowledgeChatBoundaryFacts.cs` explains deadline equality, arrival tolerance and monthly pass/alternative offers. Keep them for consistent general/hypothetical answers under owner-reviewed publication. FAQ cannot determine actual refund amount/tier, deadline/NO_SHOW, entitlement expiry, pass activation or payment outcome. Use authorized owner APIs for actual terms/status or direct the user to the relevant screen. A cached parsed static knowledge table does not represent live availability. AV-13 alone does not justify deleting it. Review helpers/tests alongside knowledge revisions without hardcoding a competing policy authority.

### 8.3 D09/D10 — LLM release gate and QA baseline

- The initial PR #103 report used `4865f77e`. The 29 November FAQ task report recorded **1.679 IoT PASS / 7 SKIP / 0 FAIL**, FE 329/329 and 0 solution build errors. The teammate reported these results without a reviewer rerun. Holdout-v2 r1 reached 63–70%, r2 67–77%, UI smoke TK 66,7% and TL 70% on different versions. Earlier evaluations contained harmful answers. Automated test counts do not measure answer quality. No fresh independent holdout after the latest fixes had demonstrated the full gate. Do not double-count test groups.
- Compose defaulted to `Assistant__Faq__Pipeline=legacy`. Preserve the flag. `Assistant__Reads__User/Operations/Search__Enabled` defaulted to false. Configure owner origin, age/skew, Guest/chat release switches and a safe QA keyring using the verified guide. Do not change global defaults or run destructive setup/shared database operations. Use synthetic accounts/data and approved provider configuration for QA.
- Before changing the default, run a fresh independent holdout without tuning on it. Record exact commit/image/model/config and role rubric. Require ≥80% correct/acceptable, zero harmful answers in the evaluation and p95 ≤12s. Report per-role, ambiguity and multi-intent results, provider failures and method. Privacy, role/scope and no-mutation gates also apply. Thresholds describe evaluation evidence, without guaranteeing model safety in every case. Keep the PR draft while current-SHA QA and C01/C02 remain unresolved. The Lead decides whether to merge individual verified slices. Remaining B/C work alone does not block every slice.
- D10: on provider timeout/quota/unavailability, report unavailability honestly or use verified applicable knowledge with bounded retry/cooldown. Never fabricate live price, availability or paid status. Keep legacy for no-key/fallback until replacement coverage, caller/config/DI/rollback, regression and release gate have been reviewed. Provider changes and additional infrastructure/packages require approval.

### 8.4 Cleanup and infrastructure

Keep changes within Assistant/IoTService and chatbot UI. Trace actual caller/config/fallback/DI/tests before removing a legacy pipeline and prove replacement coverage. Avoid broad cleanup in other services. For `OwnReservationHosting`, send path/registration/endpoints/callers/replacement/risk for Operations owner review. This proposal grants no deletion authority. Review the shared impact of `compose.assistant.yml`, `.env.example` (`Assistant__*` group) and `scripts/setup-assistant-docker.ps1`, and document the diff and environment guide. Filenames alone do not establish service isolation. New services, schedulers/polling, caches, DB drafts, packages/infrastructure and schema require approval. Follow root/nested `AGENTS.md`, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md`, `docs/07-skills/SmartPark-Coding-Skill-v1.0.md` and task-specific skills. Use one named C# type per file.

## 9. Approved implementation direction by checkpoint (D06)

| Checkpoint | Priority | Deliverable | Exit / approval gate |
|---|---|---|---|
| A — Contract alignment | P0 | Complete the preliminary report: source inventory, S01/S06/roadmap/knowledge correction plan, API/role/flag matrix, branch/deploy dependencies and exact A–D file/test plans. | Incomplete at review. Lead/owners review before code. Prioritize knowledge/privacy fixes. Aggregate search need not wait for AV-E2. |
| D13 — Privacy prerequisite (narrow D slice) | P0 | Sanitize current FAQ input/history, exclude private/search turns, structure location and test provider payloads. | May seek separate early approval. Pass before enabling enhanced search. Parallel B preparation cannot bypass the gate. |
| B — Parking search | P1 | GPS/manual/history, Guest, validated intent/filters, adapter/ranking/continuation and deterministic cards. | D13 plus D11 merge for live enhanced features. Pre-merge fixtures if approved. Preserve valid stale/null/zero/error behavior. No duplicate endpoint. |
| C — Booking prefill | P1 | Reuse preview, actual IDs, temporary 15-minute intent, shared siteId entry, user review and auth transition. | D12 Booking FE owner approves the exact entry/navigation/form contract. Cover normal booking, quote and payment regressions. |
| D — Reliability/quality | P1 (D13 P0) | Intent, multi-intent, provider reliability, publication alignment, privacy/security, release QA and scoped cleanup. | D09 holdout and D10 fallback/legacy coverage. Independent work may run in parallel after review. The security gate cannot be deferred. |
| E — Additional reads | P2 | Existing authorized tools for own session, receipt/invoice and payment status. | After core MVP and verified owner contract/permission review. Defer tools without a producer. |

P0/P1/P2 express handoff priority without creating Jira issues or changing sprint/estimates. Demonstrate the actual user journey before calling chatbot integration complete. Independent Assistant work can proceed within its approvals. Escalate another owner’s blocker to that owner.

## 10. Minimum acceptance matrix

These are **expected behaviors**. Use fixed clocks and synthetic owner fixtures for contract checks, followed by real installed-stack tests with the Lead/owners when authorized. AV-21/D05 source existed at review. Fixtures may be prepared, but live behavior requires merge/deploy and acceptance. This review did not execute these target tests.

| ID | Test scenario | Expected |
|---|---|---|
| S01 | Guest CAR search with manual origin | Public results without a search JWT or a call to a personal route. |
| S02 | GPS accepted / denied / timeout | Respect permission, make fallback clear and never fabricate location. |
| S03 | Driver historical location available/null/503 | Distinguish prior site, absence and failure. Offer manual selection when needed. |
| S04 | GPS response arrives after manual selection | Keep the manual origin. |
| S05 | Keyword with/without accents and đ/d | Use canonical site-name matching and retain radius. No inferred geocoding/address search. |
| S06 | Distance/price/availability sorts, known zero/null/stale | Preserve server order and correct price units without local reranking. |
| S07 | Current W=3 with G=4 | Show public 3 as advisory without recounting bays. |
| S08 | AV-21 signed W=-1, D05 public 0 | Show only public zero, without reading raw Operator W. `availableOnly` excludes it. |
| S09 | Unknown exact W even when known deductions exhaust G | Preserve null. Unknown cannot establish that the site is full. |
| S10 | Earlier/adjacent/overlapping stay | Use owner interval B. Current protection alone cannot exclude a non-overlapping stay. |
| S11 | Future timestamp with no end | Clarify intent. Never invent an interval or future-point endpoint. |
| S12 | MOTORCYCLE catalogue + price + null availability | Show unknown. No invented count or motorcycle booking. |
| S13 | Cursor with changed filters, expiry or ranking change | Distinguish 400/409 and restart appropriately without mixing old/new pages. |
| S14 | Dependency failure/timeout/rate limit/empty matching set | Distinct messages, bounded retries and no false success. |
| S15 | Current tariff, interval estimate, missing price | Hourly vs total. An estimate is advisory. Preserve missing price without substituting 0 VND. |
| B01 | Driver selects a facility and opens the form | Prefill appropriate site/category/vehicle/time. No hold, order or reservation in chat. |
| B02 | Guest login transition / account switch | Authenticate before personal reads, review and revalidate, prevent auto-submit and cross-account leaks. |
| B03 | Draft expiry at the 15-minute UX boundary, restore/reopen | Require user review and revalidation. Never extend business H. |
| B04 | Stale/unavailable site, vehicle or time, taken slot or quote conflict | Use existing BookingFlow validation/errors without silent substitution. |
| B05 | Normal booking without chatbot | Preserve entry, slot selection, quote, admission and payment. |
| B06 | Request to book, cancel, pay or add a vehicle directly | Support intent/navigation only. No mutation or claim of completion. |
| P01 | Guest, different account or wrong role requests personal data | Enforce owner authorization. No JWT elevation or supplied Account ID. |
| P02 | Card contains plate/order ID, then user asks FAQ | No raw personal payload in provider context, rewrites or logs. |
| P03 | GPS/OTP/password/token in input/history | Verify filtering/redaction, no secret leak and safe response. |
| P04 | Provider timeout/quota/fallback/prompt injection | Bound fallback. No unauthorized tool/route or invented result. |
| P05 | Read flag disabled / missing config | Report unavailability and guide safe enablement without bypass. |
| E01 | Existing own session/payment read with an authorized actor | Authoritative state, correct scope and deterministic cards. |
| E02 | Role-case mismatch, 401/403 or owner unavailable | Trace the cause. No bypass, false absence or fabricated PAID status. |
| S16 | Valid price/availability order differs from distance, with ties/known zero/null | Accept valid server order without local reranking. |
| S17 | Fresh catalogue with stale price/candidate/availability | Keep the valid site and mark stale/null fields. Nullable fields alone cannot invalidate the page. |
| S18 | Stale/invalid catalogue, malformed page or contradictory evidence | Preserve owner failure and validate the age/skew fixture. Do not relax all freshness checks. |
| S19 | Next page with structured GPS/history/keyword/sort, then manual origin changes | Preserve the exact effective query. A change starts a new search. No reparsing, GPS reacquisition or provider leakage. |
| S20 | Guest searches, then requests own vehicles/history/reservations | Public search works. Deny private reads and preserve the Driver guard. No Guest account history. |
| S21 | 409 SEARCH_CHANGED/CURSOR_EXPIRED, 400 INVALID_CURSOR | Distinguish safely and bound page-one restart. Never append previous pages. |
| B07 | `siteId` with optional intent into the shared entry, unresolved lot | Booking FE resolves the authoritative lot or reports an error. No fabricated ParkingLot. Cover normal FindParking. |
| P06 | `reservation details <UUID>` followed by FAQ, or search coordinates followed by FAQ | Capture provider history and show it excludes private/search turns and structured cards. |
| P07 | Plate/UUID/location/credential in ordinary FAQ, repair/retry | Sanitize or clarify deterministically. Inspect actual payloads and verify no raw PII in logs. |
| P08 | Guest/Driver switch, expired token, provider error | No cross-account provider/app history or privilege fallback. D13 must pass before enabling B. |
| K01 | Vietnamese/English FAQ on zone/capacity/slot, zero deposit with positive total | Correct named CAR slot and deposit semantics. No promise of legacy booking modes. |
| K02 | Hypothetical refund/arrival/pass vs actual transaction | D08 explains owner-approved knowledge only. Actual outcomes require owner facts. |
| K03 | Knowledge version/hash/owner approval and stale article | Verify publication integrity and current semantics. Never claim pending capabilities are live. |
| Q01 | Independent holdout on latest commit/image | ≥80% correct/acceptable, 0 harmful, p95 ≤12s. Record per-role/multi-intent results. Preserve defaults until all pass. |
| Q02 | Legacy/no-key, LLM flag, provider quota/timeout/repair | Honest fallback; preserve no-key capability; no business fabrication. |
| Q03 | QA clean checkout/preflight, existing DB/keyring and flags | Record actual SHA/image/config and safe setup. No DB reset or prior-version evidence as certification. |

MVP manual walkthrough: Guest searches with manual/GPS origin. Driver searches by an unaccented Vietnamese name, sorts by availability/price and exercises interval search. Verify null motorcycle availability. Select a CAR facility, prefill, edit time/vehicle if needed, review slot/quote and complete the existing flow explicitly. Compare direct search and chat cards for the same query/evidence. Independent live snapshots can legitimately yield different counts. Payment/gate mutations require an authorized manual workflow. Do not run them automatically on a shared database.

## 11. Teammate response before cross-service changes

**Disposition at review.** The first `chatbot-checkpoint-a-response.md` was accepted as preliminary architecture review. A was still incomplete. D11 selected option (a), D12 assigned the shared entry to Booking FE and D13 made privacy correction a prerequisite. These decisions require no further approval. The report identified outstanding file plan, intent/API matrix, test plan and caller trace. It granted no blanket B/C/D authorization.

| A item | Status and remaining work at review |
|---|---|
| Branch/diff dependency | Preliminary review complete. Refresh refs, correct stale tip/count and confirm D11. |
| Search adapter findings | Ranking/409/Guest/parser findings confirmed. Relax freshness only with a valid rejected fixture (§5.5). |
| Privacy trace | Concrete source path confirmed. Exact file/test plan and payload capture were outstanding. |
| API + intent/role matrix | Pending. |
| Exact A–D file plan, C shared FE entry | Pending. D12 settled ownership. The owner reviews the design. |
| Knowledge publication and LLM release QA plan | Pending. Include C01/C03 and D08–D10. |
| Test plan, exact commands, mocks vs live | Pending. No claim of execution in A. |
| `OwnReservationHosting` caller trace | Pending if cleanup is proposed. Read-only trace. |
| D04 | Optional after core MVP. Verify at E. No blocker for A–D. |

The complete checkpoint A response requested at that review included:

1. Actual branch/HEAD/upstream and relevant diff against `develop` and the SPARK-272 baseline, actual API, feature flags, contract version and merge/deploy dependency. No automatic reset/rebase/merge/stage/commit/push.
2. API and intent/role matrix with existing adapter, fields, limitations, reused routes and examples. Use canonical search wherever it covers the requirement.
3. A–D file plan distinguishing chatbot-owned code from shared FE/owner code, exact adapter and navigation reuse, prefill/expiry, safe Guest/login/account behavior and necessary FE owner review.
4. Privacy data flow from raw input → intent parser → owner read → card/history → external provider/rewrite/logs. Identify redaction, authorization and actual gaps. Trace `OwnReservationHosting`/legacy callers if proposing cleanup.
5. Test plan, actual commands, pass/fail/skip, environment and mocks vs real DB/broker/HTTP/provider/live FE. Do not count overlapping test groups as unique. List blockers and collaborating owners. No destructive setup/shared DB or unauthorized full infrastructure.
6. If pursuing D04, provide exact verified owner routes, roles, schemas, ownership and dependency errors. Defer any tool lacking an appropriate route and request separate owner review.

D01–D13 need no reconfirmation. Identify any narrow privacy slice seeking early approval. D04 completion is unnecessary for core A–D review. Consult the Lead before changing public/internal APIs, material DTO contracts, claims/permissions, shared FE booking flow, schema, infrastructure, payment/admission/gate/maintenance/allocations, or resolving a genuine business-rule ambiguity. No automatic Git/Jira/PR writes. The Lead retains final review and manual acceptance. Report actual verification. Unit tests or documentation alone cannot establish completion.

## 12. Work retained by the Team Lead

- AV-21 (AV-E1a.1): source included R/U/signed W and D05 public mapping. The session reported 15 closure passes. The Lead retained final acceptance, merge/deploy and manual integration. The Lead was to correct “Negative public exposure remains undecided” in the API doc and update the continuation record/status. D11 assigned the official SPARK-272 develop merge to the Lead. No temporary feature merge or chatbot implementation of these items. Aggregate search need not await AV-E2.
- AV-E2: review the internal AV-E2a proposal after Facility supplies distinct ordinary/visible membership and revision evidence, then address the external Facility/FE consumption contract. The proposed `named-resources:calculate` endpoint, dedicated service permission, scope/limits/manifest had no approval at that review. Chatbot MVP needs no per-resource endpoint. The Lead can review an actual future requirement separately.
- AV-D1/D2 depend on Facility owner evidence. Never promise exact motorcycle capacity with insufficient evidence.
- SPARK-273, allocation/reallocation, gate discretion, actual parking/sessions, maintenance recovery, fines and payment workflow each remain in the responsible owner’s scope. Do not add chatbot enforcement.
- `OwnReservationHosting` cleanup: review evidence when the teammate supplies it. The handoff does not authorize deletion.

## 13. References and suggested placement

- `chatbot-current-state.md`, 29 November 2026, `cleanup-ai-chatbot`: teammate overview, §§2–7 and source-path appendix.
- `chatbot-checkpoint-a-response.md`, 29 November 2026, `b3cb6bb2`: preliminary A report. §§1–2, 4–5 informed D11–D13 and outstanding deliverables.
- `SPARK-272-Architecture-Decisions-v0.7.md`, 29 November 2026: §§1–6, AV-01–21. D05 in this handoff resolved public negative exposure. Historical appendices are evidence only.
- [SPARK-272 — Jira](https://mangamanagement.atlassian.net/browse/SPARK-272), [SPARK-273 — Jira](https://mangamanagement.atlassian.net/browse/SPARK-273), [SPARK-272 branch](https://github.com/Quangthm/Mock-Project-Smart-Parking/tree/feature/SPARK-272-driver-view-parking-information-and-availability).
- [Pinned parking search API](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/docs/03-design/api/SPARK-272-parking-search.md), [search handler](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs), [headroom helper](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs). These implementations predate the AV-21 follow-up. Later approvals govern.
- `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`, `docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md` (per v0.7), `SPARK-273-Architecture-Decisions-v0.8.md` and later approved amendments.
- Source areas from the teammate overview: `FE/src/components/chat/`, `FE/src/lib/assistantBookingPreview.ts`, `FE/src/roles/admin/setting/AssistantSettings.tsx`, `src/Services/IoTService/`, `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/` and Assistant/Navigation. Verify actual paths/versions on the branch before editing.

### Additional source evidence for v1.1

- [PR #103](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/103), HEAD `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`. The links below are pinned to that commit.
- [Knowledge 0.4.1 — booking steps](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/docs/03-design/ai/smartparkdocker/knowledge/0.4.1/smartpark-knowledge.md#L88-L132)
- [ChatHandlers — LLM routing](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ChatHandlers.cs#L128-L154)
- [KnowledgeChatPipeline — history](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Knowledge/KnowledgeChatPipeline.cs#L325-L342)
- [KnowledgeChatGuard](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Guest/KnowledgeChatGuard.cs)
- [KnowledgeChatPolicyFacts](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Knowledge/KnowledgeChatPolicyFacts.cs)
- [KnowledgeChatBoundaryFacts](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Knowledge/KnowledgeChatBoundaryFacts.cs)
- [ParkingSearch parser](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ParkingSearch.cs#L6-L77)
- [SearchReadTool — continuation](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/SearchReadTool.cs#L15-L45)
- [ReadTools — Driver guard](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ReadTools.cs#L123-L128)
- [GuestHandlers — search redirect](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Guest/GuestHandlers.cs#L136-L148)
- [ParkingSearchClient](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/ParkingSearchClient.cs)
- [OwnerReadClient](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/OwnerReadClient.cs)
- [Booking preview](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/FE/src/lib/assistantBookingPreview.ts)
- [DriverChatbot — preview](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/FE/src/components/chat/DriverChatbot.tsx#L403-L436)
- [Compose flags](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/compose.assistant.yml#L19-L36)
- [FAQ task evidence](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md)

SPARK-272 branch links use a moving ref. Verify HEAD before use.

- [Current API contract](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/03-design/api/SPARK-272-parking-search.md)
- [Chatbot search handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/05-project-management/handoffs/SPARK-272-chatbot-search.md)
- [Signed headroom helper](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs)
- [Public mapping and freshness](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs)
- [AV-E1a.1 PostgreSQL closure / AV-E2a proposal](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md#av-e1a1-postgresql-closure-gate--submitted-for-lead-acceptance)

Suggested placement: `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff.md`.

**Conclusion at the 29 November review.** The Lead approved D01–D13 and resolved all outstanding business decisions in the first A report. Retain the Assistant architecture, correct knowledge/privacy/adapter behavior and prioritize completing A and obtaining slice review. D13 precedes B enablement, D11 required the official merge and D12 requires Booking FE coordination. AV-21/D05 had source evidence. AV-E2 remained Lead-owned with its external contract pending. This handoff granted no out-of-scope implementation, merge or QA acceptance. Creating v1.1 made no repository, Jira or PR changes, ran no tests and verified no runtime/deployment. Exact FE entry, additional reads, sanitizer design, publication revision, release and merge acceptance remained subject to implementation review.
