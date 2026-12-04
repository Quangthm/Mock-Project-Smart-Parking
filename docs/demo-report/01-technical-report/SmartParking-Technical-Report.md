# Smart Parking Management System

![FPT Software Academy](figures/fpt-software-academy.png)

**FPT Software Academy · Mock Project · Final demonstration technical report**

**Project team**  
Nguyễn Tường Văn · Võ Nguyễn Thành Long · Tăng Hồ Minh Quang · Vũ Minh Tiến · Đặng Tuấn Kiệt · Nguyễn Duy Khánh · Phạm Nhật Minh · Tạ Ngọc Hoàng Phan

**Ho Chi Minh City · 4 December 2026.** CPL_NET06 · Group 4 · OJT Fall 2026. [Presentation cover](../Slide/1.png)

**Integrated release** `2b6331cd9b7965bd081f1328eda371247884b31d`. [Open the print edition](SmartParking-Technical-Report.pdf). Print text on A4 and use the indicated A3 or A2 sheets at actual size.

## Contents

| Chapter | First PDF page |
|---|---:|
| 1. Context Diagram | [Page 3](SmartParking-Technical-Report.pdf#page=3) |
| 2. System Architecture | [Page 5](SmartParking-Technical-Report.pdf#page=5) |
| 3. Database Design | [Page 7](SmartParking-Technical-Report.pdf#page=7) |
| 4. Business Flow and Sequence Diagrams | [Page 19](SmartParking-Technical-Report.pdf#page=19) |
| 5. Demonstration Flows | [Page 37](SmartParking-Technical-Report.pdf#page=37) |
| 6. Known Limitations and Supporting Documentation | [Page 40](SmartParking-Technical-Report.pdf#page=40) |

## Chapter 1 — Context Diagram

People, systems and the scope of the demonstration

### The parking journey

A Driver needs to know whether a car can be accommodated for the intended stay before travelling. The Owner configures a lot, its sellable inventory and prices. An Operator records what actually enters, parks and leaves. An Administrator reviews the initial Owner application and sets platform policy. Guest access supports public discovery and assistance. An authenticated account is required for personal records and booking.

### How to read Figure 1.1

The central box represents the whole SmartParking system. Human roles and external providers exchange information across its boundary. Its six backend services and databases sit inside that boundary. Read “Partner” on the team figure as the Owner business context. The submission demonstrates a role-based web application.

### External actors in this release

payOS can verify transactions when the configured provider is reachable. Maps use MapTiler and media flows use Cloudinary where configured. Email and AI responses depend on the selected delivery and model adapters. Gate, slot and departure events in the demo use simulated observations. VNeID is a consented identity simulation. References on the figure to edge hardware, push delivery, account recovery and refunds express broader system responsibilities. They require separate implementation or runtime evidence.

[Team context diagram](../../02-architecture/diagrams/01-context-diagram.drawio) · [Requirements and actors](../../01-requirements/srs/smartpark-srs-v1.1.md)

**Figure 1.1 — System context.** The box at the center is SmartParking. Read provider and hardware labels together with the release qualifications on the preceding page. [Print figure, p. 4](SmartParking-Technical-Report.pdf#page=4) · [Figure source, sheet 1](../../02-architecture/diagrams/01-context-diagram.drawio)

## Chapter 2 — System Architecture

Which component makes each decision?

### A role-based web client

The React and TypeScript application presents four role experiences, a map and a Three.js layout. It submits requests to the responsible HTTP APIs. A rendered slot, a browser redirect and a SignalR update each need confirmation against authoritative service state before the presenter announces a business outcome.

### Six service owners

User owns identity, verification, vehicles and access. Facility owns parking sites, entrances, registered spatial units, slots, maintenance and publication. Operations owns admission, capacity and reservation commitments, operational policy, passes, parking sessions and actual parking. Payment owns retail prices, payment orders, transactions, settlement and invoices. Notification & Audit consumes events for delivery and audit projections. IoT hosts the assistant and recognition interfaces, with a Python component for recognition where enabled.

### How the components communicate

HTTP carries reads that need an immediate answer, including structural eligibility and price quotes. MassTransit and RabbitMQ carry admission decisions and verified financial events. An outbox can retain a committed event for later delivery, and consumers must handle redelivery. SignalR tells subscribed clients that a view changed. After reconnect the client reloads an authorized snapshot. Redis is an optional backplane in the architecture figure.

### Code and persistence

ASP.NET Core services separate the API, application, domain and adapters where applicable. User and Operations use command/query handlers with MediatR and EF Core. Facility includes Minimal APIs and raw Npgsql access. Each domain controls its own PostgreSQL data. No central application gateway or shared write database is required to explain this deployment.

[Design and implementation map](../03-technical-design/SmartParking-Technical-Design-Index.md) · [Source projects](../../../src/Services)

**Figure 2.1 — System architecture.** Team figure committed with the final release. HTTP, the broker and SignalR serve different needs. The Redis backplane and external adapters depend on deployment configuration. [Print figure, p. 6](SmartParking-Technical-Report.pdf#page=6) · [Figure source, sheet 1](../../02-architecture/diagrams/SmartParking-System-Architecture.drawio)

## Chapter 3 — Database Design

Reading the conceptual and service ERDs

### A booking and a visit are different records

A reviewed quote binds the terms for a car, a slot and an interval. An accepted reservation records the entitlement. Allocation records describe a placement or assignment. Operator check-in opens a parking session. A simulated parking observation records the actual slot. Departure closes the visit and permits release. An available-only monthly pass can cover eligible charges without promising a physical space. Payment orders and invoices preserve the financial history through these changes.

### Keys and ownership

Read each detailed plate within its named database. Primary keys identify its rows and same-database foreign keys can enforce relationships. A box marked external supplies the other domain’s identifier for messages or API lookups. Dashed or external relationships between services express a business association. PostgreSQL does not enforce foreign keys across these databases. Local replicas and projections cannot authorize a write to the owning service.

### Schema check at the integrated release

Seven canonical initialization scripts define six databases. Facility takes both 02 and 03a, including structure backup policies and operator incident records. Operations uses 03b, including quota configuration, reservations, parking sessions and its leased real-time outbox. Facility’s legacy occupancy projection ledgers and Operations’ per-site sequence allocator are absent from fresh initialization. Older volumes may retain them. The diagrams summarize business entities and omit some job scheduler and inbox/outbox plumbing. Use current SQL for physical names, types, constraints and upgrade requirements.

### Guide to Figures 3.1–3.11

Start with the conceptual relationships, then follow the detailed plates in domain order. The ten sheets split large domains by subject. Existing Tenant references in Facility serve local operations. User remains authoritative for identity and membership. The presence of allocation, recognition, appeals or refund records alone supplies no evidence that a particular automated workflow ran.

[Conceptual ERD](../../02-architecture/diagrams/02-conceptual-erd.drawio) · [Ten service ERDs](../../02-architecture/diagrams/03-service-erds.drawio) · [Canonical database scripts and upgrade notes](../../../scripts/database/README.md)

**Figure 3.1 — Conceptual ERD.** Follow the reservation, parking session and payment records across domains. External IDs connect the service-owned views. [Print figure, p. 8](SmartParking-Technical-Report.pdf#page=8) · [Figure source, sheet 1](../../02-architecture/diagrams/02-conceptual-erd.drawio)

**Figure 3.2 — Identity and access.** User ties business roles to accounts and vehicles to people. Site references cross into Facility through logical IDs. [Print figure, p. 9](SmartParking-Technical-Report.pdf#page=9) · [Figure source, sheet 1](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.3 — Authentication, onboarding and media.** Applications, contact verification and media holds retain their own state and ownership. The approval workflow persists intent before Facility provisioning and finalizes approval after success. [Print figure, p. 10](SmartParking-Technical-Report.pdf#page=10) · [Figure source, sheet 2](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.4 — Facility structure and registered slots.** Facility owns site geometry, spatial units and registered slots. Structure determines which locations are eligible for later assessment. [Print figure, p. 11](SmartParking-Technical-Report.pdf#page=11) · [Figure source, sheet 3](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.5 — Facility operations and audit.** Publication metadata, audit and synchronization records belong to Facility. An existing site requires explicit publication. [Print figure, p. 12](SmartParking-Technical-Report.pdf#page=12) · [Figure source, sheet 4](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.6 — Reservations and parking sessions.** Operations records the reservation claim and visit separately. The actual parking facts belong to Operations, including locally recorded placement. [Print figure, p. 13](SmartParking-Technical-Report.pdf#page=13) · [Figure source, sheet 5](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.7 — Passes, policies and capacity.** Capacity commitments, versioned operational policies and pass eligibility are distinct from Payment’s price and settlement records. [Print figure, p. 14](SmartParking-Technical-Report.pdf#page=14) · [Figure source, sheet 6](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.8 — Incidents, overrides and appeals.** An incident, appeal, reviewed decision and monetary adjustment have distinct owners and completion conditions. [Print figure, p. 15](SmartParking-Technical-Report.pdf#page=15) · [Figure source, sheet 7](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.9 — Payment and pricing.** Payment tracks tariffs, orders, transactions, invoices and refund records. A refund request or approved adjustment is not proof of payout. [Print figure, p. 16](SmartParking-Technical-Report.pdf#page=16) · [Figure source, sheet 8](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.10 — Notification and audit.** Delivery and central audit records describe downstream outcomes. A committed reservation need not imply email delivery. [Print figure, p. 17](SmartParking-Technical-Report.pdf#page=17) · [Figure source, sheet 9](../../02-architecture/diagrams/03-service-erds.drawio)

**Figure 3.11 — IoT, recognition and assistance.** Device and observation records describe a technical interface. The assistant also persists its own conversation and request history. [Print figure, p. 18](SmartParking-Technical-Report.pdf#page=18) · [Figure source, sheet 10](../../02-architecture/diagrams/03-service-erds.drawio)

## Chapter 4 — Business Flow and Sequence Diagrams

From a proposed site to a paid or covered visit

### Owner onboarding and platform policy

The prospective Owner supplies first-site information, verification and consent. Admin reviews the pending application. On approval User records intent, calls Facility to provision the first lot with a stable application ID, then finalizes approval and account state. A dependency failure can leave the intent retryable. The provisioned lot still needs configuration and publication. For a platform change, Admin edits a draft, publishes a revision and reads the effective scope and time. A stale or invalid draft needs correction. Existing accepted terms retain their recorded version.

### Owner configuration and discovery

Owner registers the actual spatial structure, sets permitted site policies, configures tariffs and explicitly publishes a prepared site. Structure comes from Facility, operational policy from Operations and pricing from Payment. For Flow 6 distinguish immediate walk-in capacity from the bookable whole stay. Unknown or stale inputs must remain visible. Read the v3 activity for decision logic and the sequence for the service exchanges.

### Reservation and payment

For Flow 7 the Driver reviews binding terms and submits a compatible registered car, selected slot and interval. Admission can reject the request. An accepted positive deposit leads to a temporary claim and a payment deadline. The QR screen initiates payment. The manual status check or verified callback can supply settlement evidence, after which Operations evaluates confirmation. Unpaid expiry releases the hold. Late money can need reconciliation. A qualifying zero-deposit path can confirm with a separate zero-value financial record.

### Parking, passes and assistance

The Operator checks in an eligible vehicle, then records actual parking through simulated observation. Settlement and physical departure are separate steps. Figure 4.12 explains how to check the deposit credit at checkout. Monthly passes cover eligible periods and vehicles under the published plan. Provider refunds and covered financial artifacts need evidence of their own. The assistant answers scoped questions or starts a draft in the normal booking interface. The human confirms the transaction.

[Onboarding review sequence](../../03-design/api/admin-approve-owner-api-design.md) · [Platform policy sequences](../../03-design/api/admin-platform-policies-and-integrations-spark-340-api-design.md) · [Service and API contracts](../03-technical-design/SmartParking-Technical-Design-Index.md) · [Team onboarding swimlane](../Slide/8.png)

**Figure 4.1 — Initial Owner registration and Admin review.** English print companion to the registration and review contracts. The illustration awaits Technical Lead review. Verify the decision and provisioning separately. [Print figure, p. 20](SmartParking-Technical-Report.pdf#page=20) · [Figure source](figures/owner-review.drawio)

**Figure 4.2 — Platform policy revision.** English print companion to the Admin policy contract. The illustration awaits Technical Lead review. A draft, a published version and a value effective now can be different. [Print figure, p. 21](SmartParking-Technical-Report.pdf#page=21) · [Figure source](figures/platform-policy.drawio)

**Figure 4.3 — Owner site configuration • business flow.** Team business flow. Rehearse first-site configuration, explicit publication and actual Driver discovery before using the new site in later flows. [Print figure, p. 22](SmartParking-Technical-Report.pdf#page=22) · [Figure source](../../02-architecture/diagrams/flow%204%20diagram/flow4-business-flow-en.preview.png)

**Figure 4.4 — Owner site configuration • sequence.** Facility owns structure. Operational policy and retail pricing have separate owners. A structural save alone cannot establish a sellable interval. [Print figure, p. 23](SmartParking-Technical-Report.pdf#page=23) · [Figure source](../../02-architecture/diagrams/flow%204%20diagram/flow4a-sequence-en.preview.png)

**Figure 4.5 — Site publication • sequence.** Read the response to publication and verify the site in public search. Use the prepared site as a disclosed fallback. [Print figure, p. 24](SmartParking-Technical-Report.pdf#page=24) · [Figure source](../../02-architecture/diagrams/flow%204%20diagram/flow4b-sequence-en.preview.png)

**Figure 4.6 — Discovery and availability • activity.** Flow 6 v3 simplified activity. CAR evidence may yield an exact count, a defensible minimum or an unknown result. [Print figure, p. 25](SmartParking-Technical-Report.pdf#page=25) · [Figure source, sheet 1](../../02-architecture/diagrams/SmartParking-Discovery-Availability-v3.drawio)

**Figure 4.7 — Discovery and availability • sequence.** Flow 6 v3 approved sequence. Public search and private authorized composition have different callers and activation requirements. [Print figure, p. 26](SmartParking-Technical-Report.pdf#page=26) · [Figure source, sheet 2](../../02-architecture/diagrams/SmartParking-Discovery-Availability-v3.drawio)

**Figure 4.8 — Advance reservation and payment • activity.** Flow 7 v6 activity. An unpaid hold can expire. Late verified settlement requires another eligibility decision or financial resolution. [Print figure, p. 27](SmartParking-Technical-Report.pdf#page=27) · [Figure source, sheet 1](../../02-architecture/diagrams/SmartParking-Reservation-UML-v6.drawio)

**Figure 4.9 — Advance reservation and payment • sequence.** Flow 7 v6 sequence. Browser return, verified Payment settlement and Operations confirmation are separate events. Notification follows independently. [Print figure, p. 28](SmartParking-Technical-Report.pdf#page=28) · [Figure source, sheet 2](../../02-architecture/diagrams/SmartParking-Reservation-UML-v6.drawio)

**Figure 4.10 — Vehicle check-in • business flow.** The team figure sketches a target gate process. On this release, simulated arrival and check-in open an initially unlocated session. A separate simulated scan records the actual bay. [Print figure, p. 29](SmartParking-Technical-Report.pdf#page=29) · [Figure source, sheet 1](../../02-architecture/diagrams/flow%208%20and%209/SmartPark-Checkin-Checkout.drawio)

**Figure 4.11 — Vehicle check-in • sequence.** The Operator uses an assigned site. Operations records the visit and actual parking separately. Physical barrier control and collection of an early-entry charge are outside this demonstration. [Print figure, p. 30](SmartParking-Technical-Report.pdf#page=30) · [Figure source, sheet 2](../../02-architecture/diagrams/flow%208%20and%209/SmartPark-Checkin-Checkout.drawio)

**Figure 4.12 — Checkout and departure • business flow.** Target settlement includes credit for verified deposits. The pinned Operations-to-Payment request can omit the credit. Use the stop rule in Flow 9. [Print figure, p. 31](SmartParking-Technical-Report.pdf#page=31) · [Figure source, sheet 4](../../02-architecture/diagrams/flow%208%20and%209/SmartPark-Checkin-Checkout.drawio)

**Figure 4.13 — Checkout and departure • sequence.** A payment or checkout result does not by itself release occupation. Demonstrate departure separately on a correctly settled visit. [Print figure, p. 32](SmartParking-Technical-Report.pdf#page=32) · [Figure source, sheet 5](../../02-architecture/diagrams/flow%208%20and%209/SmartPark-Checkin-Checkout.drawio)

**Figure 4.14 — Monthly subscription • business flow.** The offer, verified financial settlement and active pass are different records. A late or mismatched payment can require reconciliation. Payout is unqualified. [Print figure, p. 33](SmartParking-Technical-Report.pdf#page=33) · [Figure source, sheet 1](../../02-architecture/diagrams/04-subscription-flow-and-sequence.drawio)

**Figure 4.15 — Monthly subscription • sequence.** OpsDb and PayDb represent independently owned stores. The Owner sets price, while refund terms follow platform policy. A refund request does not prove payout. Demonstrate only an eligible full-coverage monthly CAR reservation. [Print figure, p. 34](SmartParking-Technical-Report.pdf#page=34) · [Figure source, sheet 2](../../02-architecture/diagrams/04-subscription-flow-and-sequence.drawio)

**Figure 4.16 — Assistant • business flow.** Scoped reads and FAQ answers use different paths. An answer or suggested booking card grants no authority to create a reservation. [Print figure, p. 35](SmartParking-Technical-Report.pdf#page=35) · [Figure source, sheet 1](../../02-architecture/diagrams/AIChatBot%20-%20Business%20Flow.drawio)

**Figure 4.17 — Assistant • sequence.** A model reply is checked against supplied context. Driver reads use service APIs. Provider failure and revoked access can change the delivered response. [Print figure, p. 36](SmartParking-Technical-Report.pdf#page=36) · [Figure source, sheet 1](../../02-architecture/diagrams/AIChatBot%20-%20SequenceDiagram.drawio)

## Chapter 5 — Demonstration Flows

Presenter handoffs and observable outcomes

### Flow 1 — Owner registration

**Khánh · Prospective Owner**. Start with a fresh demonstration contact and first-site details. Enter the business and first-lot information, provide the required evidence and consent, complete the simulated identity step and email verification. Show the pending application. Stale drafts or an undelivered OTP must be resolved before review.

### Flow 2 — Admin approval

**Khánh · Administrator**. Open the same pending application. Inspect the submitted first lot, review the evidence and approve. Show the finalized approval after Facility provisioning succeeds. If the call fails, show the retryable approval intent and use a disclosed prepared Owner for later configuration.

### Flow 3 — Platform policy

**Long · Administrator**. Open an editable platform policy in a demonstration environment. Review the current version, edit a draft and publish with the intended effective time. Read it back at the matching scope and time. A scheduled revision may leave today’s effective value unchanged.

### Flow 4 — Facility configuration

**Long · Parking Owner**. Using the approved first lot, set entrance and structure, register slots and inspect the layout and 3D view. Save a permitted site policy and retail tariff. Publish the site and check Driver discovery. If any prerequisite blocks publication or search, identify the missing dependency and switch explicitly to a prepared site.

### Flow 5 — Operator creation · optional

**Unassigned · Parking Owner**. With management access to the site, create or invite an Operator and assign the lot. Inspect assignment and activation status. A pending operator cannot serve as evidence of completed activation. Use an already active assigned account for Flow 8 when time is limited.

### Flow 6 — Discovery and availability

**Minh · Guest or Driver**. Start with a published site, compatible car and valid interval. Compare immediate availability with the requested whole stay, inspect evidence status and choose a compatible slot. Unknown or stale evidence can withhold a count. A search result does not reserve capacity.

### Flow 7 — Advance reservation and payment

**Quang · Driver**. Review the selected slot, registered car, interval, price and deposit. Submit once and show the temporary hold if payment is required. Show the in-app QR and deadline. Verify payment status, then read the reservation result. End at confirmed, rejected or expired. If settlement is pending, disclose it and show a separately identified recorded outcome.

### Flow 8 — Check-in and actual parking

**Tiến · Assigned Operator**. Use a prepared effective reservation or eligible walk-in at the assigned lot. Simulate arrival, check eligibility and open the parking session. Trigger the parking observation and inspect the actual slot and refreshed layout. Identify simulated evidence and distinguish arrival from parking.

### Flow 9 — Checkout, settlement and departure

**Tiến · Assigned Operator**. Use a prepared active visit. Review duration, billed fee, verified prepayment and remaining balance. Stop the reserved case on a missing credit. Use a prepared walk-in to demonstrate the valid settlement, recorded departure and released occupation. Identify the change of visit.

### Flow 10 — Driver history and result

**Unassigned · Driver**. Using the vehicle owner’s account and a completed visit, open reservation and parking-session histories. Compare status, dates and any linked payment record. A seeded visit remains historical. Placement in the live presentation is still unconfirmed.

### Flow 11 — Monthly parking subscription

**Văn · Parking Owner and Driver**. Publish an eligible monthly offer with pricing. As Driver select a registered car, review terms and verify payment before showing activation. Review a booking wholly inside supported whole-site day-and-night coverage and confirm zero due if returned. Partial coverage or yearly sales cannot stand in for this result.

### Flow 12 — AI parking assistant

**Kiệt · Guest or Driver**. Open the assistant, ask a project FAQ and request nearby parking for a car. For the signed-in Driver, request an authorized personal read where supported. Inspect the answer, source or cards. If the provider is unavailable, show its actual fallback. Any booking proceeds through the normal reviewed form.

[Demonstration scenario](../05-demonstration/SmartParking-Demo-Scenario.md) · [Dataset guide](../05-demonstration/SmartParking-Demo-Data-Guide.md) · [Role instructions](../02-software-user-manual/SmartParking-User-Manual.md)

## Chapter 6 — Known Limitations and Supporting Documentation

Product scope and proposed follow-up work

### Product scope

- Four web experiences serve Drivers, Parking Owners, Operators and Administrators.
- Six backend services manage identity, facilities, parking operations, payments, notifications and audit, and IoT.
- Drivers can find parking for a car, check availability for their stay, reserve a space, pay a deposit and buy a monthly pass.
- Operators record arrivals, parking locations and departures. Owners set tariffs and review revenue reports.
- Drivers and staff can explore 3D parking layouts. The AI assistant answers parking questions and helps Drivers find a lot.

### Future plans

- Automatically assign spaces to reservations and reassign them when a space becomes unavailable.
- Support more vehicle types and parking-pass options.
- Let Administrators help users recover their accounts.
- Extend payment reconciliation and refund workflows.
- Connect physical gates, cameras and sensors to the parking system.
- Strengthen security, improve recovery after outages and support more sites and users.

## Figure provenance

The [original team report](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b772bec52f0697f8cfe32c94da97bf8eaa38fa38/docs/02-architecture/SmartParking-Mock-Project-Report-v2.docx) supplies the Academy artwork and chapter structure. The [newer team Word report](SmartParking-Mock-Project-Report-v2.docx), received as a working file during consolidation, corrects four roster entries, populates the contents and includes the architecture figure. Its eight names are used on this cover. The team presentation cover confirms class and group. Both supplied byte-identical copies of the revised Word report are preserved. The supplied checklist, preparation guide and 24 photographed cinema reference pages informed the print order. The cinema sample supplies no SmartParking product or team details.

The native context and ERDs come from PR #128. Figure 2.1 uses the team architecture drawing, now committed in the final release. Figures 4.1–4.2 are English, source-derived reading guides awaiting Technical Lead review. The remaining figures preserve the team sources. Flow 6 uses v3’s simplified activity and approved sequence. Flow 7 uses v6’s activity and sequence. Their third pages are presentation swimlanes. The local v3 and v6 each omit a first-page subtitle relative to the pinned files. Retained cell labels, geometry and connections match. Editable working versions require inclusion by the Git owner for readers to reproduce the exact local rendering. [Figure and release inventory](../08-release-status/SmartParking-Submission-Checklist.md)
