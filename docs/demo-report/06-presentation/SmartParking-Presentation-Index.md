# SmartParking presentation index

**REUSED — EXISTING DOCUMENTATION.** The team's 18 slide images are available in the [slide export](../Slide/). The cover identifies **CPL_NET06 · Group 4**, FPT Software Academy, OJT Fall 2026, and **4 December 2026**. Its eight member names agree with the [current team report](../01-technical-report/SmartParking-Mock-Project-Report-v2.docx). [Team cover](../Slide/1.png).

**Deck consolidation — Phan.** The English slide order below follows the 1 December checklist and final Technical Lead decisions. The editable presentation master and its filename or shared link remain **BLOCKED — MISSING ARTIFACT**. The exported slides and the [speaking script](SmartParking-Presentation-Script.md) are available for rehearsal.

## Which image to project

Use this content map for Slides 0–15. Several printed page footers differ from the image filenames. The team export includes extra material, a missing policy slide and claims that need qualification.

| Agreed slide | Team image and contents | Projector cue |
|---:|---|---|
| 0 | [1 · SmartParking cover](../Slide/1.png) | Use the verified class, group, roster and date. In the English master render “Nhóm 4” as “Group 4”. |
| 1 | [2 · Context & Problems](../Slide/2.png) and [3 · What is SmartPark to you?](../Slide/3.png) | Use image 2 for the parking problem. Image 3 is optional supporting context within the same speaking slot. No demand-growth measurement is supplied. |
| 2 | [4 · Context Diagram](../Slide/4.png) | Explain the four roles. Label the edge camera/gate context as simulated for the demonstration. |
| 3 | [5 · Technical Stack](../Slide/5.png) | The quality-tool logos identify tools. Use the evidence index for actual run scope and results. |
| 4 | [6 · System Architecture](../Slide/6.png) | The diagram marks the Redis SignalR backplane as optional. Refer to the six database owners and show only the communication paths qualified for the run. |
| 5 | [8 · Owner Onboarding](../Slide/8.png) | Use the live screens or the [source-based review figure](../01-technical-report/figures/owner-review.drawio). The image places committed approval before Facility provisioning. Source records intent, provisions the first site, then activates the Owner and queues the decision email. |
| 6 | **No dedicated platform-policy page in this export.** | Long shows the Admin console. Use the [platform-policy figure](../01-technical-report/figures/platform-policy.drawio) as a reader's guide pending review. |
| 7 | [9 · Parking Site Setup & Publish Flow](../Slide/9.png) | This is Flow 4 (footer page 10). Show independent policy, tariff and publication results. |
| 8 | [10 · Driver Parking Discovery](../Slide/10.png) | This is Flow 6 (footer page 9). Use it after Owner configuration. |
| 9 | [11 · Reservation](../Slide/11.png) | Use this swimlane for advance reservation and payment. Its confirmation and unsuccessful outcomes match the demonstration scope. |
| 10 | [12 · Check-In](../Slide/12.png) | Identify the prepared visit, simulated gate and parking observation. |
| 11 | [13 · Check-Out](../Slide/13.png) | The diagram describes intended prepayment reconciliation. Use the walk-in branch for live collection when the reservation credit is missing. |
| 12 | [14 · Monthly Parking Pass](../Slide/14.png) | Identify what was purchased or preloaded. Distinguish a reconciliation request from an actual completed payout. |
| 13 | [15 · AI Parking Assistant](../Slide/15.png) and [16 · Demo Flow for AI-Chatbot System](../Slide/16.png) | Image 15 contains historical 2 December QA examples and a Vietnamese UI capture. Use the English workflow in image 16 or a rehearsed English live example. |
| 14 | [17 · Product scope and proposed follow-up work](../Slide/17.png) | The main heading is Vietnamese. Phan should replace it with the English title and include monthly passes, reporting and Admin-assisted recovery from the Slide 14 table below. Use the table directly until corrected. |
| 15 | [18 · Thank you / Questions & Answers](../Slide/18.png) | Closing speaker TBD. |

The extra [7 · Demo Project Flow](../Slide/7.png) labels Flow 7 “Book & Allocate” and positions Flow 10 as a fixed step. Omit this overview from projection until Phan updates the label to “Advance reservation and payment” and the team agrees the placement of Flow 10.

## Slide order

| Slide | Presenter | What belongs on screen |
|---:|---|---|
| 0 | Phan | **Smart Parking Management System**. Use FPT Software Academy branding, the eight member names, CPL_NET06 · Group 4 and 4 December 2026. |
| 1 | Quang | A Driver needs to know whether a car can park for the intended stay. An Owner and an Operator need to honor the booking and account for the physical visit. |
| 2 | Văn | The SmartParking boundary, four roles, Guest entry and external services. Use the [team context diagram](../../02-architecture/diagrams/01-context-diagram.drawio). |
| 3 | Phan | React/TypeScript, .NET services, PostgreSQL, RabbitMQ/MassTransit, SignalR, Three.js and Python recognition where applicable. |
| 4 | Khánh | Six service owners and their databases. Show which interactions return an immediate result and which publish facts after a change. Refer to [system architecture in the report](../01-technical-report/SmartParking-Technical-Report.md). |
| 5 | Khánh | **Flows 1 and 2.** The same first-lot application moves from Owner submission to Admin review. Show the decision and provisioning status. |
| 6 | Long | **Flow 3.** Show a platform reservation policy, its unit and the saved effective value. |
| 7 | Long | **Flow 4.** Show a configured site, registered parking spaces, 3D layout, site policy, tariff and explicit publication. Use the [Owner configuration figure](../../02-architecture/diagrams/flow%204%20diagram/flow4-business-flow-en.preview.png). |
| 8 | Minh | **Flow 6.** Locate a published site, select a CAR and compare current availability with availability for a specified stay. Use the presentation swimlane in [Discovery and Availability v3](../../02-architecture/diagrams/SmartParking-Discovery-Availability-v3.drawio). |
| 9 | Quang | **Flow 7. Advance reservation and payment.** Show quote, admission, temporary hold when payment is due, verified payment and Operations' reservation outcome. Use the presentation swimlane in [Reservation UML v6](../../02-architecture/diagrams/SmartParking-Reservation-UML-v6.drawio). |
| 10 | Tiến | **Flow 8.** Admit the reserved vehicle to a prepared site. Show the active session, then its recorded parking location after the simulated observation. |
| 11 | Tiến | **Flow 9.** Prepare checkout, review charges and settlement, then show departure and the released space. Use the walk-in case when the reservation credit would be incorrect. [Gate diagrams](../../02-architecture/diagrams/flow%208%20and%209/SmartPark-Checkin-Checkout.drawio). |
| 12 | Văn | **Flow 11.** Show the Owner's monthly offer and a Driver's qualifying vehicle, period and coverage. Identify any prepared entitlement or historical session. [Subscription diagram](../../02-architecture/diagrams/04-subscription-flow-and-sequence.drawio). |
| 13 | Kiệt | **Flow 12.** Show a role-appropriate question, its source or authorized result, and the handoff to the normal workflow where supported. [Assistant swimlane](../../02-architecture/diagrams/AIChatBot%20-%20Swimlance.drawio). |
| 14 | Quang | **MVP and future development.** Use the two groups below. |
| 15 | Closing speaker TBD · whole team for Q&A | Thank the evaluators, invite questions and keep the [technical](../07-evaluator-qa/SmartParking-Technical-QA.md) and [business](../07-evaluator-qa/SmartParking-Business-QA.md) answers available. |

Flow 5 (Operator creation) is optional, with presenter TBD. Flow 10 (Driver history/result) has no confirmed presenter or slide position. Both retain their original flow numbers. The meeting notes record conflicting information on Flow 10. The later checklist and Technical Lead instruction leave its assignment open. [Full demonstration scenario](../05-demonstration/SmartParking-Demo-Scenario.md).

## Slide 14 content

| Current MVP | Future development |
|---|---|
| Four role-based web experiences | Automatic allocation and reallocation |
| Six domain-owned microservices | Extended vehicle and parking-pass support |
| Parking discovery and availability | Admin-assisted account recovery |
| Advance reservations and monthly passes | Advanced payment and recovery workflows |
| Parking operations, payments and reporting | Real IoT and hardware integration |
| 3D visualization and AI assistance | Production security, reliability and scalability |

The checkout deposit-credit defect needs correction in the current product. Link the [release limitations](../08-release-status/SmartParking-Known-Limitations.md) in speaker notes so that “advanced payment and recovery” cannot be mistaken for completed financial correctness.

## Sources and handoff

| Material | Use and provenance |
|---|---|
| [Team Word report](../01-technical-report/SmartParking-Mock-Project-Report-v2.docx) and [diagram library](../../02-architecture/diagrams/README.md) | Reuse the cover, member spellings, context, ERDs and workflow visuals. Verify the exact diagram page in the projector copy. |
| [Demo scenario](../05-demonstration/SmartParking-Demo-Scenario.md), [data guide](../05-demonstration/SmartParking-Demo-Data-Guide.md), [readiness](../05-demonstration/SmartParking-Demo-Readiness.md) | Flow order, scenario switches, time-sensitive fixtures and rehearsal checks. |
| `SmartParking-Final-Demo-Preparation-Checklist-v2.md` and `SmartParking-Final-Presentation-Meeting-Notes.md` | External team files inspected in Downloads. The checklist records the agreed slide order, presenters and approximately 30-minute planning target. The organizer's timing remains open. |
| `SmartParking-Demonstration-Flows-Approved.docx` and `smartparking-mvp-presentation-technical-draft.md` | External team files inspected in Downloads. The approved flows supply actions. The earlier technical draft describes revision `1ac464f6`. Use the [release summary](../08-release-status/SmartParking-Release-Summary.md) for current claims. |

The local search covered the repository, project archives, Downloads and accessible project folders. A Google Drive file search and a Gmail search for a team presentation link both required reconnection. The location and filename of any externally shared master remain unverified.

**MANUAL ACTION REQUIRED.** Phan supplies the editable master or an evaluator-accessible presentation link, resolves the export corrections above, and checks the projector order. The team names its closing speaker and demo controllers and runs a timed rehearsal. Each presenter verifies their screen or figure against the agreed story.
