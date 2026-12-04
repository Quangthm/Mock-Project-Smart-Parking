# SPARK-276 discovery frontend handoff

## Frontend handoff · 1 December 2026

| Recipient | Immediate work | Integration milestone |
|---|---|---|
| Driver discovery (SPARK-276) | Integrate the merged exact-only search contract. Preserve the site-selection context and distinguish unknown availability, exhausted capacity, closure and service failure. | Use the existing contract for the 4 December demo. AV-29 fixtures and designs may be prepared separately. |
| Booking FE (D12) | Provide a shared entry for Driver discovery and chatbot using the actual siteId and permitted prefill. | Follow the approved D12 handoff. Booking is independent of AV-29 activation. |
| Operator/3D | Trace authorization, subscriptions, model/mapping sources, reread callbacks and how obsolete responses are discarded. | The composed AV-22 view, D08/AV-30.1 and SPARK-409 require separate contracts, verification and activation. |

The December 4 PR #122 demo at `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` uses four-field exact-only availability and v2 cursors. The published six-field exact/minimum feature and v3 cursors require coordinated consumer cutover. E2C2-D01–D09 and AV30-D01–D06 apply. See [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md), the [public parking-search specification](../../03-design/api/SPARK-272-parking-search.md) and the [D12 handoff](2026-12-01-D12-shared-booking-entry-frontend-handoff.md). Actual frontend integration has its own acceptance gate.

### Driver and Booking · 4 December demo

Call Operations `GET /api/parking-search`. Preserve siteId, origin coordinates from GPS, manual selection or an authorized last-booked site, vehicle category, current mode or paired start/end, radius, keyword, lot type, price, sort, limit and opaque cursor. Preserve server order. Distinguish hourly tariffs from total stay estimates. The merged contract returns an exact `availableCount` or null. Use observation time and `fieldStatus` when rendering. Motorcycle catalogue and price may be available even when availability is unknown.

In the earlier review the manual client called the legacy route and the details panel recounted slots. At the accepted DOC-A11 baseline, `FindParking.tsx` still constructs synthetic slot identities from `availableCount` in `mapDiscoveryLot`. This is a separate consumer implementation finding. Render the aggregate directly in the list, map labels and details panel. Never construct slotIds or derive headroom from green bays. Unknown current headroom must not prevent opening a form to review a stay. Retain valid pricing and authorized geometry when availability degrades. [Driver client](../../../FE/src/lib/driverDiscoveryApi.ts) · [FindParking](../../../FE/src/roles/driver/parking/FindParking.tsx) · [Details panel](../../../FE/src/roles/driver/parking/ParkingDetailsPanel.tsx)

D12 takes the selected siteId, optionally a CAR vehicleId owned by the account and valid times. The Booking owner resolves the site and registered slots through an approved source. After the user opens the form, BookingFlow obtains a fresh quote, confirms the immutable QuoteId and calls admission through the existing flow. Card prices, counts, holds and entitlements are never trusted booking inputs. If site or slot resolution is unavailable, identify the missing source and use C-lite to navigate to Search Parking for reselection. C-lite does not satisfy full D12 acceptance.

### Driver display after AV-29 activation

Both numeric fields must be present and nullable. `countQuality` governs interpretation, and `fieldStatus.availability` describes the evidence. Current CAR shows ordinary walk-in headroom W. Interval mode shows B for the entire stay. Display the observation time. For closure established solely by Facility, the Operations timestamp may be null. Keep price and distance independent.

| Case | English label |
|---|---|
| Exact 12, minimum 12 | 12 spaces available |
| Exact null, minimum 12, lowerBound | At least 12 spaces available |
| Exact 0 | No spaces available |
| Exact null, minimum 0, lowerBound | No positive availability confirmed |
| Unknown | Availability unknown |
| Empty result after positive filter | No confirmed available parking found |
| Dependency failure | Unable to load parking information |

Stale results withdraw both numbers. Show the stale status from the field and retain the separate `closed` reason for a closed site. With `availableOnly=true`, the backend retains a positive exact count or proven positive minimum. Minimum 55 sorts ahead of exact 49. Equal counts break ties by distance and then siteId. Preserve server order. Start at page one when filters change. On 400 `INVALID_CURSOR` (including v2 sent to v3), discard the cursor and check the query. On 409 `CURSOR_EXPIRED` or `SEARCH_CHANGED`, discard old pages and restart at page one with the still-valid context.

### Operator/3D and Driver refresh under AV-30.1

In the approved AV-30.1 target, when Facility commits a material change and its durable fact, Operations processes the fact and commits local reconciliation or records a successful no-op. Operations proactively recalculates current availability for the affected, supported site/category, including additions with no reservation, then sends a hint within the existing scope. Advisory failure cannot roll back the commit or repeat financial effects. Authorized views reread on the hint. Users may see the previous result between reads. If current changes from 40 to 35, a view showing tomorrow’s stay must reread that stay.

- The Operator view preserves the selected site, category, purpose and time and rereads the Facility-composed view under the approved integration target. Facility verifies authorization and joins one Operations read for that selection to actual SlotIds and model/mapping revisions. Display occupancy, protection, restrictions, backup and forecast separately. Discard obsolete responses after site, revision or selection changes. Coalesce hints into a bounded refresh.
- In the reviewed source, `ParkingLotLayoutHub` checks Operator scope, the broadcaster sends to site groups, and `watchOperatorLayout` in OperatorDashboard coalesces events before rereading the snapshot. The listener subscribes to `SlotStateChanged`, `OccupancyChanged` and `OccupancyReleased` and handles `SnapshotRequired` on connection. SPARK-409 must identify which event actually reaches the callback after infrastructure changes or booking-only changes. Driver coverage on that path is unverified. Driver views may refresh displayed results only through a supported, authorized subscription. Where none exists, retain manual refresh, interaction, resume/reconnect and cursor restart. [Operator hub](../../../src/Services/OperationService/SmartParking.OperationService.API/Hubs/ParkingLotLayoutHub.cs) · [FE listener](../../../FE/src/lib/operatorLayoutLive.ts)
- This work belongs to D08/AV-30.1 and SPARK-409. Do not introduce a shared Driver/Owner hub, polling timer, automatic search loop, full-result push or persisted precomputed counts. One proactive Operations evaluation and one authorized view reread are accepted costs.

**Acceptance evidence.** The Driver owner should identify the request caller and card/map/panel files, supply release-specific fixtures, show current exact/null examples and the seven next-release labels above, and demonstrate stale, error, price, ordering and restart behavior. The Booking owner should return the entry signature, both callers, site/slot resolution source, evidence that opening the form performs no business write, full D12 or C-lite status, and any blocker. The Operator owner should trace hub → group/authorization → event → callback → Facility read, demonstrate late-response rejection on site/interval changes and show retained geometry on failure. Record the SHA, cases run and outstanding, and work awaiting .2c or AV-22/AV-30.1. Future integrations have no demo activation approval.

---

## Exact-only integration reference

This is an integration requirement, not a claim that the guest or Driver map has shipped. SPARK-272 delivers the backend reads. Replace the legacy `/parking-lots` integration in `FE/src/lib/driverDiscoveryApi.ts` with Operations `GET /api/parking-search`; retain the project's existing HTTP, session and authentication conventions. See [the canonical contract](../../03-design/api/SPARK-272-parking-search.md).

Display current CAR `availableCount` as ordinary walk-in headroom and retain null for unknown. A resource view may show more available bays. Use each bay’s own overlay and the backend aggregate as supplied. An extra protection deduction has no corresponding colored bay. Interval counts still describe the requested stay. Under AV-21 the Driver value floors known signed headroom at zero. Only a future authorized Operator projection may expose the signed deficit. Facility must bind model membership, exclusive category, owner observation time and ordinary inventory to the same published revision before composing a selected-site view. Floor selection affects display rows only.

## Driver origin and first search

1. Open Find Parking, initialize the map, and show a location-resolution loading state.
2. Request permitted browser/device geolocation through the existing frontend mechanism. It may use GPS or another browser-supported positioning technology. Accept only usable coordinates and accuracy for the intended map experience.
3. If device location is usable, use it as the search origin. Otherwise, call authenticated `GET /api/me/discovery/last-booked-location` once for the current account/session generation.
4. If `data` contains a usable site, use its coordinates and label it **previous booking location**. These coordinates are not the Driver's current position. If `data:null`, offer manual address or map selection. If the historical request fails, show a distinct lookup-failed state and still offer manual selection.
5. Resolve the selected registered vehicle's supported category, or ask the Driver to select `CAR` or `MOTORCYCLE` when necessary.
6. Search with `lat`, `lon`, explicit `vehicleType` and initial `radiusKm=5`. Render returned public facilities on the map and list.

Handle granted, denied, unsupported, timed-out and inaccurate/unusable geolocation distinctly. Do not repeatedly prompt after denial or track location continuously. Manual address geocoding and explicit map-center selection are both valid origins. Manual selection always wins over automatic initialization: tag each origin request with the current selection/session generation and ignore delayed GPS or historical replies from an older generation. Account change, logout or a newer manual selection must invalidate pending historical and search responses.

## Guest workflow

A guest can open the intended public map, use permitted device location or manually chosen coordinates, explicitly select a supported vehicle category, and call the **same public search endpoint**. Current and interval search, filters, sorting and radius expansion are public. A guest can inspect public facility details and prices but must authenticate before creating a reservation. Never call the authenticated historical-location endpoint for a guest. Preserve selected facility, category and stay across authentication where appropriate; after login obtain a real compatible slot and perform fresh SPARK-273 quote review and admission. The guest map remains frontend work.

## Canonical request mapping and controls

| Legacy/client concern | Required Operations contract |
| --- | --- |
| Legacy `/parking-lots` route and `latitude`/`longitude` query names | `GET /api/parking-search` with required `lat` and `lon`. |
| Implicit category and legacy lot types | Explicit `vehicleType=CAR` or `MOTORCYCLE`; optional lowercase `lotType=outdoor`, `basement`, or `multi_storey`. |
| Offset pages | Opaque `data.nextCursor`; no offset pagination. |
| Availability and prices | Optional `availableOnly`; nullable `availability.availableCount` and `price`, with `fieldStatus` and `sourceAsOf`. |
| Stay and price bounds | Paired `startAt`/`endAt` with offsets, optional `timeZone=Asia/Ho_Chi_Minh`; `minTotalVnd`/`maxTotalVnd` only for interval estimates. |
| Response | `{success:true,data:{items,nextCursor,asOf},traceId}`; items carry site identity, address, coordinates, straight-line `distanceMeters`, availability and price. |

Provide facility-name `keyword`, nearest `sort=distance`, lowest `sort=price` and most available `sort=availability`. Keyword is a literal case/accent-insensitive substring of published names within the **chosen geographic radius**, not a nationwide or address search. Debounce input. Start at 5 km and let the user expand deliberately to 10, 20 or 50 km; do not broaden automatically. Allow searching around a manually selected map position. Use an explicit “Search this area” action or another bounded interaction rather than querying continuously during map movement. Offer category, lot-type and `availableOnly` filters, current versus interval mode, and interval total-price bounds.

Changing the effective origin, radius, category, keyword, sort or any other filter starts a new search and clears the old cursor. A continuation must repeat the bound request parameters. Cancel or ignore superseded responses. On `SEARCH_CHANGED` or `CURSOR_EXPIRED`, restart pagination from page one rather than appending incompatible items. A ranked continuation can restart after a relevant price, count or matching-site change beyond the current page.

## Rendering and failure states

Keep distinct loading, available, full, closed, unknown, stale, empty-match, invalid-input, rate-limited, dependency-failed and timeout states. Under the merged exact-only contract, `availableCount=0` establishes zero ordinary current headroom or zero whole-stay bookability. Individual bays may still appear vacant. Use `fieldStatus.availability` to interpret a null count. `price.amountVnd=0` is a known zero price; `price=null` is unknown/stale according to `fieldStatus.price`. Current `price` is an hourly tariff (`billingUnit=hour`); interval `price` is an estimated total (`billingUnit=total`). `distanceMeters` is straight-line distance, not driving distance or travel time. Motorcycle pooled availability is unsupported and must not be shown as an exact zero or positive count. Do not load all operational layouts to render aggregate search results.

Search results are observations, not admission guarantees. Preserve selected site, vehicle/category and stay, then obtain detailed layout and an actual compatible slot through the authoritative slot-selection flow. Never synthesize slot IDs from aggregate counts. Continue through SPARK-273 quote review and reservation admission, which rechecks live rules and can reject a previously displayed site or slot. No frontend files were changed by SPARK-272.
