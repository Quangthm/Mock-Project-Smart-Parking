# SPARK-272 · Owner policy publication consistency

> **Reader and writer scope · 2 December 2026.** Operations consumes valid persisted effective revisions and immutable accepted terms under §10 of the [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md). M01/M02 and PC01–PC06 still govern independent Owner-side publication consistency, site/platform concurrency, validation and atomic rejection of invalid publication. The writer defect remains open.

30 November 2026 · From Operations availability to the Owner policy teammate · Technical Lead review pending

**MVP decision.** Availability can use valid persisted platform and site revisions today. The source of a valid revision, whether seeded or published, is immaterial to the reader. The Owner publication defect remains open. M01 retains the reviewed delivery scope. M02 and PC01–PC06 govern the separate Owner correction. This handoff proposes teammate work for review.

**Evidence.** The inspected combined revision is `2e4f8074997b4cbc2ada7e1efa2c923332e3a4ee`. AV-E2c.1b was accepted at `b24f64e54e7a7b64894df14fb517fd7e4d96eaec`. Its controlled and disposable PostgreSQL evidence includes policy recovery at acceptance time and a prospective buffer read. The combined Owner suite passed four lifecycle and eleven security/integrity cases. Those fixtures use EF InMemory. Installed policies, publication races and final Owner workflow acceptance remain unverified. [SPARK-272 v0.9](../decision-log/SPARK-272-Architecture-Decisions-v0.9.md) · [SPARK-273 v0.8](../decision-log/SPARK-273-Architecture-Decisions-v0.8.md) · [Reader tests](../../../tests/Services/SmartParking.OperationService.Tests/DiscoveryCapacitySnapshotTests.cs)

## Reproduction from the checked-in source

1. Start with the approved platform seed and a site with an explicit late-tolerance choice and inherited numerics. Platform buffer is **0 minutes**. The only seeded numeric grant is `ARRIVAL_LATE_TOLERANCE` from 15 to 30 minutes. [Platform seed](../../../scripts/database/seeds/03b-reservation-policy-defaults.sql)
2. Read the Owner catalogue. `GetCatalogueAsync` supplies a fallback buffer range of 0–60 and marks it configurable. Submit `interBookingBufferMinutes: 15` in a draft. Both the nested and legacy flat request validators permit it. [Catalogue](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/LotPolicyRepository.cs) · [Draft validator](../../../src/Services/OperationService/SmartParking.OperationService.Application/Policies/Validators/SaveLotPolicyDraftCommandValidator.cs)
3. Publish the draft. `PublishDraftAsync` can write 15 into the site revision, supersede the predecessor, and consume the draft without applying the authoritative resolver to the candidate. This is source-confirmed behavior. No installed publication was exercised.
4. Read the revision. `ResolveValue` rejects the changed buffer because the platform supplied no grant. For a clear, otherwise bookable interval, discovery loses its effective commercial end and cannot certify a positive B. Public interval count becomes null when B lacks an exact result. An independently proven zero can survive. Guarded full-policy resolution fails closed with `RESERVATION_POLICY_UNAVAILABLE`. Inheriting the persisted zero yields a valid effective buffer. [Resolver](../../../src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationPolicyResolver.cs) · [Discovery consumption](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/DiscoveryCapacityPolicies.cs) · [Guarded consumer](../../../src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CommitQuoteHoldHandler.cs)

## Other source-confirmed behavior

| Boundary | Finding |
|---|---|
| Catalogue and UI | Numeric defaults and fallback ranges are embedded in the catalogue. It also supplies an alternative-offer duration, reallocation limit, product defaults and a late-tolerance boolean without equivalent persisted evidence. Platform selection takes the highest active version without checking its effective interval. Missing site metadata can appear as revision 1 with an activation date. The editor labels unrecognized sources as inherited and permits integer entry without bounds when a field is marked configurable. |
| Draft and scope | Nested `policies` takes precedence over the legacy flat fields. Save validates duplicated form ranges, then persists the normalized payload. The read handlers authorize the site, but their repository calls omit the validated tenant. Several draft, history, replay and transition predicates use site alone. This is a scope-hardening concern. No cross-tenant disclosure was observed. Both the draft reader and publisher can translate unreadable stored JSON into an empty draft. |
| Explicit choice | The publisher uses the submitted boolean, otherwise infers true when minutes are present, otherwise takes a predecessor value or true. Even a stored true can therefore lack evidence of an Owner choice. Platform seed leaves this flag null. |
| Publication and replay | Relational publication holds a site advisory lock. Draft save does not share it. On a new publish, supersession and predecessor changes are prepared before candidate validation. Replay already compares a draft hash or the consumed request envelope. The ingress validator checks that a schedule is still in the future before reaching replay. A retry after activation can therefore fail before its key is examined. |
| Bounds | The full revision mapper and catalogue deserialize bounds as records. Selected-key discovery explicitly reads both integer endpoints. Partial JSON can be interpreted differently, and the catalogue replaces parse errors with fallback ranges. The database enforces scope, effective ranges and fixed invariants. Its constraints do not grant additional numeric changes. |

[Draft reader](../../../src/Services/OperationService/SmartParking.OperationService.Application/Policies/Queries/GetLotPolicyDraftQuery.cs) · [Publish validator](../../../src/Services/OperationService/SmartParking.OperationService.Application/Policies/Validators/PublishLotPolicyCommandValidator.cs) · [Revision mapper](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationPolicyRepository.cs) · [Schema](../../../scripts/database/microservices/03b-reservation-operations-service-db.sql) · [Owner editor](../../../FE/src/roles/owner/policies/OperationalPolicyEditor.tsx)

## Ownership and MVP provisioning

The availability owner maintains the canonical evaluator, bounded reader, consumption of available evidence, and compatibility of the seed caller. The Owner policy teammate owns catalogue, draft, publication, Owner DTOs/editor, transaction integrity and the verification below. Later Admin/platform lifecycle coordination requires its own review.

For an existing MVP site, verify the effective platform and tenant/site pair, approved bounds, and explicit site choice. Keep a valid configured site, including its authorized overrides. For a missing site revision, the following existing command is available to the Lead during a separately authorized provisioning run. Supply the actual site GUID and the explicitly approved boolean.

```powershell
./scripts/seed-site-reservation-policy.ps1 -SiteId $actualSiteId -ArrivalLateToleranceEnabled $approvedChoice
```

The runner resolves the active, nondeleted site and tenant in Facility. It conditionally applies the approved platform seed in Operations, then creates an inheriting site revision or recognizes the matching one. Leave `-ReplaceExisting` off. A competing schedule or a different effective revision requires inspection. An invalid revision needs separate recovery approval. Preserve prior IDs, versions and accepted terms. Verify the site through strict policy resolution and interval discovery before relying on it. Avoid the affected changed-value publication path until the correction passes. Seeding cannot prevent a later invalid publish. [Runner](../../../scripts/seed-site-reservation-policy.ps1) · [Site SQL](../../../scripts/database/seeds/demo/05-site-reservation-policy.sql)

The five deterministic MVP ledger sites have their own site revision IDs, explicit choices and quota manifest. Their existing Operations fixture checks compatible installed platform history, rejects competing site revisions and verifies its expected rows. Provision those fixtures through their documented MVP seed flow. Running the generic site seed first for those IDs can create a competing revision. Offline preview uses synthetic history. [MVP script](../../../scripts/seed-mvp-data.ps1) · [MVP Operations SQL](../../../scripts/database/seeds/mvp/03-operations.sql)

## Proposed Owner correction

| Decision | Proposed application |
|---|---|
| PC01 · Persisted authority | Select exactly one effective platform row and at most one authorized tenant/site row at the decision instant using half-open effectivity. Display the actual site revision and time, nullable when absent. |
| PC02 · Override permission | Keep inheritance and configured zero. A changed numeric value requires an applicable persisted grant. Decode integer minimum and maximum explicitly. Normalize hours ×60, days ×1440 and counts ×1 with checked arithmetic. Project normalized bounds back to representable whole input units. Keep platform-only cancellation controls protected. No new numeric grants. |
| PC03 · Consistent validation | Preserve both input shapes and fixed invariants. Check submitted changes against the effective authority on save. Strictly decode and revalidate the full candidate under lock at immediate or scheduled publication using the existing mapper and resolver. An unfinished draft can lack the boolean. Publication needs an explicit site choice. Distinguish invalid input from missing authority with the existing error mapping. |
| PC04 · Truthful presentation | Show inherited, editable, unavailable and invalid fields using the existing per-field metadata. Expose the stored invalid input for explicit correction. Distinguish zero, false and unset. Keep fixed specific-slot mode identifiable. Display the optional reallocation count only with its own evidence, and leave unsupported alternative-offer and absent product values unavailable. |
| PC05 · Accepted history | Keep IDs, versions, accepted snapshots and their effective history. Recovery of existing invalid revisions requires a separately approved audit and forward revision. |
| PC06 · Atomic rejection | Serialize save/publish for one site. Capture the database decision time after lock acquisition. Handle successful replay before revalidation or elapsed-schedule rejection. Validate before changing tracked rows. Persist the new revision, supersession and draft consumption atomically. Rejection preserves the previous active revision, pending schedules and draft evidence. |

For scheduling, validate at the requested effective instant and check compatibility across already-recorded platform boundaries in the proposed site interval. Preserve the existing same-key hash/envelope checks, mismatch response and replay header. Test concurrent platform amendment through commit. The site lock and the scope-specific GiST exclusion constraint do not serialize platform and site writers together. How a *later* platform change is coordinated with existing site revisions and schedules remains a platform-owner decision. [Site concurrency](../../../src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/OperationsConcurrency.cs) · [Controller](../../../src/Services/OperationService/SmartParking.OperationService.API/Controllers/LotPoliciesController.cs) · [Policy catalogue requirements](../../01-requirements/business-rules/policy-catalogue.md)

### Proposed change inventory

Paths below are repository-relative. Join each directory to each listed filename. The narrow first checkpoint is publication validation and atomic rejection with its tests. The full reviewed proposal follows. No file deletions are proposed.

| Action | Directory | Files |
|---|---|---|
| Modify | `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/` | `LotPolicyRepository.cs`, `ReservationPolicyRepository.cs` |
| Modify | `src/Services/OperationService/SmartParking.OperationService.Application/Policies/Ports/` | `ILotPolicyRepository.cs` |
| Modify | `src/Services/OperationService/SmartParking.OperationService.Application/Policies/DTOs/` | `PolicyDtos.cs` |
| Modify | `src/Services/OperationService/SmartParking.OperationService.Application/Policies/Queries/` | `GetLotPolicyCatalogueQuery.cs`, `GetLotPolicyDraftQuery.cs`, `GetLotPolicyRevisionsQuery.cs`, `GetLotPolicyRevisionSnapshotQuery.cs` |
| Modify | `src/Services/OperationService/SmartParking.OperationService.Application/Policies/Validators/` | `SaveLotPolicyDraftCommandValidator.cs`, `PublishLotPolicyCommandValidator.cs` |
| Modify | `FE/src/lib/` and `FE/src/roles/owner/policies/`, respectively | `lotPoliciesApi.ts`, `OperationalPolicyEditor.tsx` |
| Modify | `tests/Services/SmartParking.OperationService.Tests/Policies/` | `LotPoliciesLifecycleTests.cs`, `LotPoliciesSecurityAndIntegrityTests.cs`, `SaveLotPolicyDraftValidatorTests.cs`, `PublishLotPolicyCommandValidatorTests.cs` |
| Modify | `tests/frontend/` | `owner-operational-policy.test.cjs` |
| Add | `tests/Services/SmartParking.OperationService.Tests/Policies/` | `LotPolicyPublicationDatabaseTests.cs` |

The four query callers would forward the validated tenant through the port. The repository would supply nullable site metadata through the DTO and frontend client. Keep the existing command handlers, controller, exception mapper, ownership validator, policy definitions, resolver and registration. The local text/rate `PolicyDraftEditor.tsx` is a separate component. The public parking-search contract and guarded writer ownership remain with their existing owners.

### Acceptance cases for the teammate

Use a complete platform fixture matching the seed unless a row explicitly changes it. Changed grants below are synthetic test inputs.

| # | Fixture | Required outcome |
|---|---|---|
| 1 | Buffer 0, no grant, null site buffer, explicit site boolean | Inherits exactly 0 and publishes successfully. |
| 2 | Same authority, submitted buffer 15 | Reject the save. Also reject publication of an existing such draft. Preserve predecessor and draft. |
| 3 | Persisted buffer grant 5–20, requested 15 | Save and publish succeed. Both runtime consumers read 15. |
| 4 | Same grant, requests 4, 5, 20 and 21 | Reject 4 and 21. Accept both endpoints when other invariants hold. |
| 5 | Missing/ambiguous applicable platform or missing required value | No invented default or effective value. Publication fails for unavailable authority. |
| 6 | Grant absent, missing one endpoint, non-integral or reversed | No fabricated editability. Absence permits valid inheritance. Malformed material evidence cannot justify a changed value. |
| 7 | Persisted 0, missing value and explicit false | Distinct values through catalogue, API and editor. |
| 8 | Hour bounds 90–150 normalized minutes, day bounds exactly 2880, count 1–3 | Only 2 whole hours, exactly 2 days, count 2 remains 2. Overflow rejected. |
| 9 | Proposed 90-minute minimum and inherited one-hour maximum | Reject the effective combination. Preserve positive hold and fixed late-tolerance constraints. |
| 10 | Explicit false, explicit true, or only late minutes supplied for an unset choice | Preserve each explicit boolean. The unset case cannot publish. |
| 11 | Save 15 under 5–20, narrow grant to 0–10 before publish | Reject after re-reading current authority. Keep the draft and predecessor. |
| 12 | Different grants before and at scheduled instant T | Use authority at T. Test T−ε, T, same-time replacement and an already-recorded later conflict. Identify separately any guarantee requiring future platform coordination. |
| 13 | Reject immediate and scheduled replacements, then inject a persistence failure | Fresh context sees original revision, effective ranges, pending schedules, draft payload, versions and replay state intact. |
| 14 | Replay success after draft consumption, authority change or scheduled activation | Return original revision, time and replay header once. Different envelope or new draft hash conflicts. |
| 15 | Foreign Owner, tenant, site, draft or key | Deny unauthorized access. Scope all reads/writes to the validated site/tenant and record the authenticated actor. |
| 16 | Booking accepted with four-hour protection, followed by valid two-hour policy | Preserve old snapshot and exact references. Established earlier booking keeps four hours. New booking uses two. |
| 17 | One eligible vacant bay, complete facts, valid quota/window and published 15-minute buffer | Exact B=1 for clear stay, B=0 with a claim inside the tail, B=1 at its exclusive end. Guarded read resolves the same revision and 15 minutes. |

**Controlled gate.** Exercise both request shapes, disabled/unavailable fields, invalid-state correction, schedule/replay, site switching and the HTTP error envelopes. Run the four listed Operations test classes and `node --test tests/frontend/owner-operational-policy.test.cjs`. The existing lifecycle fixture grants payment hold 5–30. The security fixture accepts changed values without grants and accepts an inferred non-null boolean. Replace those expectations with independent outcomes above. [Lifecycle fixture](../../../tests/Services/SmartParking.OperationService.Tests/Policies/LotPoliciesLifecycleTests.cs) · [Security fixture](../../../tests/Services/SmartParking.OperationService.Tests/Policies/LotPoliciesSecurityAndIntegrityTests.cs)

**Disposable PostgreSQL gate, separately authorized.** Run the proposed `LotPolicyPublicationDatabaseTests` in `SmartParking.OperationService.Tests` against a fresh Operations database with the approved seed. Require executed cases for effective range transitions, independent-connection save/publish and publish/publish races, concurrent platform amendments, rollback, replay, historical reads and both real consumers in case 17. Record discovery and skips. Existing reader verification covers the availability dependency. Owner publication acceptance requires its own results.
