# Demonstration readiness

**Release** `2b6331cd9b7965bd081f1328eda371247884b31d`. **MANUAL ACTION REQUIRED** for qualification on the presentation machine. No presentation-machine run or elapsed time is recorded by this consolidation. Existing testing documentation has been accepted for submission. [Quality evidence](../04-testing-and-quality/SmartParking-Quality-Evidence-Index.md)

## Before the audience arrives

| Who | Observe on the presentation machine | If the check fails |
|---|---|---|
| Environment owner / controller, TBD | Record deployed SHA, image/build, actual time and UTC offset, isolated dataset anchor T, site aliases and payment mode. Confirm frontend, databases, APIs and broker refer to the same environment. | Use a known prepared environment with its revision disclosed. Keep the live data intact. |
| Khánh | Fresh Owner contact receives the challenge. First-lot draft is available in the browser used for review. Active Admin can review. Owner can sign in after approval. | Show each successfully observed step. Use the previously approved Owner for subsequent setup and label the transition. |
| Long | Verify platform/site effective times, late-arrival choice, tariff, model-to-slot registration, entrance coordinates and actual discovery of the new lot. | Use a compatible existing revision and an explicitly identified published fixture. Record the new-site issue. |
| Minh and Quang | Current and paired future searches return eligible CARs, a real slot and tariff. Quote, positive payable order and its deadline are available. Confirm the configured test channel, callback/status verification and final reservation read. | An unknown count or missing order is informative. Show it. Use a time-valid zero quote or labeled historical confirmed case. Preserve an unresolved request key. |
| Tiến | Assigned Operator can identify a current reserved arrival and a distinct walk-in, locate an unplaced car, prepare a fee and see its exit and released bay after settlement. Verify scoped SignalR refresh and recovery by rereading the layout. | Look up the plate manually if recognition fails. Show an existing session for observation. If net due is wrong, stop the reserved collection and demonstrate a separate reconciled case. |
| Văn | Check purchasable price, sale status, matching plate, confirmed purchase state, full ordinary coverage for the selected interval and the actual quote. | Show the seeded entitlement, its covered visit and a separately identified zero-amount case only when the quote supports it. |
| Kiệt | Check assistant health, enabled FAQ/search/private-read capabilities and chosen model. Try the agreed prompts on the intended role, with a permitted location. | Use an enabled FAQ or deterministic public search. Call a provider error or empty result by its displayed state. |
| Controller / flow owners | Capture safe fallback evidence with revision, capture time, role, site and resulting state. Open slides, manual and diagrams offline where available. Keep QR codes, real identities and authentication data out of captures. | Use the diagram and explain the missing observation. No current fallback recording is supplied here. |

## Rehearsal and handoffs

The checklist proposes a **30-minute** presentation. The following are planning windows, pending one timed run. Reserve Q&A separately once the team confirms its duration.

| Elapsed | Segment | Handoff |
|---|---|---|
| 0–4 min | Opening, problem and context | Establish the four roles and the purpose of the journey. |
| 4–8 min | Architecture | Switch to the Owner browser and prepared registration contact. |
| 8–14 min | Flows 1–4 | Khánh hands the approved first-site context to Long. Include optional Flow 5 only if time allows. |
| 14–19 min | Flows 6–7 | Minh hands Quang the same site, vehicle, slot and interval. |
| 19–25 min | Flows 8–9 | Tiến names the prepared arrival and shows actual session state. Flow 10’s placement remains a team decision. |
| 25–28 min | Flows 11–12 | Văn identifies fresh versus seeded coverage. Kiệt introduces the active assistant role. |
| 28–30 min | Summary, limitations and transition | Identify the deposit issue and simulation boundaries. |

Choose a primary and backup controller, decide whether to omit Flow 5, and confirm the presenter and placement for Flow 10. During the timed rehearsal, note actual flow duration, actor/site, request or session reference, displayed result and any fallback used. Use separate browser profiles for independent identities where possible. Keep the Owner/Admin agreement review in the same browser storage when needed, signing out before switching roles. Confirm the bookmarked manual and offline evidence on the backup device. [Detailed flow instructions](SmartParking-Demo-Scenario.md) · [Data and startup](SmartParking-Demo-Data-Guide.md)
