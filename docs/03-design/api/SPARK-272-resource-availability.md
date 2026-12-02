# SPARK-272 private resource availability API

| Metadata | Value |
|---|---|
| Status | Operations contract implemented and qualified. DOC-A07 accepted this wire reference in the independently reviewed [published AV-DOC.2a foundation](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/bc108483853e790d87de4cb26eeed1b51256158d) on 2 December 2026. Actual service integration and activation require separate approval. |
| Caller → receiver | Facility Service → Operations Service, SERVICE invocation for an authorized Operator view |
| Method and path | `POST /internal/discovery/v1/resource-availability:read` |
| Implementation pin | [76995626db85bb5d00a5adbafbadf7da45cf95d0](https://github.com/Quangthm/Mock-Project-Smart-Parking/commit/76995626db85bb5d00a5adbafbadf7da45cf95d0) |
| Trace | [Availability architecture, AV-22/27/28 and D18–D20](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md), [discovery requirements](../../01-requirements/srs/modules/03-discovery-visualization.md), [operation classification](../../01-requirements/srs/authorization-operation-classification.md) |

One request evaluates one site, CAR category and time selection. Facility supplies registered structural evidence and the authorized visible resources. Operations returns advisory measures and occupation observations. The call creates no booking, admission, physical assignment or structural change. Driver/browser search uses the [public aggregate](SPARK-272-parking-search.md). For public search, Operations calls Facility's `slot-candidates:read` in the opposite direction.

## Route, service identity and trust

Send the exact uppercase POST to the literal path above with no path base, query or trailing slash. The selected endpoint also checks the raw target when present. Aliases and other methods are outside the contract. Use `Content-Type: application/json`, optionally with `charset=utf-8`. Any `Content-Encoding` header is rejected. Responses use JSON and `Cache-Control: no-store`.

Facility must authenticate the original user, establish the Operator role and assigned tenant/site, and authorize the selection before the service request. Operations verifies the dedicated Facility token and body scope. Scheme `FacilityDiscoveryService`, policy `FacilityResourceAvailabilityRead`. The service capability is distinct from an end-user mutation permission.

| Credential input | Implemented constraint |
|---|---|
| Authorization | One Bearer header value, ≤8,192 characters, no comma. Signed compact JWT, RS256, verified using the configured Facility public RSA key. Duplicate JSON properties in JOSE header or payload are rejected; maximum parsed depth 8. |
| `iss`, `sub`, `sender` | Each an exact string `SmartParking.FacilityService`. |
| `aud` | Exactly one audience, `SmartParking.OperationService`. |
| `tenantId`, `siteId` | Each a single signed, nonempty UUID string. Parsed body UUIDs must equal the corresponding signed IDs. |
| `permission` | One string equal to `discovery:resource-availability:read`. A non-string claim invalidates identity. A valid identity missing the capability or carrying a different string fails authorization. |
| `iat`, `exp` | Integer Unix seconds, `iat > 0`, `iat ≤ UTC now + 5s`, `0 < exp − iat ≤ 60s`. Expiry required. Standard bearer lifetime validation, including `nbf` when present, uses 5s clock skew. |

### Configuration and availability

| `Discovery:ResourceAvailability` key | Behavior at host initialization |
|---|---|
| `Enabled` | Explicit parseable true required. Absent, false or invalid keeps private trust unavailable. |
| `FacilityPublicKeyPath` | Path to one trimmed public PEM block, label `PUBLIC KEY` or `RSA PUBLIC KEY`, RSA ≥2,048 bits. Unset, unreadable, invalid or private material cannot establish trust. |
| `MaxInputAgeSeconds` | Default 30, integer 1–30 inclusive. |
| `MaxResponseBytes` | Default 786,432, integer 1–786,432 inclusive. Caps prepared, uncompressed UTF-8 success JSON. |

Disabled or invalid configuration returns bounded 503 on the canonical route. Other routes retain their own authentication. Browser bearer/JWKS and shared service keys cannot substitute for this token. Key custody, production issuance, distribution, rotation and deployed trust are joint prerequisites. This reference supplies no credentials or activation settings.

## Request fields

UTF-8 JSON object, case-sensitive keys, maximum depth 8. **Every key below is required in its applicable object**, including nullable values. Reject extra, missing and duplicate properties and incorrect JSON types. Arrays may be empty. UUIDs are nonempty JSON GUID strings. Times are nondefault ISO timestamps accepted by the JSON DateTimeOffset parser, ≥20 characters ending in uppercase `Z`. Use UTC, for example `2026-12-02T03:00:00Z`. An equivalent numeric offset fails the literal suffix rule.

| Object | Required keys and types |
|---|---|
| Root | `binding` object, `structuralObservedAt` UTC timestamp, `registered` object, `visible` object |
| `binding` | `tenantId`, `siteId`, `configurationVersion` UUIDs; `modelAssetRevision`, `registeredMappingRevision` nonblank strings each ≤128 UTF-16 code units; `category` exactly `CAR`; `evaluation` object |
| `binding.evaluation` | Current: only `mode:"current"`. Future: `mode:"futurePoint"`, `targetAt`. Interval: `mode:"interval"`, `startAt`, `endAt`. All times UTC. Omit irrelevant fields entirely. |
| `registered` | `pointComplete`, `stayComplete` booleans, `resources` array of registered CAR rows at the selected site. Complete is a claim about the population, independent of whether each member's eligibility is known. |
| Registered row | `slotId` UUID; `eligibleAtPoint`, `eligibleThroughoutStay`, `fixedBackup` each boolean or null. Null means unknown for an applicable dimension. For both point modes `eligibleThroughoutStay` must be null and `stayComplete` false. In an interval, true throughout with false at start is invalid. |
| `visible` | `complete` boolean, `resources` array of rows authorized for the selected view. This completeness applies to the view only. |
| Visible row | `slotId` UUID, `vehicleType` equal to `CAR`, `MOTORCYCLE` or null, `eligible` and `fixedBackup` each boolean or null. For overlap, compare visible eligibility with point eligibility in point modes or original-stay eligibility in interval mode. |

Each array accepts at most 2,048 entries. IDs must be unique within each array. Across arrays the same ID can appear once in each; the distinct union must fit 2,048. For overlapping rows a known vehicle type must be CAR, and two known eligibility or backup values must agree. Unknown on one side alone creates no contradiction. A visible CAR absent from the registered set is invalid when point stock is complete or interval stay stock is complete. A visible-only motorcycle or unknown category does not assert missing CAR stock. Different display filters leave the registered site population intact.

The declared and actual body may each be at most 1,048,576 bytes, including chunked input. Maximum interval length is 24 hours, end strictly after start. Target or start may be at most seven days ahead of DB evaluation time, equality included. The preliminary server-clock check allows an extra five seconds of positive skew. `structuralObservedAt` records the structural observation. More than five seconds ahead is invalid; age strictly greater than the configured limit times out before retrieval. At the exact age limit it passes that check. Check input age once. No per-resource validity window, response evaluation clock, structural timestamp echo or delivery-time age test exists.

The reader uses an internal DB instant. A target equal to that instant remains an explicit future point. An elapsed target normally returns a degraded result; an internally inconsistent calculation for an elapsed target fails validation of the reader result. The service does not convert it to a current search.

## Success, measures and observations

HTTP 200 carries exactly `success:true`, `traceId` string and `data` object. Data contains `binding`, `pointComplete`, `stayComplete`, `visibleComplete`, `g`, `w`, `b`, `resources`, `outcome`, `reason`. Binding echoes the validated identities, revisions, category and mode-specific selection; timestamps are serialized in UTC. The completeness booleans echo the respective populations. Results contain no tenant-external resource information, private claimant/session IDs, plate, reservation or DB timestamp.

| Measure object | `exact` | `minimum` |
|---|---|---|
| `quality:"exact"` | integer | same integer |
| `quality:"lowerBound"` | null | certified integer minimum |
| `quality:"unknown"` | null | null |
| `quality:"inapplicable"` | null | null |

G and B are nonnegative where known. Current/future CAR G and W apply, B is inapplicable. W and its minimum retain their sign. Interval G is evaluated at start, W is inapplicable and B covers the stay. A zero minimum cannot prove exact zero.

With a calculation, `resources` iterates authorized visible IDs in ascending GUID order. Each object has exactly `slotId`, `actuallyOccupied`, `occupiedAtTarget`, `calculation`. Both occupation flags are boolean or null: true and false carry observed/projection evidence, null means unestablished. A visible-only row can carry both flags with `calculation:null`. A registered visible member lacking a calculated row can also have null. Hidden registered IDs can contribute to the totals without appearing in this array. With no calculation the array is empty.

| Calculation property | Meaning when established |
|---|---|
| `commercialCommitment`, `unpaidCommitment` | Applicable commercial block and live unpaid commitment respectively |
| `advanceProtection`, `effectiveAllocation` | Applicable advance protection and effective assignment, independent of actual occupant identity |
| `fixedBackup`, `eligibleAtPoint` | Structural backup and calculated point eligibility |
| `overlay` | `BACKUP`, `RESERVED`, `PROTECTED`, `UNRESERVED` or null. A display overlay cannot establish fulfillment. |
| `generallyAvailable`, `intervalCompatible` | Bay-level point availability and whole-stay compatibility. `intervalCompatible` is null in point modes. Quota can limit aggregate B independently of individual rows. |

All properties other than `overlay` in a non-null calculation object are nullable booleans. Preserve unknown independently for each fact. A missing overlay by itself does not set the writer's partial flag.

### Degraded success

`outcome` is `evaluated` with null reason if no condition applies; otherwise `degraded` uses the **first** applicable reason below. Other valid measures and observations can survive.

1. `TARGET_ELAPSED` — selected target/start precedes the internal DB evaluation instant.
2. `CALCULATION_UNKNOWN` — canonical calculation is absent.
3. `REGISTERED_INCOMPLETE` — point population incomplete, or interval stay population incomplete.
4. `VISIBLE_INCOMPLETE` — authorized visible population incomplete.
5. `PARTIAL_EVIDENCE` — a required applicable aggregate lacks exact evidence, a visible occupation flag is missing, or a registered visible member lacks point/commitment/protection/allocation/backup/general evidence or applicable interval compatibility.

### Errors, ordering and budget

The AV-DOC.2c Facility handoff should record the provisional caller-side timeout of 2,000 ms capped by the remaining outer budget. Actual Facility caller configuration and integration evidence are pending.

After route selection the guard rejects a noncanonical selected alias (400), unavailable trust (503), then exhausted permits (429). The 1,500 ms processing budget starts at canonical request entry. It covers authentication, body read, validation, retrieval, evaluation and capped response preparation. The guard has 16 permits per instance, zero queue and no inline retry. It releases the permit before transmitting prepared bytes. Client disconnect cancels work and can leave no response. These transport bounds are independent of the database family sentinel and confer no site capacity or latency guarantee.

After service authentication and capability authorization, the endpoint parses the body, compares signed scope, validates populations, checks input age, reads once and validates result bindings. An oversized declared body is checked before media type. Authentication denial can therefore precede any body error; a malformed body can precede a body-scope mismatch. Some decisions occur only after parsing or database retrieval. Use the returned status and code.

| HTTP | Code | Cause |
|---|---|---|
| 400 | `VALIDATION_FAILED` | Invalid selected route form, JSON/media/encoding, contradictory membership, invalid time or excessive future skew/lookahead |
| 401 | `UNAUTHENTICATED` | Missing/invalid credential, signature, identity, typed claims or lifetime. Includes `WWW-Authenticate: Bearer`. |
| 403 | `FORBIDDEN` | Valid identity lacking the required capability, or valid body tenant/site differs from signed scope |
| 413 | `REQUEST_TOO_LARGE` | Declared/read byte limit, individual array limit or distinct union exceeded |
| 429 | `RATE_LIMITED` | No processing permit available |
| 503 | `DEPENDENCY_UNAVAILABLE` | Disabled/unusable private trust, failed dependency or unexpected internal failure, inconsistent returned scope/calculation, or capped response cannot be prepared |
| 504 | `DEPENDENCY_TIMEOUT` | Structural input older than allowed or processing budget exhausted |

Failures carry `success:false`, `code`, `message`, `errors:[]` and `traceId`. Generic guard failure message is shown below; the service auth challenge and policy forbid use their own generic messages. Wrong methods/unselected routes follow ordinary host routing/authentication. Do not assume every unrelated path returns this selected endpoint's envelope.

## Illustrative exchanges

These synthetic examples describe separate snapshots. Assume a valid scoped service credential, timely structural observation at 03:00 UTC on the example date and an internal evaluation at approximately that instant. Timestamps must match the actual observation and request window in a real call. The examples received static inspection only.

### Current CAR with a visible bay

One eligible ordinary bay, empty, with no claims, allocations or admissions. All applicable evidence is complete. The same authorized CAR bay is visible.

Request

```json
{
  "binding": {
    "tenantId": "00000000-0000-4000-8000-000000000001",
    "siteId": "00000000-0000-4000-8000-000000000002",
    "configurationVersion": "00000000-0000-4000-8000-000000000003",
    "modelAssetRevision": "asset-A",
    "registeredMappingRevision": "mapping-A",
    "category": "CAR",
    "evaluation": {
      "mode": "current"
    }
  },
  "structuralObservedAt": "2026-12-02T03:00:00Z",
  "registered": {
    "pointComplete": true,
    "stayComplete": false,
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "eligibleAtPoint": true,
        "eligibleThroughoutStay": null,
        "fixedBackup": false
      }
    ]
  },
  "visible": {
    "complete": true,
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "vehicleType": "CAR",
        "eligible": true,
        "fixedBackup": false
      }
    ]
  }
}
```

HTTP 200

```json
{
  "success": true,
  "traceId": "00000000000040008000000000000000",
  "data": {
    "binding": {
      "tenantId": "00000000-0000-4000-8000-000000000001",
      "siteId": "00000000-0000-4000-8000-000000000002",
      "configurationVersion": "00000000-0000-4000-8000-000000000003",
      "modelAssetRevision": "asset-A",
      "registeredMappingRevision": "mapping-A",
      "category": "CAR",
      "evaluation": {
        "mode": "current"
      }
    },
    "pointComplete": true,
    "stayComplete": false,
    "visibleComplete": true,
    "g": {"quality": "exact", "exact": 1, "minimum": 1},
    "w": {"quality": "exact", "exact": 1, "minimum": 1},
    "b": {"quality": "inapplicable", "exact": null, "minimum": null},
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "actuallyOccupied": false,
        "occupiedAtTarget": false,
        "calculation": {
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
      }
    ],
    "outcome": "evaluated",
    "reason": null
  }
}
```

### Future point with a signed deficit

The one registered CAR bay is free. Two independent already admitted unlocated CARs have no applicable entitlements and remain within the resolved ordinary projection horizon. G=1, Rp=0, Up=2 and Wp=−1. The only visible row is a parked motorcycle outside CAR stock. Its observation remains projected at the target.

Request

```json
{
  "binding": {
    "tenantId": "00000000-0000-4000-8000-000000000001",
    "siteId": "00000000-0000-4000-8000-000000000002",
    "configurationVersion": "00000000-0000-4000-8000-000000000003",
    "modelAssetRevision": "asset-A",
    "registeredMappingRevision": "mapping-A",
    "category": "CAR",
    "evaluation": {
      "mode": "futurePoint",
      "targetAt": "2026-12-02T04:00:00Z"
    }
  },
  "structuralObservedAt": "2026-12-02T03:00:00Z",
  "registered": {
    "pointComplete": true,
    "stayComplete": false,
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "eligibleAtPoint": true,
        "eligibleThroughoutStay": null,
        "fixedBackup": false
      }
    ]
  },
  "visible": {
    "complete": true,
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000005",
        "vehicleType": "MOTORCYCLE",
        "eligible": true,
        "fixedBackup": false
      }
    ]
  }
}
```

HTTP 200

```json
{
  "success": true,
  "traceId": "00000000000040008000000000000001",
  "data": {
    "binding": {
      "tenantId": "00000000-0000-4000-8000-000000000001",
      "siteId": "00000000-0000-4000-8000-000000000002",
      "configurationVersion": "00000000-0000-4000-8000-000000000003",
      "modelAssetRevision": "asset-A",
      "registeredMappingRevision": "mapping-A",
      "category": "CAR",
      "evaluation": {
        "mode": "futurePoint",
        "targetAt": "2026-12-02T04:00:00Z"
      }
    },
    "pointComplete": true,
    "stayComplete": false,
    "visibleComplete": true,
    "g": {"quality": "exact", "exact": 1, "minimum": 1},
    "w": {"quality": "exact", "exact": -1, "minimum": -1},
    "b": {"quality": "inapplicable", "exact": null, "minimum": null},
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000005",
        "actuallyOccupied": true,
        "occupiedAtTarget": true,
        "calculation": null
      }
    ],
    "outcome": "evaluated",
    "reason": null
  }
}
```

### CAR interval

One bay is eligible throughout the original stay and remains commercially compatible through the applicable buffer. No occupation, holds, quota cap or other commitments apply. All applicable facts are complete.

Request

```json
{
  "binding": {
    "tenantId": "00000000-0000-4000-8000-000000000001",
    "siteId": "00000000-0000-4000-8000-000000000002",
    "configurationVersion": "00000000-0000-4000-8000-000000000003",
    "modelAssetRevision": "asset-A",
    "registeredMappingRevision": "mapping-A",
    "category": "CAR",
    "evaluation": {
      "mode": "interval",
      "startAt": "2026-12-02T04:00:00Z",
      "endAt": "2026-12-02T05:00:00Z"
    }
  },
  "structuralObservedAt": "2026-12-02T03:00:00Z",
  "registered": {
    "pointComplete": true,
    "stayComplete": true,
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "eligibleAtPoint": true,
        "eligibleThroughoutStay": true,
        "fixedBackup": false
      }
    ]
  },
  "visible": {
    "complete": true,
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "vehicleType": "CAR",
        "eligible": true,
        "fixedBackup": false
      }
    ]
  }
}
```

HTTP 200

```json
{
  "success": true,
  "traceId": "00000000000040008000000000000002",
  "data": {
    "binding": {
      "tenantId": "00000000-0000-4000-8000-000000000001",
      "siteId": "00000000-0000-4000-8000-000000000002",
      "configurationVersion": "00000000-0000-4000-8000-000000000003",
      "modelAssetRevision": "asset-A",
      "registeredMappingRevision": "mapping-A",
      "category": "CAR",
      "evaluation": {
        "mode": "interval",
        "startAt": "2026-12-02T04:00:00Z",
        "endAt": "2026-12-02T05:00:00Z"
      }
    },
    "pointComplete": true,
    "stayComplete": true,
    "visibleComplete": true,
    "g": {"quality": "exact", "exact": 1, "minimum": 1},
    "w": {"quality": "inapplicable", "exact": null, "minimum": null},
    "b": {"quality": "exact", "exact": 1, "minimum": 1},
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000004",
        "actuallyOccupied": false,
        "occupiedAtTarget": false,
        "calculation": {
          "commercialCommitment": false,
          "unpaidCommitment": false,
          "advanceProtection": false,
          "effectiveAllocation": false,
          "fixedBackup": false,
          "eligibleAtPoint": true,
          "overlay": "UNRESERVED",
          "generallyAvailable": true,
          "intervalCompatible": true
        }
      }
    ],
    "outcome": "evaluated",
    "reason": null
  }
}
```

### Partial future-point evidence

As in the future request, the registered CAR bay is independently proven free. Here material admission-owner evidence is missing and a signed W bound cannot be established. The motorcycle observation remains known. The reason is partial evidence across otherwise complete input populations.

Use the complete future-point request above.

HTTP 200

```json
{
  "success": true,
  "traceId": "00000000000040008000000000000003",
  "data": {
    "binding": {
      "tenantId": "00000000-0000-4000-8000-000000000001",
      "siteId": "00000000-0000-4000-8000-000000000002",
      "configurationVersion": "00000000-0000-4000-8000-000000000003",
      "modelAssetRevision": "asset-A",
      "registeredMappingRevision": "mapping-A",
      "category": "CAR",
      "evaluation": {
        "mode": "futurePoint",
        "targetAt": "2026-12-02T04:00:00Z"
      }
    },
    "pointComplete": true,
    "stayComplete": false,
    "visibleComplete": true,
    "g": {"quality": "exact", "exact": 1, "minimum": 1},
    "w": {"quality": "unknown", "exact": null, "minimum": null},
    "b": {"quality": "inapplicable", "exact": null, "minimum": null},
    "resources": [
      {
        "slotId": "00000000-0000-4000-8000-000000000005",
        "actuallyOccupied": true,
        "occupiedAtTarget": true,
        "calculation": null
      }
    ],
    "outcome": "degraded",
    "reason": "PARTIAL_EVIDENCE"
  }
}
```

### Unavailable configuration

With private trust disabled, the canonical POST returns HTTP 503 before reading the body. Illustrative response:

```json
{"success":false,"code":"DEPENDENCY_UNAVAILABLE","message":"The resource availability request could not be completed.","errors":[],"traceId":"00000000000040008000000000000004"}
```

## Source and accepted qualification

| Boundary | Inspected implementation |
|---|---|
| Route and service trust | [Host ordering](../../../src/Services/OperationService/SmartParking.OperationService.API/OperationHost.cs) · [Endpoint](../../../src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityEndpoint.cs) · [Options](../../../src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityOptions.cs) · [Guard](../../../src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityGuard.cs) · [Service JWT](../../../src/Services/OperationService/SmartParking.OperationService.API/Authentication/FacilityDiscoveryAuthentication.cs) · [Error writer](../../../src/Services/OperationService/SmartParking.OperationService.API/Middleware/ApiErrors.cs) |
| Input and canonical retrieval | [Request parser](../../../src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityRequestReader.cs) · [Request model](../../../src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ReadResourceAvailability.cs) · [Population validator](../../../src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ReadResourceAvailabilityValidator.cs) · [Application handler](../../../src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ReadResourceAvailabilityHandler.cs) · [Reader](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityBatchReader.cs) · [Fact selection](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryFactBatchQuery.cs) |
| Returned fields, reason ordering and serialization | [Response writer](../../../src/Services/OperationService/SmartParking.OperationService.API/ResourceAvailability/ResourceAvailabilityResponseWriter.cs) |

Controlled [contract assertions](../../../tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityContractTests.cs) and [HTTP assertions](../../../tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityHttpTests.cs) cover transport behavior. The [PostgreSQL assertions](../../../tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityPostgresTests.cs) and [completed execution ledger](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) distinguish the earlier .3c isolated performance measurements from A14's four passing methods, each executed once, zero failures/skips/repeats. A15 accepted these five objectives:

| A14 method | Objectives and evidence |
|---|---|
| `PG_E2d_FutureAdmissionOwnersAndScope` | PG-E2D-01 admission-owner inclusion, entitlement/tails and scope isolation. PG-E2D-02 full vs motorcycle-only visibility preserves CAR totals, seven ordinary future SELECTs or eight when recovering accepted historical policy. |
| `PG_E2d_FutureOwnerUnionSentinel` | PG-E2D-03 at +2h, 4h horizon included the additional owner (2,049 rows, unknown G/W); 1h horizon excluded that owner (2,048 rows, exact 0/0); independently healthy site 1/1. |
| `PG04_DatabaseClockForecastAndBufferedHalfOpenStay` | PG-E2D-04 DB clock, actual vs projected motorcycle occupation, interval W inapplicable and B changing from 4 to 3 with the commercial buffer. |
| `PG04_ExclusiveForecastBoundaryOnOneDatabaseInstant` | PG-E2D-05 at the fact/calculation boundary of one DB snapshot, G/W changed from 0/0 immediately before cutoff to 1/1 at and after cutoff. Actual observation remained true. |

The .3c DB-backed samples qualify their recorded scenarios only. These four later methods establish the listed future semantics without a new future-mode p95 or production SLA. The current reference was checked without executing either suite.

## Facility integration checklist

1. Establish original Operator JWT, role and assigned/site tenant scope before minting the service credential. Agree real signer, credential lifetime, key custody, verification-key configuration, rotation and rollback with Operations.
2. Establish authentic publication, immutable asset/mapping revisions, independent registered and authorized visible evidence, and a timely structural observation. Close Facility's structural transaction before making one bounded read for the explicit site/category/time view.
3. On successful response, validate binding, selection, revisions, scope, row uniqueness and visible allowlist. Join genuine slot IDs. Preserve incomplete data, signed values within Operator scope and neutral geometry on incompatible or failed evidence.
4. Verify actual consumption, privacy, cancellation and reconnect/refresh with the installed Facility, Operations and FE. Preserve selected future/interval generation. Document representative payload/latency and manual acceptance separately.
5. Obtain explicit coordinated activation approval with the necessary Operations configuration. The accepted Operations-side qualification supplies neither installed-service trust nor deployed-consumer evidence.
