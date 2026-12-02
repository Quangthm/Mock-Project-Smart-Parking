# Architecture Decisions

Store architecture decision records here.

Use this area for decisions about architecture, service ownership,
communication style, infrastructure, and integration boundaries.

A decision record must distinguish:
- established baseline
- proposed change
- open question
- deferred work

## Approved decisions

- [Authorization freshness and Account-current access — 2026-11-04](authorization-freshness-and-current-access.md): includes approved CQRS and numeric retry defaults; links the operation matrix and records deferred use-case details.

- [SPARK-272 availability architecture and integration](SPARK-272-Availability-Architecture-and-Integration.md) consolidates the approved calculation rules, structural and operational ownership, evidence levels and integration gates. The Operations CAR read is implemented. Facility composition, coordinated public cutover and realtime reconciliation have separate acceptance requirements. The foundation text awaits independent review and Lead acceptance.
