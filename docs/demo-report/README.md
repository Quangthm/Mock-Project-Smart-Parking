# SmartParking final demonstration and technical report

SmartParking connects the decision to reserve a parking space with the work of running the lot. **Guest and Driver** search for parking, and a Driver manages vehicles, bookings, visits and passes. The other three authenticated roles are **Parking Owner**, **Operator** and **Administrator**. Owners configure and publish sites, Operators record actual visits, and Administrators review onboarding and set platform policy.

**Release under review:** `develop` at `2b6331cd9b7965bd081f1328eda371247884b31d`, verified against the official remote on 4 December 2026. The working branch tracks `github/develop`; a separate read of `origin` returned the same SHA. PR #139 supplied the reviewed parking integration at `dbf43bbf722cced956f129e516124b0f9651dfc3`. PRs #127 and #128 added QA evidence and team report material. PR #143 temporarily introduced customer demo seeds and was reverted. The final tree retains the original MVP seed and the team’s later report, architecture figure and SonarQube artifact. The release summary records the comparison. [Pinned release](https://github.com/Quangthm/Mock-Project-Smart-Parking/tree/2b6331cd9b7965bd081f1328eda371247884b31d) · [Release summary](08-release-status/SmartParking-Release-Summary.md)

## Read or present the submission

| What you need | Open this material |
|---|---|
| Printed technical report, from context through limitations | [Report PDF](01-technical-report/SmartParking-Technical-Report.pdf) · [Editable Markdown with figure sources](01-technical-report/SmartParking-Technical-Report.md) |
| First-time instructions for each role | [Software user manual](02-software-user-manual/SmartParking-User-Manual.md) · [Screenshot capture inventory](02-software-user-manual/screenshots/Capture-Inventory.md) |
| Requirements, decisions, schemas, APIs and service boundaries | [Technical design index](03-technical-design/SmartParking-Technical-Design-Index.md) |
| Accepted testing documents, revision-specific CI, executed results and evidence limits | [Quality evidence index](04-testing-and-quality/SmartParking-Quality-Evidence-Index.md) · [Supplied backend SonarQube report](SonarQubeReport.docx) |
| Flows 1–12, environment, accounts, fixtures and rehearsal | [Scenario](05-demonstration/SmartParking-Demo-Scenario.md) · [Demo data guide](05-demonstration/SmartParking-Demo-Data-Guide.md) · [Readiness and fallbacks](05-demonstration/SmartParking-Demo-Readiness.md) |
| Slides 0–15, assigned presenters and spoken transitions | [Team’s 18 slide images](Slide/) · [Presentation index and deck status](06-presentation/SmartParking-Presentation-Index.md) · [Speaking script](06-presentation/SmartParking-Presentation-Script.md) |
| Evaluator questions and evidence | [Technical Q&A](07-evaluator-qa/SmartParking-Technical-QA.md) · [Business Q&A and cost assumptions](07-evaluator-qa/SmartParking-Business-QA.md) |
| Current defects, incomplete scope and future development | [Release summary](08-release-status/SmartParking-Release-Summary.md) · [Known limitations](08-release-status/SmartParking-Known-Limitations.md) |
| Inventory, deliverable status and outstanding owners | [Submission checklist](08-release-status/SmartParking-Submission-Checklist.md) |

## What to expect in the demo

The six backend domains are **User**, **Facility**, **Operations**, **Payment**, **Notification & Audit** and **IoT**. The MVP includes CAR discovery and availability, advance reservation and payment, monthly subscriptions, operator check-in and checkout, owner reporting, 3D visualization and scoped AI assistance. The Driver selects a slot and reviews terms. Flow 7 ends with the reservation outcome. An Operator later records actual parking. Automatic reservation allocation and reallocation are deferred from this demonstration.

Gate, slot and departure observations use simulation. VNeID in the requirements is a consented simulation. A development payment bypass, if used, must be identified. Model answers, email, maps, financial callbacks and authorization for private availability depend on the deployment. A fixture with a transaction or receipt establishes sample data only. **The reservation-linked checkout path can omit the deposit credit.** Show the discrepancy and use a separately identified, correctly priced walk-in for settlement. [Known limitations](08-release-status/SmartParking-Known-Limitations.md)

The team’s latest Word report is in this package. The diagrams, contracts and QA reports remain available from the linked source paths. The PDF includes figure-specific qualifications where the source illustration shows a design target or a simulated interaction. [Latest team Word report and roster](01-technical-report/SmartParking-Mock-Project-Report-v2.docx) · [Earlier team draft at PR #128](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b772bec52f0697f8cfe32c94da97bf8eaa38fa38/docs/02-architecture/SmartParking-Mock-Project-Report-v2.docx) · [Team diagram collection](../02-architecture/diagrams)
