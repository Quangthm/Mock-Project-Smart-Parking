# SPARK-272 AV-D1 | Facility handoff for named motorcycle inventory

**AV-D1 remains evidence-blocked.** Facility must prove genuine exclusively categorized named motorcycle stock. AV-D2 pooled capacity requires a separate stock and correlation proof. The inspected CAR producer and private CAR evaluator confer no motorcycle counts or reservation capability.

## Evidence at the boundary

These are historical source findings from `11c5882d9485c82e3175875acc643c34126ea140`.

| Current source | What the consumer can establish |
| --- | --- |
| [DiscoverySlotCandidatesController.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/DiscoverySlotCandidatesController.cs) and [ReadDiscoverySlotCandidatesValidator.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/ReadDiscoverySlotCandidatesValidator.cs) | The Operations-authorized POST route accepts 1–100 distinct published sites, a UTC point or paired stay, and requires CAR. Its endpoint test expects HTTP 400 for MOTORCYCLE. |
| [DiscoveryCatalogueStore.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoveryCatalogueStore.cs) and [DiscoverySlotCandidateReader.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/DiscoverySlotCandidateReader.cs) | Catalogue membership uses the requested published category. The separate candidate query requires CAR in the publication, verifies site/tenant and configuration, and examines at most 2,048 nondeleted registered slots plus a batch overflow sentinel. It returns the observation time from its local read-only repeatable-read snapshot. Publication membership alone makes no assertion about stock representation. |
| [SlotEligibilitySql.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/SlotEligibilitySql.cs) and [ReservationSlotReader.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationSlotReader.cs) | Scoped explicit compatibility rows take precedence over the slot’s primary supported type. The predicate currently tests CAR. It checks tenant/site ancestry, active structure, backup, physical state and maintenance. The same SQL serves specific-slot CAR reservation checks. |
| [ReadDiscoverySlotCandidatesQuery.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/ReadDiscoverySlotCandidatesQuery.cs), [DiscoveryCandidateBatch.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/DiscoveryCandidateBatch.cs), [DiscoveryCandidateSite.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/DiscoveryCandidateSite.cs) and [DiscoveryCandidateSlot.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Application/Discovery/DiscoveryCandidateSlot.cs) | The request carries vehicle type. The reply binds times, tenant/site, configuration, completeness and slot ID/outcome/physical state/update time. It has no explicit response category or evidence that registered bays exhaust site/category stock. The current reader initializes completeness from the CAR registered scan and downgrades it on indeterminate evidence. |
| [02-facility-service-db.sql](../../../scripts/database/microservices/02-facility-service-db.sql) and [PostgresOperationalLayoutReader.cs](../../../src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs) | Stable slot IDs, primary type and explicit compatibility exist. The layout sums motorcycle maxima across spatial units and counts occupied projected slots by primary motorcycle type. Nested maxima can describe overlapping stock. A shared bay or unlocated visit has no authoritative pool-unit assignment here. The layout’s no-capacity-rows zero cannot certify an empty inventory. |

## Minimum private producer amendment

For a later approved producer, prove genuine SlotId, tenant, site, exclusive motorcycle category, applicable structural eligibility and fixed backup independently. Prove exhaustive membership for a completeness assertion. Keep visible membership independent of registered stock. Operations owns actual occupation and performs authoritative correlation. Missing evidence does not establish vacancy. Preserve time, scope, version, cancellation and overflow safeguards. Exact transport requires its own approval.

## Focused acceptance examples for Facility and Operations

| Fixture | Expected observation or decision |
| --- | --- |
| Complete named site with one CAR-only bay and one motorcycle-only bay | Each category obtains its own ID. Occupying the CAR bay leaves the motorcycle bay available. Reversing occupation reverses the result. |
| Duplicate category declarations for one physical bay | Withhold category availability where the exclusive category cannot be proved. |
| Complete empty motorcycle-only scope, incomplete empty scope, and three named bays plus unresolved other stock | Only the first scope supports zero from inventory. The other two stay unknown, including when the three named bays appear available. A separate fresh site closure can establish zero under the existing search contract. |
| Missing or contradictory category/scope | Withhold affected evidence. Reject misattributed, duplicate or oversized evidence under applicable safeguards. |
| Backup, inactive ancestor, maintenance covering a point/stay, restriction beginning at checkout | Exclude confirmed ineligibility. Preserve indeterminate maintenance when enforcement is unresolved. A restriction starting exactly at checkout does not overlap the requested half-open stay. |
| Occupied exclusively categorized motorcycle bay | Use authoritative Operations observation independently of Facility eligibility. Forecast expiry preserves actual occupation. |
| Delayed, mismatched-category or incomplete response | No fresh exact count. Exercise independent Facility and Operations timestamps, unknown filtering, valid empty zero and batch cancellation. Compare existing CAR outputs and reservation eligibility before enabling the consumer. |

## Integration order and ownership

Facility establishes genuine named coverage and eligibility. Complete and empty stock can prove inventory zero, while incomplete or unavailable proof leaves the result unknown. Operations verifies authoritative operational facts. Neither a Facility occupancy attestation nor occupied-set equality establishes this authority. AV-D2 remains deferred until disjoint pooled stock and correlation can be proved.

## Independent AV-E2 handoff

The [private resource availability specification](../../03-design/api/SPARK-272-resource-availability.md) is implemented for CAR and remains default-disabled. Authorized visible-only motorcycle observations do not prove motorcycle capacity. See [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) §§13–14, 20 for composition and evidence gates.
