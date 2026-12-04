# Integrated release summary

**Application baseline** `develop`, `2b6331cd9b7965bd081f1328eda371247884b31d`. The checkout tracks `github/develop`. A read of the official `origin` returned this same SHA. Source presence, executed tests and successful presentation-machine operation carry different evidence. [Open this release](https://github.com/Quangthm/Mock-Project-Smart-Parking/tree/2b6331cd9b7965bd081f1328eda371247884b31d)

## What changed after the independent review

| Revision | Integrated change and consequence |
|---|---|
| `dbf43bbf7` · PR #139 | Previously reviewed integration of CAR discovery, availability and reservation work. Operations owns the commercial claim and actual parking. |
| `27c7a06f8` · PR #127 | Chatbot retest report and updated Facility, Operations, Payment and IoT QA masters. A dated blocker remains historical evidence until reproduced on a later revision. |
| `b772bec52` · PR #128 | Context, conceptual and service ERDs, workflow drawings and team Word report. The initial consolidation inventory used this SHA. |
| `e0722fc1f` · PR #143 | A separate customer demo seed was merged temporarily. The final release reverted it. Use the original MVP seed guide for the submitted scenario. |
| `da42160d7` · team report update | Moved and updated the team report, added the architecture drawing and supplied SonarQube evidence. |
| `2b6331cd9` · final selected SHA | Reverted PR #143. A direct tree comparison against `b772bec52` shows only the architecture drawing, report move/update and SonarQube document. Application source, runtime configuration, tests and seed scripts have no net differences between those two revisions. |

[Comparison from the independent review](https://github.com/Quangthm/Mock-Project-Smart-Parking/compare/dbf43bbf722cced956f129e516124b0f9651dfc3...2b6331cd9b7965bd081f1328eda371247884b31d) · [Current team report](../SmartParking-Mock-Project-Report-v2.docx) · [MVP seed guide](../../04-testing/SmartParking-MVP-Seed-Demo-Guide.md)

## What the team can claim

| Release class | Evidence-based assessment |
|---|---|
| Implemented in source | Four role-based web experiences. Six domain-owned services. Initial Owner registration and Admin review, site configuration and explicit publication, CAR discovery, reviewed advance booking, parking operations, monthly offer and purchase, historical records, 3D views, revenue reporting and scoped AI assistance have application paths. |
| Implemented, runtime qualification required | Effective private availability, newly published sites returning bookable data, callback-driven settlement and confirmation, durable redelivery, notification delivery, reconnect and covered receipt linkage require the deployed dependencies. Record the actual run before claiming the corresponding demo outcome. |
| Simulated | VNeID identity step and demonstration gate/slot/departure observations. A Development payment bypass, if selected, is a payment simulation. Existing provider-shaped seed orders represent fixtures. |
| Incomplete MVP | Reservation prepayment can be lost at departure billing. Partial monthly coverage and motorcycle booking/availability have limits. Admin-assisted recovery remains an agreed, undelivered requirement. End-to-end late-payment, no-show, refund and appeal recovery do not have general release qualification. |
| Deferred for presentation | Automatic reservation allocation and reallocation, yearly products and real hardware integration. Allocation-related records, protected capacity and Operations-local parking remain part of the architecture. |
| Future enhancements | Wider vehicle/pass support, production security, field equipment, reliability and load qualification, and extended payment/recovery workflows. Proposed commercial pricing requires agreement and workload evidence. |

The existing GitHub architecture/unit workflow succeeded on the exact release. The provided backend-only SonarQube screenshot belongs to the earlier `b772bec52` analysis. The Technical Lead accepted the existing testing documentation for submission. The rehearsal, equipment validation and physical proof remain separate. [Quality evidence](../04-testing-and-quality/SmartParking-Quality-Evidence-Index.md) · [Known limitations](SmartParking-Known-Limitations.md) · [Submission checklist](SmartParking-Submission-Checklist.md)
