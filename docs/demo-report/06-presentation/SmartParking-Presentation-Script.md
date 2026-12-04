# SmartParking presentation script

**DRAFT — REVIEW REQUIRED.** This speaking copy follows the [agreed slide order](SmartParking-Presentation-Index.md). The checklist proposes approximately 30 minutes plus a separate Q&A period. Times below are rehearsal budgets. Use the outcome actually displayed. A prepared example should be introduced as such when changing accounts, sites or visits.

### Slides 0–2 · Introduction and context · 0–4 minutes

**0 · Phan.** “Welcome. We are Group 4 from CPL_NET06. We are presenting the Smart Parking Management System. We will follow a car from the Driver's search through a reservation, an Operator's record of the visit and its settlement.” Use the [team cover](../Slide/1.png).

**1 · Quang.** “An empty space at noon may already be promised to a Driver arriving later. The question at booking is whether the site can honor a particular stay. At the gate, the question changes to who entered and where the vehicle actually parked.”

**2 · Văn.** “A Guest can explore. A Driver manages a vehicle and a booking. An Owner configures a site, an Operator records visits and an Admin decides who may onboard. On this diagram the boundary encloses SmartParking. Payments, maps and other external services cross that boundary for specific tasks.”

### Slides 3–4 · Architecture · 4–8 minutes

**3 · Phan.** “The browser renders the map, booking screens and 3D layout. The six backend services persist their own records in PostgreSQL. Commands and queries are separated in the services that use MediatR. The browser can receive updates over SignalR.”

**4 · Khánh.** “Follow one booking across the diagram. Facility supplies the registered site and spaces. Operations decides whether it can accept that stay. Payment records verified money. Notifications can follow that decision. Keeping those records distinct also lets us explain a transfer that succeeds after a booking hold expires.”

### Slides 5–7 · Onboarding and configuration · 8–14 minutes

**5 · Khánh.** “This is a new Owner's first-lot application. We complete the required verification and submit it. Now I am switching to Admin to review that same application.” Show the decision. “The approved Owner can work with the first lot once its provisioning succeeds.” If the inbox or provisioning is unavailable, identify any prepared approved account before handing off to Long.

**6 · Long.** “Here is a platform policy in its configured unit. I will show the saved value and where it affects subsequent reservations.” Use the pre-agreed demonstration value. Existing accepted bookings retain their recorded terms where applicable.

**7 · Long.** “The Owner registers real space identities in the site structure, configures the tariff and policy, and checks the 3D layout. Next I will show the location and the publication state. Minh will search using a site whose data is ready for this run.”

### Slides 8–9 · Discovery, reservation and payment · 14–19 minutes

**8 · Minh.** “I am searching for a car space near this location. Current walk-in headroom and availability for my entire stay answer different questions. I will choose an arrival and departure, open a result and select a compatible space. Quang will use this selection to request a quote.”

**9 · Quang.** “The quote gives this vehicle's stay, price, deposit and terms. I will submit it and show the recorded admission result. If a deposit is due, the hold has a deadline. Payment verifies the transfer, and Operations decides whether the reservation can be confirmed.” Name the configured payment mode before using it. Show the recorded status. If it remains pending or becomes unsuccessful, say which outcome the system returned and end the flow there.

### Slides 10–11 · Parking operations · 19–25 minutes

**10 · Tiến.** “I am switching to the assigned Operator at a prepared site with a reservation effective now. Check-in opens the session. I will use the simulated scan to record the parking location. The 3D view can now show the observed occupation.” Introduce a walk-in as a separate visit if time permits.

**11 · Tiến.** “At checkout we identify the visit and review the charge before settlement. A previously paid reservation exposes a current issue. The checkout request can omit its deposit credit.” If the displayed balance omits the credit, stop that case before collection. “I will use this separate prepared walk-in to show settlement and simulated departure. Departure releases its space.” Show the recorded result before moving on.

### Slides 12–13 · Passes and assistance · 25–28 minutes

**12 · Văn.** “The Owner offers a monthly product for this site. The Driver selects a registered vehicle and reviews the period. Payment evidence and the committed entitlement determine whether the pass is active. For this coverage example, compare the site, plate and full interval.” Identify whether the entitlement was just purchased or prepared earlier. Show only the outcome returned.

**13 · Kiệt.** “I will use the signed-in role to ask where to find a reservation. If the authorized read is enabled, I can ask about my own booking. A Driver still reviews and confirms a reservation through the ordinary booking screen.” Rehearse the exact prompt and model or fallback mode in advance. If facts are unavailable, show how the assistant communicates that limit.

### Slides 14–15 · Results and questions · 28–30 minutes

**14 · Quang.** “The MVP connects four role-based web experiences to six services. Our journey covered discovery, advance reservations, monthly passes, parking operations, payments and reporting. The 3D view shows site state and the assistant helps users navigate. The recorded checkout credit issue needs correction. Next steps include automated allocation and reallocation, broader vehicle and pass support, assisted account recovery, advanced payment recovery, real hardware, and production security, reliability and scale.”

**15 · Closing speaker TBD.** “Thank you. We welcome questions. We can trace a booking, a physical observation or a payment back to the service that owns it. The technical report, user manual and quality evidence are available from the submission index.” Open the [evaluator entry point](../README.md).

**Optional material.** Leave Flow 5 out of the timed route unless a presenter and time slot are agreed. Hold Flow 10 for the team's decision on speaker, placement and screen. If either is included, use the original flow number and the [scenario](../05-demonstration/SmartParking-Demo-Scenario.md). Q&A follows the presentation.
