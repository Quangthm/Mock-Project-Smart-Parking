# SmartParking — Technical Lead handoff to Facility / 3D owner

**Date:** 2026-12-01 (Asia/Ho_Chi_Minh)  
**Scope:** SPARK-244, SPARK-403–409 and SPARK-393/394/395/399; integration with SPARK-272 availability and SPARK-273 reservation.  
**Authority:** Technical Lead's approved F-D01–F-D10, SPARK-272 architecture v0.11, D18–D20, approved AV-30.1, and latest review dispositions F-A11–F-A14 as amended below.  
**Status:** Targeted reconciliation and independent CP0-A / 407-A1 work authorized. Other implementation packages and runtime activation remain separately gated. This is the current handoff, not authorization to merge the whole Facility branch.

## 1. Read this first — continue, do not restart

The Technical Lead reviewed the complete Facility package (nine Plans, eleven review/contract files, consolidated handoff 11 and primary-agent prompt 12). The overall Facility architecture is accepted. Preserve the useful existing plans and source inventory. Only reconcile superseded v0.10 proposals and unresolved material dependencies; do not repeat the previous broad planning exercise.

The Lead agrees with the review recommendations F-A11–F-A14 and explicitly revises F-R03: **deletion-first refactoring is allowed.** Within an authorized package, you may delete an obsolete worker or implementation before extracting/recreating its necessary behavior, if that is the simpler implementation order. The final result must contain all necessary behavior and materials to fulfill the approved architecture. Do not require a temporary legacy implementation, pre-extraction adapter, dual path, or intermediate compatibility proof merely to permit deletion. This is an implementation-order decision, not permission to ship broken intermediate code, omit a required capability, create new infrastructure, or bypass the scope/approval and final regression gates. In particular, the old maintenance ticker does not have to survive as a class or worker. Its genuinely required activation/refresh behavior must be accounted for in the final solution; if an existing mechanism is missing or a new one would be necessary, return that dependency/decision to the Lead rather than silently inventing one.

### Updated coding rules — binding

1. Delete obsolete or incorrect implementations when the approved replacement makes them unnecessary, including redundant workers, handlers, tokens, registrations, and associated code.
2. No legacy migration plan by default. Do not introduce compatibility adapters, dual execution paths, old-message draining procedures, or elaborate recovery mechanisms for development-only data.
3. Preserve genuinely working functionality. Do not remove unrelated code, shared contracts, or behavior still required by active services merely because it is old.
4. Maintain financial and concurrency correctness. Development-stage cleanup does not justify losing genuine payment evidence, introducing duplicate financial effects, or breaking capacity guards.
5. Regression testing remains mandatory. Verify affected workflows and relevant cross-service dependencies after changes.
6. Approval remains mandatory. The agent must explain what it intends to delete, why, what replaces it, and the regression risks before modifying anything. No automatic commits.

Use applicable AGENTS.md, ai/AGENTS.md, ai/rule.md, ai/architecture-reference.md, SmartPark Coding Skill and nested repository instructions. Prefer Clean Architecture and existing patterns, one named C# type per file, the smallest sufficient implementation, and actual deletion of superseded code instead of unused compatibility scaffolding. Do not create another availability algorithm. No business polling, new worker/scheduler, cache, persistent calculated state, dependency, schema, credential or infrastructure without approval. Required committed fact outbox delivery is not business polling. No silent architecture assumptions: unresolved business rules, contract semantics, ownership, new infrastructure and material scope changes go back to the Lead with evidence and a recommended smallest solution. Ordinary implementation details within approved scope do not require another architecture round.

## 2. Baselines and evidence — do not mix branches

| Item | State and provenance |
|---|---|
| Repository | Quangthm/Mock-Project-Smart-Parking |
| Official develop / December 4 demo | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a`, previously independently verified PR #122 merged baseline; exact-only public availability and v2 cursors |
| SPARK-272 feature branch | `feature/SPARK-272-driver-view-parking-information-and-availability` |
| Latest published Operations commit | `9b309ef7ea33065b4715df0cb0a337ba000d3291` — independently retrieved; 16-file inventory matches .3b report; actual contract source inspected |
| Previous .3a published baseline | `628fc47fe2535154bf6f9e5cca9893e700ee894f` — accepted and independently reviewed |
| Public .2a published baseline | `847ccadc3699d06f491ed816456bac96a6daf69a` — accepted |
| Facility branch | `feat/SPARK-244-realtime-monitoring`; reported local worktree SmartParking-244 at `73fbe5265e4561c1315bfd7bbd2ac198a3ad0086`, parents reported as historical Facility `2df801ae27601e48bd2fc20aa87bd40237d49af0` and develop `27053eab...` |
| Facility local state | Reported ahead 44 of remote and 24/0 vs develop at prior inspection, unpushed merge; preserve existing `.opencode/opencode.json` change. Primary checkout branch 340 and its backup dump are outside scope. Reverify actual state. |
| PR #105 | Previously reported/inspected CLOSED, unmerged. Do not reopen or merge wholesale. |

Governing source: [SPARK-272-Architecture-Decisions-v0.11.md, pinned](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.11.md), normative §§1–9 (historical v0.7 annex is evidence only). [Active task record](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md). Latest explicit Lead approvals, including this deletion-order amendment, take precedence over older proposals. The pinned v0.11 status text predates the Lead's A09 acceptance and publication; do not interpret its older "local/pending" status as current.

### Operations checkpoint evidence

- AV-E2c.2a: 76 distinct controlled passes + one isolated PostgreSQL C02 pass; 18 repeat evidence captures are not distinct tests. Public exact/minimum/unknown projection is accepted on feature branch, not activated in demo develop.
- AV-E2b.3a: A08 accepted, 39 distinct controlled passes, zero reported failures/skips; published source/test assertions independently reviewed. Canonical visible occupation extension delivered.
- AV-E2b.3b: A09 accepted at reported controlled level, 24 new transport + 2 pass-plan + 3 public cases = 29 distinct final passes, zero unresolved failures/skips, 30 total executions including one corrected alias defect. Published at the SHA above. Actual private request parser, validator, handler, response writer, auth scheme, guard and settings were independently inspected for this handoff. Complete post-push review remains a separate gate; this handoff is not a declaration of live security/integration acceptance.
- AV-E2b.3c: A10 authorizes bounded isolated PostgreSQL qualification **conditional on** successful independent .3b post-push source review; Operations owner only. Real database command counts, concurrency/latency and cleanup remain to be qualified.
- AV-E2b.4: not authorized. No actual Facility signer, live trust deployment or end-to-end Facility/Operations/FE integration accepted yet.
- Facility review package: agent-reported documentation/readback/link/JSON checks only. No fresh product build, PostgreSQL, broker or browser test in that assignment. Local Facility merge is not independently inspected remote source. Historical C02 minimum 56 is now an accepted Operations isolated test result, not a fresh Facility test; AV30 W40→35 remains a target example.

Do not repeat accepted Operations tests because the older Facility plan says they are pending. Run affected regression tests only for actual new changes. Do not auto-fetch/merge/switch/stage/commit/push/reset/stash or edit Jira/PR metadata. A Git integration needed to consume the feature branch must be separately approved; reading pinned source is sufficient for contract alignment now.

## 3. Service ownership and settled rules

| Owner | Authority |
|---|---|
| Facility | Registered sites/units/slots, exclusive category membership, structural/admin eligibility, fixed backup, maintenance/emergency restrictions, publication, model/mapping, end-user authorization and authorized layout composition |
| Operations | Actual recorded occupation/session/location, entry/move/departure guards, reservations, allocations, accepted terms, policies, canonical G/W/B calculation, entitlement reconciliation and affected-occupant notification recipient resolution |
| Payment | Genuine financial execution and financial disposition |
| FE / 3D | Render authorized composed result, maintain view generation and selected mode, refresh via supported event/manual/reconnect path; no authoritative local capacity calculator |

Facility local change + audit + required authoritative fact commit atomically. No synchronous Operations acquire/approval token, commitment-impact veto, completion receipt dependency or remote acknowledgement. Outbox capture failure rolls back the mutation; downstream broker/Operations outage after commit delays reconciliation, not Facility success. Preserve local authorization, row/site locks, genuine historical identities and concurrency guards. Operations reconciles asynchronously under its own guards. Removed/occupied slot retains actual session and historical identity: do not fabricate movement/departure, close session, auto-relocate active occupant or execute duplicate financial recovery. Future independent unfulfilled entitlements are distinct and handled by D08/SPARK-402. Payment executes financial effects. Gate/headroom warning with explicit acknowledgement or override does not relax genuine physical exclusivity.

D18 Option B: request-only `structuralObservedAt` input-age check for private availability. No structural validity certificates, response timestamps or delivery-age qualification. Internal DB evaluation time remains authoritative for Operations.

D19: preserve existing public .2a behavior and freshness; simplify upcoming .2b producer and private contract only. Accept advisory lag from independent commits. No second owner read, version chase, distributed lock, response validity lease or boundary synchronization to eliminate transient lag.

D20: reuse actual existing maintenance activation events and realtime paths; if absent, report the dependency. No new scheduler or worker without approval. Publish future schedule at actual commit, not only at activation. Half-open effective intervals `[start,end)` and explicit open end. Actual amendments/cancellation/manual release are committed facts; finite natural end does not fabricate a business release, audit action or vehicle departure. See §7 for deletion-first permission.

New synchronous user/service authorization uses JWT, established role and applicable tenant/site/resource assignment. No new granular end-user permission checks. **Current SPARK-273 reservation saga is the explicit exception**: preserve approved broker eligibility/payment flow and established event trust. Do not redesign other existing auth paths under this assignment. Anonymous public search remains anonymous.

## 4. Published private resource availability contract — consume, do not redesign

**Actual implemented .3b contract**, read from published source at `9b309ef7ea33065b4715df0cb0a337ba000d3291`. This replaces P01 and the earlier private DTO/JSON examples in Facility Report03/08 and Plans. Use the exact wire below, not a new interpretation of historical handoffs.

### 4.1 Endpoint and trust

`POST /internal/discovery/v1/resource-availability:read`

Only exact selected canonical POST; no path base, query string, trailing/encoded/case alias or alternate raw target. Send `Content-Type: application/json` (UTF-8; charset optional or utf-8), no Content-Encoding. `Authorization: Bearer <dedicated Facility service JWT>`. Not a browser route. No shared `X-Service-Key` fallback. Existing legacy internal and pass-plan auth remain intact.

Named Operations scheme `FacilityDiscoveryService`, policy `FacilityResourceAvailabilityRead`.

JWT payload, exact names and values (illustrative; iat/exp are actual UTC Unix seconds at signing, not fixed constants):

| Claim | Requirement |
|---|---|
| `iss` | `SmartParking.FacilityService` |
| `sub` | `SmartParking.FacilityService` |
| `sender` | `SmartParking.FacilityService` |
| `aud` | sole audience `SmartParking.OperationService` |
| `permission` | string `discovery:resource-availability:read` (service capability, **not** an end-user permission) |
| `tenantId` | nonempty UUID string, signed, must match body binding |
| `siteId` | nonempty UUID string, signed, must match body binding |
| `iat` | positive integer Unix seconds, no more than five seconds in future |
| `exp` | integer Unix seconds, later than iat, lifetime at most 60 seconds; valid under five-second clock skew |

RS256 only, trusted RSA public key ≥2048 bits; no ambiguous claims/duplicate JSON properties, no multiple Authorization values or comma-separated tokens, header length at most 8192 characters. Do not forward browser JWT, share Facility private key with Operations, or create production credentials now. Actual signer lifetime selection, key custody/distribution/rotation and production trust deployment remain P02/.4 decisions. The verifier's 60-second maximum is implemented behavior, not a claim that a production issuance lifecycle is agreed or installed. Use an authenticated assigned-site Operator grant before minting service credentials in later approved integration. Do not use SLOT_OVERRIDE for monitoring. Preserve mutation-specific grants and unrelated legacy access paths.

### 4.2 Request JSON

Example: complete registered CAR population of one bay, authorized view containing only a motorcycle bay. IDs/timestamps are illustrative controlled fixture values; real requests supply actual registered identities and current observation time.

**Example request** with one ordinary registered CAR bay and a view containing only a motorcycle bay, at the fixture’s controlled time:

```json
{
  "binding": {
    "tenantId": "10000000-0000-0000-0000-000000000001",
    "siteId": "20000000-0000-0000-0000-000000000001",
    "configurationVersion": "30000000-0000-0000-0000-000000000001",
    "modelAssetRevision": "asset-17",
    "registeredMappingRevision": "map-42",
    "category": "CAR",
    "evaluation": {"mode": "current"}
  },
  "structuralObservedAt": "2026-12-01T09:00:00Z",
  "registered": {
    "pointComplete": true,
    "stayComplete": false,
    "resources": [
      {"slotId": "00000001-0000-0000-0000-000000000000", "eligibleAtPoint": true, "eligibleThroughoutStay": null, "fixedBackup": false}
    ]
  },
  "visible": {
    "complete": true,
    "resources": [
      {"slotId": "00000002-0000-0000-0000-000000000000", "vehicleType": "MOTORCYCLE", "eligible": false, "fixedBackup": false}
    ]
  }
}
```

**Illustrative response** when the CAR bay is available and the motorcycle bay is occupied:

```json
{
  "success": true,
  "traceId": "example-trace",
  "data": {
    "binding": {
      "tenantId": "10000000-0000-0000-0000-000000000001",
      "siteId": "20000000-0000-0000-0000-000000000001",
      "configurationVersion": "30000000-0000-0000-0000-000000000001",
      "modelAssetRevision": "asset-17",
      "registeredMappingRevision": "map-42",
      "category": "CAR",
      "evaluation": {"mode": "current"}
    },
    "pointComplete": true,
    "stayComplete": false,
    "visibleComplete": true,
    "g": {"quality": "exact", "exact": 1, "minimum": 1},
    "w": {"quality": "exact", "exact": 1, "minimum": 1},
    "b": {"quality": "inapplicable", "exact": null, "minimum": null},
    "resources": [
      {"slotId": "00000002-0000-0000-0000-000000000000", "actuallyOccupied": true, "occupiedAtTarget": true, "calculation": null}
    ],
    "outcome": "evaluated",
    "reason": null
  }
}
```


### 4.3 Required request semantics

- Exactly four top-level keys: `binding`, `structuralObservedAt`, `registered`, `visible`. All nested keys shown are required, including required explicit nulls. No unknown/duplicate properties. No requestId, schemaVersion, ordinaryMembership, visibleMembership, flat union, eligibilityValidFrom/Until, extra clocks or physical manifest.
- `binding` contains nonempty tenant/site/configuration UUIDs, nonblank modelAssetRevision and registeredMappingRevision (each ≤128 UTF-16 code units), exact `category: "CAR"`, and `evaluation`.
- Exact evaluation discriminators and field sets: `{"mode":"current"}`; `{"mode":"futurePoint","targetAt":"2026-12-01T10:00:00Z"}`; `{"mode":"interval","startAt":"2026-12-01T10:00:00Z","endAt":"2026-12-01T11:00:00Z"}`. UTC Z, end > start. No irrelevant time fields, even as null. Explicit futurePoint remains futurePoint at equality with DB evaluation time; W remains unknown. Interval is original `[S,E)`; Facility does not apply the Operations commercial buffer. Future target/start ≤7 days; stay ≤24 hours. Server preliminary lookahead admits five-second skew; final check uses internal authoritative DB time.
- `structuralObservedAt`: actual structural evidence observation in UTC Z, not last scan, idle bay age or response timestamp. One age check before canonical retrieval against configured limit. Exactly max age accepted; older returns 504 with no reader call; >5s future skew invalid. No age recheck at delivery. Input crossing the age threshold during an otherwise valid evaluation does not invalidate the result.
- `registered.pointComplete` and `registered.stayComplete` are independent exhaustive stock assertions; resources are registered CAR members, not only ordinary eligible stock. Each row requires `slotId`, nullable `eligibleAtPoint`, nullable `eligibleThroughoutStay`, nullable `fixedBackup`. Outside interval: stayComplete=false and eligibleThroughoutStay=null. Stay eligibility true with point eligibility false is contradictory. Restricted/inactive/backup/unknown eligibility does not erase membership. Complete empty differs from incomplete empty.
- `visible.complete` describes the authorized view population, not whole-site stock. Rows require `slotId`, `vehicleType` (CAR, MOTORCYCLE or null), nullable `eligible` (requested category at point or original stay), nullable `fixedBackup`. Visible-only members allowed. Consistent registered/visible overlap allowed; duplicate IDs within each population forbidden. Contradictory category/known eligibility/backup rejected. Visible known CAR absent from an applicable complete registered population is invalid even if restricted, fixed backup or eligibility unknown. Registered and visible populations may differ by floor, zone or filter; do not truncate or synthesize IDs. Unknown is not false. Use positively authorized IDs only.
- Scope is one site and exclusive CAR category per private request. Distinct union max 2,048 IDs; each individual array also bounded. Both population scope and revision binding must refer to the structural/model evidence actually supplied. Facility is responsible for correct authorization and structural eligibility, not Operations count calculation.

### 4.4 Response semantics and privacy

The illustrative response above demonstrates a legitimate visible-only occupation observation. Actual success shape is `success`, `traceId`, `data`; data fields: `binding`, `pointComplete`, `stayComplete`, `visibleComplete`, `g`, `w`, `b`, `resources`, `outcome`, `reason`. Echo original binding/evaluation, not private timestamps. No returned structuralObservedAt, evaluatedAt, eligibility window or projection horizon timestamp.

Measures use exactly `quality`, `exact`, `minimum`:

| Quality | exact | minimum |
|---|---|---|
| exact | integer | same integer |
| lowerBound | null | independently certified integer |
| unknown | null | null |
| inapplicable | null | null |

G = general availability at selected point; W = ordinary walk-in headroom accounting for existing independent demand/protection; B = whole-stay compatible capacity. G/B nonnegative; **private W signed**, including its minimum when applicable. Minimum zero does not prove full. Current: G/W applicable, B inapplicable. Future point: G applicable, W unknown until AV-E2d, B inapplicable. Interval: G at start, W inapplicable, B applicable. The transport already supports futurePoint; frontend can defer exposure, but do not incorrectly call it unsupported by Operations or present unknown W as zero.

Each returned resource row contains exactly `slotId`, `actuallyOccupied` (bool/null), `occupiedAtTarget` (bool/null), `calculation` (object/null). For calculated members, the only calculation keys are:

```json
{
  "commercialCommitment": false,
  "unpaidCommitment": false,
  "advanceProtection": false,
  "effectiveAllocation": false,
  "fixedBackup": false,
  "eligibleAtPoint": true,
  "overlay": "UNRESERVED",
  "generallyAvailable": true,
  "intervalCompatible": null
}
```

This is an illustrative known empty current CAR row's calculation object, not a substitute for authoritative facts. Fields preserve nullable evidence; overlay allowlist is BACKUP, RESERVED, PROTECTED, UNRESERVED or null. No `requiresReconciliation`, raw domain records or reservation/session/vehicle/account/allocation/payment identities. Actual occupation is independent of structural restriction and commercial availability; forecast vacancy never releases actual occupation. Interval target occupation means occupation projected at original stay start. Missing observation remains null, not false. Visible-only resource `calculation:null` is not proof of availability or lack of commercial claim. Hidden registered calculation members may influence whole-site totals but never appear in visible rows. Operations maps actual observations from delivered `OccupationObservations`, calculation from `Resources`, sorted by SlotId; no second evaluator.

Outcome `evaluated` with reason null when supported result is determinate; otherwise `degraded`. Published reason precedence: `TARGET_ELAPSED`, `CALCULATION_UNKNOWN` (null calculation), `REGISTERED_INCOMPLETE` (applicable point/stay), `VISIBLE_INCOMPLETE`, `PARTIAL_EVIDENCE`. Expected unknown future W alone does not degrade a valid future G. Null calculation yields unknown applicable measures and empty resources; do not turn omitted rows into vacant. With available calculation, independent known fields may survive partial evidence. Binding/dependency failure is an error rather than a successful empty result.

### 4.5 Limits, errors and configuration

| Setting | Actual implementation / approved direction |
|---|---|
| `Discovery:ResourceAvailability:Enabled` | default false; explicit enablement and valid verification key required |
| `Discovery:ResourceAvailability:FacilityPublicKeyPath` | unset by default; public RSA PEM (PUBLIC KEY or RSA PUBLIC KEY), no private material |
| `Discovery:ResourceAvailability:MaxInputAgeSeconds` | default 30; accepted 1–30 |
| `Discovery:ResourceAvailability:MaxResponseBytes` | default/max 786432 (768 KiB); accepted 1–786432 |
| Actual request body | 1,048,576 bytes (1 MiB), including chunked input; JSON depth 8 |
| Registered/visible union | 2,048 distinct IDs |
| Operations processing budget | 1,500 ms, entry through response preparation; disconnect linked; permits released before transmission |
| Operations limiter | 16 concurrent requests per instance, zero queue, zero inline retry |
| Facility future dependency timeout | ≤2,000 ms and capped by remaining outer budget; zero inline retry; do not duplicate Operations limiter by default |
| Revision length | 128 UTF-16 code units each |
| Time horizon | 24h original stay; 7d target/start |

The .3b controlled serialized 2,048-row interval fixture measured 704,701 UTF-8 bytes, 81,731 bytes below cap. Setting cap to 704,700 returned 503 before success headers. This is controlled payload evidence, not production latency or maximal real database proof. No new compression/cache/segmentation infrastructure.

| HTTP | Code | Handling |
|---|---|---|
| 400 | VALIDATION_FAILED | Malformed/contradictory/unsupported input, noncanonical selected alias, excessive future skew/selection |
| 401 | UNAUTHENTICATED | Missing/invalid service credential |
| 403 | FORBIDDEN | Missing capability or signed scope mismatch |
| 413 | REQUEST_TOO_LARGE | Body/resource bounds |
| 429 | RATE_LIMITED | No free permit |
| 503 | DEPENDENCY_UNAVAILABLE | Disabled/unavailable trust, dependency/result binding failure, oversized prepared response |
| 504 | DEPENDENCY_TIMEOUT | Expired structural input or local execution deadline |

Use existing ApiErrors failure envelope (`success:false`, `code`, `message`, `errors`, `traceId`) and actual HTTP status. No dual error vocabularies, no INVALID_REQUEST/UNSUPPORTED_MODE/PAYLOAD_TOO_LARGE aliases invented by consumer. Canonical private responses no-store. Never log raw JWT, manifests or private identities. No automatic retries, no stale/local calculated fallback. Disabled/unavailable private trust fails closed without unrelated service startup failure. Nonselected paths remain governed by their existing route/auth behavior.

### 4.6 Facility integration behavior (later .4 / 407-B approval)

1. Authenticate valid user JWT, establish Operator role and assigned tenant/site. No private read for anonymous, Driver, denied/foreign/revoked/unavailable identity. Generic Owner/Admin access is not automatic signed-W monitoring permission; keep existing separate sanitized views unless Lead approves audience expansion.
2. Resolve real publication, model asset and registered mapping identities and structural evidence; capture independent whole-site registered CAR stock and authorized visible selection. Close Facility structural read transaction before network call. No per-slot call, reverse Facility callback, network call under write locks, or cross-service DB access.
3. Make one bounded private Operations read per explicit authorized site/category/time layout evaluation. No calls from unrelated service probes, generic lists, Payment/pass-plan or hub negotiation. Validate status, response bytes, shape, all echoed binding fields, original selection, local view generation, row uniqueness/allowlist and model/mapping identity before applying. Verify private rows join by actual registered SlotId; not display label, array index or GLB filename. Preserve selected floor/zone/mode and whole-site totals.
4. Facility provides authorized composition to FE; FE joins/render only (English UI). On failure retain valid geometry/structure, neutral/unknown availability as appropriate; do not fallback to old AvailableCarSlots/IsBookable or fabricated free slot. No stale result applied to changed asset/mapping/view. No private signed deficit, hidden backup information, internal booleans or privileged rows on public/Driver surfaces. Retain existing masking/sanitized independent contracts, no-store and authorization-sensitive Vary where applicable.
5. Reuse supported SignalR invalidation and authorized refresh/reconnect/manual path, not polling or FE boundary network timer. Selected future/interval refresh own selection, never overwrite with eager current count.

Sources (pinned, inspect actual source before coding):

- [Request reader](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityRequestReader.cs), [validator](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ReadResourceAvailabilityValidator.cs), [handler](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ReadResourceAvailabilityHandler.cs).
- [Response writer](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityResponseWriter.cs), [options](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityOptions.cs), [endpoint](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityEndpoint.cs), [guard](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityGuard.cs), [JWT authentication](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/9b309ef7ea33065b4715df0cb0a337ba000d3291/src/Services/OperationService/SmartParking.OperationService.API/Authentication/FacilityDiscoveryAuthentication.cs).
- Controlled tests under `tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/`: ResourceAvailabilityHttpTests.cs, ResourceAvailabilityContractTests.cs, ResourceAvailabilityTestHost.cs. Do not duplicate their already accepted execution just to prepare this handoff.

## 5. Public discovery — separate upcoming structural producer contract (.2b / 407-A2)

The following is the **approved alignment direction, not an implemented producer contract or authorization to edit producer/consumer now**. Exact coordinated inventory, membership guarantee and real producer proof remain S01–S04. Keep `POST /internal/discovery/v1/slot-candidates:read`, existing request and outer response names, existing auth `discovery:slot-candidates:read`, 1–100 distinct site/configuration requests, request 32 KiB, existing CAR selected-point/original stay semantics. No private JWT signer/model/visible binding added to public candidate contract. Existing producer on teammate's reported baseline still has Complete/Outcome/PhysicalState/SlotUpdatedAt; retire replaced fields only in coordinated .2b package. Do not silently change consumer behavior or introduce compatibility adapters/dual routes by default.

Illustrative **target** producer response (UUIDs synthetic):

```json
{
  "success": true,
  "traceId": "example-trace",
  "data": {
    "asOf": "2026-12-01T10:00:00Z",
    "at": "2026-12-01T10:00:00Z",
    "startAt": null,
    "endAt": null,
    "items": [
      {
        "siteId": "20000000-0000-0000-0000-000000000001",
        "tenantId": "10000000-0000-0000-0000-000000000001",
        "configurationVersion": "30000000-0000-0000-0000-000000000001",
        "registeredMembershipComplete": true,
        "slots": [
          {"slotId": "00000001-0000-0000-0000-000000000000", "eligible": true, "fixedBackup": false}
        ]
      }
    ]
  }
}
```

**Remove** all proposed `eligibilityValidFrom/Until`, paired/current null certificates, validity derivation, result-age checks and per-resource delivery-time coordination from Plans, Report02/03, JSON examples, decision index and handoff. Reuse existing `asOf` as structural observation provenance. Retain existing published service-window checks and public .2a freshness. No retrospective public implementation change. Known restricted/backup members retain IDs; nullable eligible/fixedBackup required keys; no null-to-false coercion. Complete empty is positive exhaustive assertion; incomplete trusted subset differs. No truncated/foreign/contradictory evidence certified. Preserve shared selected-slot CAR reservation predicates; interval eligibility is original `[S,E)` and Operations alone handles buffer. Point/stay evidence remains independent — original-stay completeness does not automatically establish point G. Maintain existing 2048 examined-row bound/sentinel; demonstrate actual candidate response ≤512 KiB as separately scoped .2b proof (not private 768 KiB or proposed event ceiling, not legal site capacity limit). Exact producer/consumer inventory and acceptance jointly reviewed before coding.

Public `Availability` feature-branch contract: six fields `kind`, `availableCount`, `minimumAvailableCount`, `countQuality`, `asOf`, `reason`. Current public CAR W clamped nonnegative; interval B. Exact fills both counts; lowerBound fills only minimum; unknown null/null; stale delivery withdraws both. Independently fresh published closure can prove exact zero with service-window provenance, no fabricated Operations timestamp. `availableOnly` requires fresh positive confirmed capacity (`availableCount ?? minimumAvailableCount` > 0); minimum zero not exact full. Rank confirmed capacity descending then distance/SiteId, quality participates in digest over ordered matching sites (not timestamp noise or separate quality priority); cursor v3, old v2 invalid (400 INVALID_CURSOR), expiry 409 CURSOR_EXPIRED, changed search 409 SEARCH_CHANGED. Preserve .2a logic. Actual .2c compatible Facility/FE/chatbot/QA activation remains gated. Official December 4 demo stays on exact-only four-field/v2 baseline, not automatic merge of new branch.

## 6. SPARK-403/405 — minimum authoritative event design, not a new event platform

E01–E04 targeted revision required before 403 producer / 405 local edit implementation approval. Reuse actual existing maintenance/emergency events where sufficient; do not automatically replace all families with FacilityRestrictionChangedV2. Introduce the smallest new authoritative structure fact only if no suitable existing fact exists. Do not silently change V1 semantics. Compare actual payloads/callers/registrations and D08 needs before proposing new versions. FacilityStructureAppliedV1 is historically an Operations-applied synchronization outcome, not a Facility owner fact; don't redefine it unilaterally. LayoutInvalidatedV1 is an independent optional refresh hint, not authoritative business reconciliation receipt.

At historical Facility commit `2df801ae27601e48bd2fc20aa87bd40237d49af0`, independently inspected FacilityMessaging ties required maintenance/restriction publishers to `Messaging:LayoutOutboxEnabled` and no-op branches. Correct the actual current behavior so required fact capture does not depend on optional layout flags. Classify owning EF/outbox transactions and raw fallback call sites; avoid unrelated transaction rewrites. Preserve durable required delivery, stable event/change identity, tenant/site scope, genuine old/new affected registered IDs and removal tombstones, effective interval/amendment/cancellation/release, necessary business ordering/revision and idempotency. No bare unit or unresolved empty set treated as whole-site scope. Include occupied/restricted/backup members when affected; actual occupation itself is Operations authority. Resolve membership changes (e.g. slot moves into active restriction) without losing affected-resource evidence.

Reuse existing durable command/revision mechanisms where they meet the need. Do not promise exactly-once command replay from event identity alone. No speculative site-wide/per-resource sequence allocator, receipt/revision table, multipart event assembly, additional worker or topology replica. New persistence or versioning is an open decision only if existing mechanisms demonstrably insufficient. 512 KiB event ceiling / reason length / oversized handling in Report01 are proposals, **not approved limits**. Measure representative actual serialized events first; if a valid operation exceeds feasible bounds, return measured blocker and smallest alternatives, no silent truncation/SITE fallback. Durable subscription/consumer readiness is a coordinated activation gate, never synchronous veto on Facility requests. Consumer D08 ordering, fences, late history and payment/recovery rules remain Operations scope. Verify both restriction-first/entitlement-first and settlement races; no duplicate financial effects.

405-I can be controlled owner-local implementation after exact event contract and scope approval; 405-X/L require coordinated replacement/cutover. Preserve local concurrency guards, valid operation replay, logical removal/history, PassPlan/Payment independent scope. Historical inventory has 20 BeginStructureEditCommand production call sites and one ReadSnapshotAsync layout caller; recheck exact paths locally. Delete obsolete acquire/impact/token/recovery/worker/registrations when replaced, including unused interface members; do not keep default adapters or drain plans. Do not delete active independent read/preview/financial consumers without a final working replacement. SPARK-393 historical 503 COMMITMENTS_UNAVAILABLE is not proof of current runtime root cause or permanent hold. Final acceptance: authorized valid AddSlot/AddUnit commits while Operations unavailable; durable required fact awaits delivery. Do not reconstruct withdrawn sync just to make old regression pass. New private endpoint is read-only, not structure-edit approval.

## 7. SPARK-404/406/409 — physical separation, deletion-first and realtime

404A: restriction/administrative state independent of actual recorded physical occupation. Correct emergency overwrite/restore, shared SlotEligibilitySql, ReservationSlotReader, DiscoverySlotCandidateReader, gate predicate and applicable overlays as one coherent approved package. OCCUPIED + restricted remains both; administrative UNAVAILABLE survives release; actual departure during restriction yields vacant but structurally restricted; no fabricated departure or bulk physical reset. Known ineligible differs from unknown. Preserve active claim/release writers and projection consumers until final replacement closure; 404B/AV-24 writer migration belongs to later joint approval. No automatic legacy data repair/schema cleanup.

406: half-open temporal predicates on all applicable readers, conflict checks and manual release/extend/cancel paths; natural end derived, not synthetic released_at/audit rows or reset to AVAILABLE. Keep genuine historical audit records. Investigate external reporting dependencies. **F-R03 revised by Lead:** within approved 406/relevant refactor scope, delete obsolete MaintenanceBoundaryTickerWorker/NotifyDueBoundariesAsync/ExpireDueAsync and other replaced implementation first if useful; there is no requirement to first extract them into a compatibility implementation or keep the old worker running in parallel. Before editing, identify planned deletions, intended final replacement/retention, regression risks and approved scope. Finish with all required activation and refresh behavior accounted for, no dangling callers/DI/test doubles, final temporal parity and approved verification. If a required path lacks a permitted implementation, report it and stop before activation; do not claim complete. This amendment allows implementation order flexibility, not new infrastructure or blanket approval of the 406 package.

Historical source fact (independently inspected at `2df801ae...`, not verified at local 73fbe526): MaintenanceBoundaryTickerWorker executes a 15-second periodic sweep invoking NotifyDueBoundariesAsync and ExpireDueAsync. NotifyDueBoundariesAsync updates start/end notification watermarks and stages LayoutInvalidatedV1 for affected sites. That is **not** proof of authoritative D08 maintenance activation event/consumer. Expiry path may create synthetic release/audit and restore writes. Separate genuine needed boundary notifications from obsolete expiry/reset logic. Reuse existing actual activation event/mechanism where available. Do not introduce another polling worker, Quartz, scheduler or frontend network boundary timer. Do not insist on retaining the ticker solely as a temporary bridge; no live activation until necessary final behavior and dependencies verified. If none of the existing mechanisms can meet approved D20, Lead must decide the smallest follow-up — do not silently choose to remove the required behavior or add a replacement scheduler.

409: F-D08 Option A and AV30-D01–D06 retained. Facility independent committed LayoutInvalidatedV1 hints remain; required facts independent of optional hints. Operations direct own physical/booking/allocation invalidation, plus approved post-reconciliation bounded current evaluation. No mandatory Facility acknowledgement or wait for FE rendering. No new result-push DTO, cache, queue, worker or hub.

Approved workflow:

1. Facility commits future schedule now and stages required fact. For actual maintenance activation, reuse existing applicable event when available; Facility can update structure/3D maintenance indication independently. Do not wait for Operations to approve state or wait for browser render before emitting fact.
2. Operations consumes material affected fact under D08 guards and commits reconciliation or establishes successful no-op. No affected booking required; preserve actual occupants, independent financial evidence and local business idempotency.
3. After local commit/no-op and outside write locks/transactions, Operations runs one bounded canonical **current** evaluation for affected supported site/category with whole-site obligations. Reuse sufficient structural evidence or one necessary approved owner read, no delta calculator or reread/version chase. Do not await later clearance/payment/longer recovery.
4. Existing supported scoped SignalR refresh hint after evaluation; reuse compatible sanitized result delivery only if it actually exists and is separately reviewed. Evaluation/notification failure cannot roll back durable reconciliation or repeat cancellation/refund. Log actual outcome and invalidate where possible. No stale count presented as fresh.
5. Authorized active FE/3D refreshes selected view using one private call. Current eager evaluation cannot overwrite future/interval selection; verify mapping and generation, coalesce existing event bursts. No polling or new public/chatbot push subscriptions. Old advisory response may briefly arrive; no distributed atomicity or guaranteed instant time-only updates.

Illustrative 48 ordinary CAR bays, 8 occupied, no independent R/U: W=40. Restrict 5 otherwise free bays: after applicable commit/reconciliation and correct fresh facts W=35. An older W40 can have been delivered. This is acceptance target, not fresh measured test. No count from delta alone. Teammate reported Operations OccupancyOutboxWorker broker publish awaited before broadcaster; removing suppression alone may not resolve broker failure coupling. Operations owner to review exact source/order and implement separately. Retire redundant Facility occupancy replica relay only when final authoritative refresh and actual writer replacement work. D08/AV-24/AV-30.1 not part of .2a/.3b or Facility-owned implementation.

## 8. Remaining tasks and actual approvals

| Package | Disposition after Lead review |
|---|---|
| CP0-A SPARK-394/395 | **F-A11 approved**, independent focused implementation and controlled tests. Exact slot raw/formatted search, zone.id selection, site/floor invalid-selection reset. No mixed commit extraction. |
| SPARK-407-A1 | **F-A12 approved**, bounded monitoring auth reuse and controlled tests. No signer/private client/FE composition yet. |
| Targeted plan/contract alignment | **F-A13 approved**, update affected documents/examples/index/handoff to v0.11 and published .3b, minimal event contract and D20 existing-path disposition. No broad new design round. |
| Independent preparation | **F-A14 approved**, allow source-backed preparation; no automatic coordinated production implementation, infrastructure or activation. |
| CP0-B SPARK-399 | Narrow metadata fix after exact caller/DTO review; separate implementation approval. Explicit SITE/UNIT/SLOT; missing or contradictory scope => Scope unavailable; no ack/timer/event-manifest scope expansion. |
| 404A | Direction accepted; corrected bounded inventory and implementation approval required. 404B later actual writer/view replacement. |
| 403-C / 403-P | Minimal E01–E04 contract revision first; producer implementation separately approved. |
| 405-I/X/L | Owner-local controlled package after event approval; joint safety/activation and legacy retirement later. |
| 406 | Temporal direction accepted and deletion-first order permitted; exact package approval and final D20 behavior/regression gate remain. |
| 407-A2 | Corrected .2b joint contract alignment; exact producer/consumer coding separately approved. |
| 407-A3 | Read-only model/mapping identity investigation allowed. Existing configuration_version + filename alone not proof of immutable bytes/mapping. Reuse existing identities; hash only if needed, no new registry/schema without approval. |
| 407-B/C/D | B consumes actual .3b wire when joint .4 authorized; C retire replaced local metrics and active consumers after final proof; D future presentation may expose supported projected evidence, W still deferred. |
| 408 | Named motorcycle evidence direction accepted; separate implementation and activation. Use isolated named fixtures; preserve DEMO-HQ 48 CAR model and pooled data. Pool-only/absence of rows does not prove exhaustive empty. Reuse structural completeness where sufficient; do not add duplicate stock proof fields without concrete need. CAR reservation remains CAR-only, pooled capacity AV-D2 deferred. |
| 409 | Option A and AV30 direction accepted; exact Operations consumer/broadcast inventory and real integration separately gated. |
| 393 | Final runtime acceptance with 403/405 replacement, not old-sync restoration. |
| Max-floor / manual refresh / coalescing | Separate dependency/extraction review; do not include in first two packages. |

### CP0-A exact execution boundary

Expected existing production files FE `useLotStatus.ts`, `LotStatus.tsx`; reverify actual paths/hunks at approved base. Reference previous CP0 plan and historical b09b7733 hunks for formatSlotLabel import, search raw/formatted, site-reset/invalid-zone reset and zone.id selection. Do not cherry-pick mixed b09b7733/2b6820e1/1536d2b5 commits. No maintenance/emergency/occupancy/sync/refresh/coalescing/ceiling code. Preserve registered SlotId/mesh identity. Reuse focused `tests/frontend/spark-395-zone-search.test.cjs` where present and relevant harness; test raw CAR-001/EV-001/CarParkingSpace_001, case-insensitive search, valid selection preservation, Zone A fixture membership (48/48 only in stated fixture), site/floor switch reset, same filtered identities in Grid/List/3D. Run applicable controlled node tests and FE build, report actual results. Real browser/manual acceptance separately authorized.

### 407-A1 exact execution boundary

Expected `LayoutCallerResolver.cs` and existing DI registration only if needed, with focused authorization tests. Historical independently inspected resolver depended on ISlotOperatorAuthorizer and ScopeAsync (SLOT_OVERRIDE path); teammate reports existing IOperatorSiteAuthorizer/OperatorSiteClient and UserService `/api/operators/site-scope` assignment check. Reverify actual local source and reuse. Existing user JWT and Operator role + assigned site/tenant must establish monitoring grant; no granular read permission, no new user auth subsystem, no unvalidated JWT parsing. Retain existing mutation-specific auth (SlotOperatorClient and existing write paths), unrelated sanitized legacy audience behavior. Tests assigned operator read, foreign scope, denied/revoked/unavailable identity, anonymous/Driver cannot acquire privileged monitoring grant; preserve mutation authorization. Do not implement private signer/client/composition. No UserService source change; report material dependency for owner review. If actual inventory differs materially, stop affected part for narrow approval, not whole-workstream replanning.

## 9. Targeted document reconciliation and remaining Lead decisions

Use existing editable Planning/Report originals; 11-CONSOLIDATED-AGENT-HANDOFF.md is snapshot evidence, not editable canonical plan. Prior 12-PROMPT-RETURN-TO-PRIMARY-AGENT.md is superseded where conflicting. Update only affected current normative portions, examples and execution gates, retaining source history and actual test evidence. Avoid a full rewrite of all historical annexes. Required corrections: F-R01 no structural certificates, F-R02 actual .3b wire, F-R03 deletion-first amendment/D20, F-R04 minimal events, F-R05 JWT role/site authorization. Public and private contracts remain separate. State exactly what is implemented vs proposed.

| Prior question | Current disposition |
|---|---|
| E01–E04 | Reuse-first minimum event contract, identity/revision/replay and actual size evidence; exact new event fields, schema, oversized strategy and D08 consumer readiness not approved. Return only genuine unresolved choices. |
| S01–S04 | Retain route/request/outer, nullable structural membership evidence, no certificates, exclusive exhaustive stock proof and actual512KiB candidate response; exact coordinated implementation remains open. |
| P01 | Superseded by actual .3b wire, not another design choice. |
| P02 | Dedicated JWT already chosen/implemented on Operations; actual signer/key lifecycle/rotation and deployment remain open. |
| P03 | Actual model/mapping immutable identity proof, reuse first; storage/hash/DDL if genuinely needed requires approval. |
| P04 | Actual compatible producer/client/FE and safe retirement/activation proof; not yet authorized .4. |
| M01–M03 | Prefer reused completeness semantics, establish genuine named-stock proof with isolated fixtures, later category activation separately approved. No new stock-proof wire fields assumed. |
| R01/R02 | Operations-owned exact D08 commit/ack/evaluator/failure/broadcaster plan, actual realtime chain and joint activation. D20 missing activation mechanism, if found, return concrete blocker rather than guessing or adding infrastructure. |

No need to ask the Lead to reapprove F-D01–F-D10, D18–D20, E2C2-D01–D09/C01–C03, AV30-D01–D06, category exclusivity, original-stay D05, Option A, owner-local commits or deletion-first ordering. Ask before implementing material unresolved decisions, including new persistence/credentials/schedulers, actual contract expansion, activation or an insufficient deletion replacement. Do not present a recommendation, hypothetical target or unverified local finding as agreed and verified.

## 10. Verification, handoff and stopping point

For each approved package, first explain actual add/modify/delete/retain inventory, replacement and regression risks; respect existing approvals, no redundant approval request if exact package already covered. Implement bounded changes; no interim legacy adapter solely for sequencing. Run focused controlled tests/builds for affected code, `git diff --check`; inspect method attributes and database gating, no temporary Skip. Report actual executed/discovered/pass/fail/skip counts and environment failures, not expected quotas. Do not rerun accepted unrelated suites. Fresh explicit permission required before real PostgreSQL/RabbitMQ/Docker/installed-service/browser stack or external integration. Isolated target identity, synthetic data and cleanup mandatory. No use of Operations A10 authorization for Facility infrastructure. No auto-commit or Git mutation.

Critical later acceptance: 404/406 restricted occupied and admin-unavailable independence, temporal boundaries, no false release; 403 real state/audit/outbox atomicity and actual broker destination; 405 AddSlot/AddUnit during Operations outage and genuine historical/concurrency safety; 407-A2 real bounded exclusive registered stock and shared reservation parity; 407-B exact actual private contract, assigned Operator auth, one call after structural transaction, floor/zone totals unchanged, visible-only observation, revision/echo drift neutral, failure privacy, actual FE/3D; 408 named vs pooled; 409 existing activation path and post-reconcile/no-op refresh, no rollback of durable effects or duplicated finance, actual SignalR/subscription/selection behavior. Producer-only tests do not prove consumer reconciliation. Controlled fixtures do not prove real integration/manual acceptance. Delete obsolete implementation as approved; do not require old-message drains, dual execution or speculative migration. Genuine active data/financial obligations must still be preserved.

Return one concise but source-backed report with:

- Actual branch/HEAD/worktree/index and preservation of unrelated changes; no new Git/Jira mutations.
- Separate CP0-A and 407-A1 file inventories, actual focused tests/builds, remaining manual gates.
- Targeted v0.11 reconciliation changes and remaining exact producer/consumer inventory; note P01 superseded and remove all obsolete certificates from normative examples.
- Smallest sufficient E01–E04 event proposal and measured/evidence gaps; D20 current activation mechanism findings, deletion/replacement/retention proposal and any missing required dependency. Do not insist on extraction-before-deletion; final approved behavior is the criterion.
- A3 existing identity evidence if investigated, outstanding cross-owner requirements and only genuine new Lead decisions (include recommended option/tradeoffs).
- Evidence labels (independently inspected source, agent-reported local source, controlled test, actual DB/broker/browser, historical, proposed). Never claim unrun test/installed behavior or authorization.

**Stop at the approved independent packages and targeted reconciliation.** Do not automatically proceed with 403/405/404A/406/407-A2/B/C, .4 or activation; obtain the applicable bounded implementation approval. If an approved independent package is blocked, continue other independent authorized work rather than restarting the whole plan. The Lead handles commits and merge decisions. No change to Operations/Payment/UserService source without respective owner approval. Preserve the December 4 demo baseline.
