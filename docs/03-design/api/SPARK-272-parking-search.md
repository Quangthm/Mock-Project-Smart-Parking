# SPARK-272 parking search API

**3 December 2026 · SPARK-272 configuration cutover.** Operations forwards a bounded batch of site/tenant pairs to Payment with its signed `discovery:prices:read` permission. Fresh, version-bound Facility candidate evidence supplies the tenant for every site in the batch. A site with no usable attribution causes a dependency error. A scoped site without a tariff returns `not_configured`. The pricing request carries sites, vehicleType, at and paired optional startAt/endAt. Payment selects an immutable SITE revision covering the whole stay. Explicit discoveryEstimate terms take precedence over versioned Owner grace.

The canonical discovery route is `GET /api/parking-search` on Operations. Its authorization classification is PUBLIC. It accepts no body and returns JSON with `Cache-Control: no-store`. Search provides observed availability for a published site and category. Reservation admission makes the final booking decision.

### Additional-site publication for the Development demonstration

An active Owner creates an additional site under their authorized tenant. Facility records the creation actor, site, tenant and Development marker atomically in its structure audit. The site enters the catalogue only after the Owner registers parking resources, saves the entrance and explicitly publishes. Policy and tariff configuration use the existing Operations and Payment workflows.

For additional-site publication evidence, UserService checks the current Owner scope and the approved initial application. Its service-authenticated call to `POST /internal/sites/validate` supplies one site, the approved tenant, the Owner's user ID and the review timestamp. Facility verifies an active undeleted site and tenant, the tenant's first-site receipt, and the matching marked creation after approval. It returns the current lot type. Both services require Development for this extension. At publication, Facility locks the site and tenant, repeats the evidence check, matches the profile and entrance, and checks registered resources for each advertised category. Existing initial-site receipt checks, publication revisions and invalidation triggers continue to apply. Older unmarked sites need their existing approval basis.

For reproducible requests using the five prepared MVP sites, see the [SPARK-272 manual rehearsal guide](../../04-testing/postman/SPARK-272-manual-test-guide.md). It includes the seeded coordinates, radius and ranking examples, and offline expectations for current and interval availability.

The [implementation register](../../05-project-management/decision-log/deferred-and-implementation-register.md#mvp-seed-production-follow-ups--28-november-2026) records the historical seed findings and related follow-ups. The current CAR protection correction is described below.

## Contract status · 1 December 2026

**December 4 demo baseline.** PR #122 merged the four-field exact-only `availability` object and v2 cursors. Use the Query, Availability and pricing, Errors and handoff, and Private Facility evidence sections below for this release. A minimum-only calculation still yields a null public `availableCount` and fails the positive filter. The current closure path copies the Facility window observation into `sourceAsOf.operations` even though it bypasses the Operations reader. Installed-service verification is a separate gate. [Merged PR #122](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/122)

**Published feature implementation.** At `76995626db85bb5d00a5adbafbadf7da45cf95d0` Operations implements the six-field projection and v3 cursor below. The December 4 demo remains on PR #122 at `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a`. Both public baselines accept current or paired interval selection. Public explicit future-point selection awaits separate contract review. The default-disabled Facility-to-Operations private read also supports explicit future points and signed projected CAR headroom. Producer alignment (.2b) and coordinated consumer activation (.2c) remain separate. Pricing, history origin and anonymous search retain their established contracts. [Availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) and [private resource specification](SPARK-272-resource-availability.md).

### Upcoming response and provenance

Each item carries all six members of `availability`. Both counts are explicit JSON integers or null. `kind` selects `current` or `interval`. For current CAR use the canonical W measure and floor each present value at zero. For interval CAR use the canonical B measure. The authorized private Operator read retains signed headroom. A zero minimum leaves exact zero unproven.

| Canonical result | `kind` | `availableCount` | `minimumAvailableCount` | `countQuality` |
|---|---|---:|---:|---|
| Exact W 49 | current | 49 | 49 | exact |
| Minimum W 48 | current | null | 48 | lowerBound |
| Exact W −2 | current | 0 | 0 | exact |
| Minimum W −2 | current | null | 0 | lowerBound |
| Exact B 12 | interval | 12 | 12 | exact |
| Minimum B 8 | interval | null | 8 | lowerBound |
| Minimum B 0 | interval | null | 0 | lowerBound |
| Unknown or stale | either | null | null | unknown |

A fresh minimum-only example is `{"kind":"current","availableCount":null,"minimumAvailableCount":48,"countQuality":"lowerBound","asOf":"2026-12-01T03:00:00Z","reason":null}`.

| Source at delivery | `availability.asOf` / `reason` | `sourceAsOf.operations` | `fieldStatus.availability` (freshness, reason) |
|---|---|---|---|
| Fresh canonical exact or minimum, including independently proven interval quota zero | Actual DB evaluation / null | DB evaluation | fresh, null |
| DB evaluated, applicable count unknown or missing | Actual DB evaluation / unknown | DB evaluation | unknown, unknown |
| Unsupported motorcycle or incomplete cohort skipped before DB, absent a separate closure proof | null / unknown | null | unknown, unknown |
| Fresh published closure that independently applies | Window observation / closed | null | fresh, null |
| Previously confirmed closure expires before current delivery, with no independent capacity proof | Last window observation / stale | null | stale, stale |
| Stale evidence | Last actual evaluation or closure observation if used, otherwise null / stale | Actual DB evaluation if used, otherwise null | stale, stale |

Closure publishes 0/0/exact. `sourceAsOf.facility` is the catalogue observation and `sourceAsOf.payment` the price or batch observation. A single final delivery time governs field withdrawal, filtering, ordering, digest and page `asOf`. Withdraw **both** counts when their evidence expires. Recheck known published current-window transitions with an exclusive end and interval closure against the original stay. Allowable observation clock skew never extends a validity boundary. C01 limits .2a to existing published windows and freshness. D19 preserves these public checks. The upcoming .2b structural producer supplies original-stay/point evidence without per-resource validity certificates. D18 applies a single structural input-age check to the private Operator read; it adds no private delivery-age check. Invalid catalogue, contradictory owner data, timeout and cancellation keep their existing failure paths.

### Upcoming filtering, ordering and cursor cutover

- Both filtering passes use the fresh confirmed count, `availableCount ?? minimumAvailableCount`. Positive qualifies. Exact zero, minimum zero, unknown and stale do not. An empty filtered page means no matching site had confirmed positive availability.
- Availability order uses confirmed count descending, all known values including zero before unknown, then distance ascending and site ID ascending. Minimum 55 precedes exact 49, which precedes minimum 48. Quality does not break ties.
- Use protection purpose `Operations.PublicDiscovery.Cursor.v3` and bind the same normalized filter, catalogue revision, five-minute anchor and last row. Availability `Primary` is the confirmed count. Hash the entire final ordered matching population before pagination as `(SiteId, rank, DistanceMeters, countQuality)`. An exact-to-minimum transition at equal rank beyond page one changes the digest. Timestamps and unrelated prices do not.
- Price keeps its own ordered ID/price/distance digest over final filtered membership. A quality change alone leaves it valid if membership and price rank hold. Distance keeps its live distance/site-ID keyset without a digest. A prior v2, malformed or differently bound cursor returns 400 `INVALID_CURSOR`. A valid cursor at five minutes returns 409 `CURSOR_EXPIRED`. Catalogue drift or changed ranked membership, value or digest returns 409 `SEARCH_CHANGED`. Discard incompatible pages and restart with the effective query.
- Facility and Operations commit independently. A result may arrive just after a material change. AV-30.1 calls for affected current evaluation after Operations commits applicable reconciliation or processes a no-op, then a supported scoped refresh hint. Its later implementation supplies no lock or booking guarantee. Booking obtains a genuine slot and fresh quote through the guarded SPARK-273 flow.

QA keeps executable Postman expectations on the merged contract for the demo. At coordinated activation, update request 04’s positive-count assertion, unknown/closure examples and ranked continuations. Verify a positive minimum, zero minimum, stale withdrawal, true unknown, and genuine owner failures through real consumers. The isolated C02 PostgreSQL regression passed. After departure and removal of accepted protection evidence on one named CAR bay, the response contained `availableCount=null`, `minimumAvailableCount=56` and `countQuality="lowerBound"`. The availability field was fresh, its reason was null, and `availability.asOf` matched the Operations database evaluation timestamp. The site qualified for `availableOnly=true`. An incomplete Facility cohort returned two null counts and `unknown` quality and was excluded. This exercised real Operations persistence with controlled Facility and Payment replies. [C02 execution record](../../../ai/tasks/completed/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md) [Facility handoff for .2b](../../05-project-management/handoffs/SPARK-244-PR105-Facility-3D-Architecture-Handoff.md)

---

## Query

The query parameters apply to both public releases. In the table, `availableOnly` describes the PR #122 demo filter. The published feature uses the positive confirmed-count rule under “Upcoming filtering, ordering and cursor cutover”.

| Parameter | Requirement |
| --- | --- |
| `lat`, `lon` | Required finite decimal coordinates. Latitude is −90 to 90 and longitude is −180 to 180. Supply GPS or explicitly chosen manual coordinates. |
| `vehicleType` | Required `CAR` or `MOTORCYCLE`. Registered CAR slot availability is supported. Motorcycle pooled availability is unknown. |
| `radiusKm` | Optional, default 5, greater than 0 and at most 50. |
| `lotType` | Optional `outdoor`, `basement`, or `multi_storey`. |
| `availableOnly` | Optional Boolean, default false. A site passes when its fresh, exact public `availableCount` is greater than zero. |
| `startAt`, `endAt` | Optional paired ISO timestamps with offsets. They are normalized to UTC. `startAt < endAt`, duration at most 24 hours, start at most seven days ahead. Omit both for current availability. |
| `timeZone` | Optional, default and only accepted value `Asia/Ho_Chi_Minh`. |
| `minTotalVnd`, `maxTotalVnd` | Optional nonnegative integers for interval searches only. Require a known interval estimate within the specified bounds. |
| `limit` | Optional 1–50, default 20. |
| `cursor` | Optional opaque continuation from `data.nextCursor`. Preserve every filter and coordinate when continuing. Expires after five minutes or catalogue revision change. |
| `keyword` | Optional facility-name substring. Trimmed length at most 100 characters; empty or whitespace-only means no keyword filter. |
| `sort` | Optional `distance` (default), `price`, or `availability`. Values are lowercase and case-sensitive. |

Unknown query names are ignored by the current parser. An explicitly empty value for a recognized parameter other than `keyword` is invalid; omit an unused parameter. The service evaluates up to 1,000 catalogue sites, reads owner batches of at most 100 sites, and applies filters and pagination after assembly. A continuation re-evaluates availability and price.

### Keyword and ranking

`keyword` matches **published facility names only** as a literal substring after outer whitespace trimming, case folding, and Vietnamese accent folding, including `đ`/`d`. It does not search addresses, use fuzzy matching, or expand the geographic radius. The trimmed input limit is 100 characters. It combines with radius, vehicle category, lot type, `availableOnly`, interval and interval-price filters. For example, with real local coordinates substituted:

```text
/api/parking-search?lat=10.75&lon=106.70&vehicleType=CAR&radiusKm=5&keyword=B%E1%BA%BFn%20%C4%90%E1%BB%97
/api/parking-search?lat=10.75&lon=106.70&vehicleType=CAR&radiusKm=5&keyword=ben%20do&sort=price
/api/parking-search?lat=10.75&lon=106.70&vehicleType=CAR&keyword=&sort=availability
/api/parking-search?lat=10.75&lon=106.70&vehicleType=CAR&startAt=2026-12-01T09%3A00%3A00%2B07%3A00&endAt=2026-12-01T10%3A00%3A00%2B07%3A00&minTotalVnd=0&availableOnly=true&keyword=b%E1%BA%BFn&sort=price
```

`distance` orders nearest first by straight-line `distanceMeters`, then site ID. `price` orders the lowest **known fresh** `price.amountVnd` first; it compares hourly tariffs in current mode and total estimates in interval mode. `availability` orders the highest **known fresh** `availability.availableCount` first. For price and availability, unknown or stale values follow all known values. A genuine zero remains known and participates in ranking. Equal rank values break by distance, then site ID. Unknown or stale values also break by distance, then site ID.

### Cursor behavior

`data.nextCursor` is opaque. Repeat the same effective coordinates, filters, keyword and sort on continuation, including `limit`; changing a filter or sort with an old cursor returns 400 `INVALID_CURSOR`. The protected cursor expires after five minutes (409 `CURSOR_EXPIRED`), and a catalogue revision change returns 409 `SEARCH_CHANGED`. A cursor issued before this enhancement uses an earlier protection purpose and requires a fresh search.

Distance continuation retains its distance/site-ID keyset behavior while re-evaluating live owner data. Price and availability continuation additionally bind a digest of the ordered matching site IDs, primary rank values and distances. Relevant rank or membership changes, including changes beyond the displayed page, return 409 `SEARCH_CHANGED`; restart from page one rather than appending old results. Unrelated observation timestamp or trace-ID changes do not themselves alter that digest. Neither mode is a persistent result snapshot.

## Availability and pricing

This section specifies the four-field PR #122 response. The six-field feature response and its closure provenance are specified under “Upcoming response and provenance”. Pricing and booking-origin behavior apply to both.

Facility owns registered structural inventory, category compatibility, eligibility and maintenance. Operations owns recorded occupation, movement and departure, sessions, reservations, allocations and commercial quota. Facility structural freshness, tenant/site attribution, configuration version and completeness checks still apply. Operations also enforces its structural state and edit-hold checks.

For current named CAR inventory, `G` counts generally available ordinary bays. Signed headroom `W = G − R − U` accounts once for each effective occupied bay with an unfulfilled protected entitlement (`R`) and each independent compatible admission still unrepresented (`U`). Fixed backup never offsets `R`. The current public count is `max(0, W)` when W is exact. An internal deficit therefore appears as a known zero. A certified minimum alone or an unknown result yields `null`, including when G is exactly zero but W is uncertain. Published closure independently establishes zero. Operators retain discretion over physical entry.

Accepted protection begins at its inclusive start, using the accepted duration or an applicable historical revision. A live unpaid hold keeps its commercial commitment until its persisted deadline. Current counts use recorded occupation and exclude prospective booking buffer, interval quota and future projection.

For interval CAR, `availableCount` is exact whole-stay bookability `B`, or `null` for a minimum-only or unknown result. Facility evaluates structural eligibility for the original half-open stay `[S,E)`. Operations checks each named bay throughout `[S,E+buffer)` and caps compatible bays by remaining applicable commercial quota. It applies the shared SPARK-273 occupancy projection and each existing commitment’s accepted buffered end. Advance protection alone leaves an earlier non-overlapping stay compatible when the other conditions permit. An exhaustive read with no active quota adds no cap. Active zero quota yields zero. An unlocated walk-in creates no hypothetical named-slot claim.

Maintenance beginning exactly at `E` does not overlap Facility's stay check. A competing reservation beginning at `E` conflicts when the commercial buffer is positive. A competing reservation beginning at `E+buffer` does not overlap. Payment supplies the current tariff (`kind=tariff`, `billingUnit=hour`) or an estimate for `[S,E)` (`kind=estimate`, `billingUnit=total`). Search creates no quote or Payment order.

The success envelope is `{success:true,data:{items,nextCursor,asOf},traceId}`. Each item includes public site ID, name, address, coordinates, lot type, supported categories, `distanceMeters`, `availability`, `price`, `sourceAsOf`, and `fieldStatus`. `availability` contains `kind` (`current` or `interval`), nullable `availableCount`, nullable `asOf`, and nullable `reason`. The current count is the number of additional ordinary CAR walk-ins supported by the evidence. The interval count is compatible named CAR bays capped by the remaining applicable commercial quota. A current zero means no ordinary walk-in headroom, even when the model shows an individually available bay. Null covers minimum-only, unknown and stale availability. Published closure produces known zero with reason `closed`. A closed facility still appears when `availableOnly` is false.

`sourceAsOf.facility` is the catalogue observation. For a canonical count, `sourceAsOf.operations` is the Operations snapshot time. The merged Facility-only closure path copies the window observation into this field. The published feature contract corrects that provenance. `sourceAsOf.payment` is the price or price-batch observation. `fieldStatus` reports `fresh`, `unknown`, or `stale` independently for Facility, availability, and price. A general slot row update timestamp is metadata and does not prove physical-observation age. A missing estimate or tariff leaves `price=null` with an unknown reason. Unknown and stale availability keep `availableCount=null`. Full, unknown, stale, and unsupported outcomes remain distinct.

When present, `price` contains `{kind,amountVnd,billingUnit,policyVersion,asOf}`. `kind` is `tariff` in current mode and `estimate` in interval mode; `billingUnit` is `hour` or `total` respectively. Each `fieldStatus` member contains `{freshness,reason}`. Timestamps use offset-aware date-time values; nullable observations and reasons remain nullable rather than being replaced by a fabricated zero.

## Errors and handoff

Errors use `{success:false,code,message,errors:[],traceId}` without private owner details. Invalid input is 400 `VALIDATION_FAILED` or `INVALID_CURSOR`. Catalogue or publication drift and expired cursors return 409 `SEARCH_CHANGED` or `CURSOR_EXPIRED`. Rate limiting returns 429 `RATE_LIMITED`. Dependency failure, contradictory owner evidence, or an exceeded owner limit returns 503 `DEPENDENCY_UNAVAILABLE`. The five-second deadline returns 504 `DEPENDENCY_TIMEOUT`. Caller cancellation propagates.

Select a real slot through an authoritative slot read before booking. Preserve the site, category, and requested interval. The booking flow in [SPARK-273](../../04-testing/postman/SPARK-273-manual-test-guide.md) performs final account, plate, slot, policy, commitment, and payment checks. A displayed count does not reserve a slot or guarantee admission.

## Private Payment pricing

Operations calls `POST /internal/discovery/prices:read` with a short-lived Operations JWT for the Payment audience and the `discovery:prices:read` permission. The wire body is a batch of 1–100 distinct sites.

```json
{"sites":[{"siteId":"11111111-1111-4111-8111-111111111111","tenantId":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}],"vehicleType":"CAR","at":"2026-12-03T03:00:00Z","startAt":null,"endAt":null}
```

Payment uses each supplied pair to select effective immutable tariff revisions. Missing tariffs yield `not_configured`. Contradictory persisted attribution fails the read. Current search returns the hourly block rate. For an interval, one applicable revision must cover the whole stay. Payment uses its parking calculator with the revision's timezone, supported rounding mode, blocks and grace. Explicit `discoveryEstimate` terms take precedence over Owner `freeParkingGraceMinutes`. Unsupported estimate terms, wider-scope pricing and revision crossings yield `not_supported`. The version effective at an exclusive end boundary belongs to the next stay.

The signed candidate reply supplies the tenant for open and closed sites for both vehicle categories. Operations checks the exact ordered sites, publication versions, timestamps and batch limits before sending those pairs to Payment. Incomplete registered membership can establish tenant attribution. Only eligible open CAR sites with complete membership enter the capacity calculation.

## Private Facility evidence

Operations calls `POST /internal/discovery/v1/slot-candidates:read` with its existing service JWT and `discovery:slot-candidates:read` permission. The body contains 1–100 distinct `sites[{siteId,configurationVersion}]`, `vehicleType` (CAR or MOTORCYCLE), UTC `at`, and optional UTC `startAt/endAt` for the requested stay. The body limit is 32 KiB. The reply has `success`, `traceId`, and `data{asOf,at,startAt,endAt,items}`. Each item contains verified `siteId`, `tenantId`, `configurationVersion`, `registeredMembershipComplete`, and slots with `slotId`, `eligible`, and `fixedBackup`. A complete empty list establishes zero candidates for the requested cohort. An interval cohort certifies stock for the original stay only. Indeterminate evidence sets `registeredMembershipComplete=false`. A changed publication returns 409 `SEARCH_CHANGED`. Conflicting attribution or more than 2,048 registered slots in a batch fails instead of returning a partial list. This private evidence does not enter the public response.

Facility and Operations observe independent snapshots. Operations reads eligible CAR scopes in one read-only repeatable-read transaction. The legacy Facility physical-state enum and timestamps are validated at ingress. Operations sessions establish recorded occupation. Each tenant/site fact family admits up to 2,048 trusted rows. A 2,049th row withdraws that family’s completeness. Session overflow also affects admission completeness. Independent reservation-owner selection, proven blockers, quota zero and healthy neighboring sites can still yield exact results where the required evidence is complete. Missing material evidence keeps the affected public count nullable.

Whole-request catalogue/batch integrity errors and the five-second timeout retain their existing error responses. Query prioritization and a broader partial-search response remain deferred.

## Historical booking origin

`GET /api/me/discovery/last-booked-location` is an authenticated Driver read. The caller supplies no Account ID. Operations derives the Account from the validated actor, selects one reservation in `CONFIRMED`, `ALLOCATED`, `PARKING`, or `COMPLETED` with a non-null `ConfirmedAt`, orders by `ConfirmedAt` descending then reservation ID descending, and asks Facility for the selected site's current published location. It does not paginate history or try older bookings when that site's location is missing, withdrawn or unusable. No-store applies to responses. The coordinates describe a **previous booking site**, not the Driver's live location.

Successful responses use the normal `{success:true,data,traceId}` envelope. Illustrative IDs and coordinates below are examples, not fixture values:

```json
{"success":true,"data":{"siteId":"00000000-0000-0000-0000-000000000001","siteName":"Bến Đỗ Trung Tâm","latitude":10.75,"longitude":106.7,"confirmedAt":"2026-11-20T08:00:00+00:00"},"traceId":"example-trace"}
```

```json
{"success":true,"data":null,"traceId":"example-trace"}
```

No qualifying reservation requires no Facility call. A missing, withdrawn or unusable selected site yields `data:null`. Missing authentication is 401 `UNAUTHENTICATED`; a role other than Driver is 403 `FORBIDDEN`. Facility unavailability or a malformed/contradictory owner reply is a 503 dependency error (`OWNER_UNAVAILABLE` or `OWNER_CONTRACT_INVALID`); a missing Operations reservation schema can return 503 `PROTOTYPE_SCHEMA_NOT_READY`. These failures must not be interpreted as absence of history.

### Private Facility location read

Operations sends only the trusted site ID to `GET /internal/discovery/v1/sites/{siteId}/location`; it sends no Account ID, reservation ID, plate or vehicle history. Facility requires the existing Operations service JWT with the dedicated `discovery:site-location:read` permission. Successful replies use `{success:true,data,traceId}`, where `data` is either `{siteId,siteName,latitude,longitude}` or `null`. `null` authoritatively means no currently published, active, usable site location. Facility verifies publication, active undeleted site and tenant, matching tenant attribution, nonempty name and valid latitude (−90 to 90) and longitude (−180 to 180). Authentication, routing, transport and malformed-reply errors are failures, not authoritative absence. This read performs no writes and does not alter the SPARK-273 reservation Saga.
