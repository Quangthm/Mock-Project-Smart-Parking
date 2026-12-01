# SPARK-272 availability decisions v0.5 — AV-D1 named motorcycle evidence

## 29 November 2026 | Architecture review outcome

**AV-E1 accepted. AV-D1 Case B, blocked on Facility evidence.** The lead accepted public CAR activation, both AV-B corrective slices, AV-C retrieval and its isolated PostgreSQL gate at the verification level in the complete [v0.4 baseline](SPARK-272-Architecture-Decisions-v0.4.md). AV-01 through AV-19 and the [SPARK-273 specific-slot CAR decisions](SPARK-273-Architecture-Decisions-v0.8.md) continue to apply. Installed MVP data, manual Postman, live chatbot and frontend acceptance remain outstanding.

Branch `feature/SPARK-272-driver-view-parking-information-and-availability`, HEAD and local `origin/feature/SPARK-272-driver-view-parking-information-and-availability` both `11c5882d9485c82e3175875acc643c34126ea140`. The branch already contains AV-E1. Initial index and worktree were clean.

## Owner evidence since AV-A

The AV-A comparison point is `6745319901b637eb938e06d3b58973c22748fb60`. The feature-branch diff from that point through HEAD contains no Facility production changes. Across locally available refs, commit `f2c4b2551aecfb02f97fcdae27d3cf6d6ed96c3b` introduced the candidate validator, reader and eligibility SQL; their path history shows no later amendment. The checked-in validator explicitly requires CAR. The reader requires a CAR publication and selects CAR compatibility. The older 3D layout reader sums configured motorcycle maxima and counts occupied primary-motorcycle rows. Neither the catalogue category nor the layout supplies disjoint stock or exhaustive named coverage. Whether any particular site actually has mixed stock remains open.

The named candidate route/type search also found no matching Facility implementation on locally recorded `origin/develop` (`c1343a489ae603ac9d886d8096c4027e1b20c800`), `origin/feat/SPARK-238-facility-structure-port` (`c55df13f5178c1cf8a405d593dc369fb7444d064`) or `origin/feat/SPARK-228-3D_Model_BE` (`9b058e0b45ce326c14b10cd5a64a6f7f99a0c06c`). The last contains `src/Services/FacilityService/SmartParking.FacilityService.Persistence/PostgresOperationalLayoutReader.cs`. The history and source findings describe this checkout and cached refs. Unpublished work, newer remote tips and deployment state were not verified. There is no newly identified motorcycle producer to activate.

Operations already forwards the filter category in its private HTTP client and can calculate from complete named evidence for either category. The public handler intentionally selects CAR candidate batches and maps each eligible ID as CAR. Today's open motorcycle results retain nullable capacity and independent price. Fresh published closure can yield known zero independently of inventory. Removing the CAR check alone would call a contract that rejects the request. Marking all returned rows motorcycle-compatible would also lose the distinction between a complete site and a partial registered list.

The [standalone Facility handoff](../handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md) identifies the exact source files, minimum private contract amendment, acceptance matrix, future Operations changes, interval product question and AV-E2 decisions. These are proposals. The checkpoint changed three documents only.

## Verification

The direct source-history checks and focused test commands were:

```powershell
git status --short --branch --untracked-files=all
git rev-parse HEAD '@{u}'
git diff --name-status 6745319901b637eb938e06d3b58973c22748fb60..HEAD -- src/Services/FacilityService
git log --all --format='%H %s' -- ':(glob)**/DiscoverySlotCandidateReader.cs' ':(glob)**/ReadDiscoverySlotCandidatesValidator.cs' ':(glob)**/SlotEligibilitySql.cs'
git grep -l -i -e 'slot-candidates:read' -e 'DiscoverySlotCandidate' origin/feat/SPARK-238-facility-structure-port origin/feat/SPARK-228-3D_Model_BE origin/develop -- src/Services/FacilityService
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo --filter "FullyQualifiedName~CategoryCompatibilityQuotaAndFixedBackupUseDistinctResourceIdentities|FullyQualifiedName~CategoryQuotaIgnoresOtherCategoriesButPhysicalResourceConflictStillApplies"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --nologo --filter "FullyQualifiedName~MotorcycleReturnsCatalogueAndPricingWithUnknownPooledCapacity|FullyQualifiedName~KeywordCombinesWithRadiusAndMotorcycleCategory"
git diff --check
git diff --cached --name-only
```

Both test projects built. The Operations domain selection passed 2, failed 0, skipped 0. It exercised distinct category-compatible resources, fixed backup, category quota and cross-category physical conflict. The public search HTTP test host with synthetic owners passed 2, failed 0, skipped 0. It exercised published motorcycle search with independent tariff and null availability, and filtered motorcycle search with a Vietnamese keyword. Build output included NuGet audit-connectivity and existing package advisory warnings (NU1900, NU1902, NU1903). The Facility endpoint's HTTP 400 motorcycle assertion was inspected in source. Its isolated PostgreSQL run belongs to the AV-E1 baseline. No new container, database execution, manual test or deployed producer check occurred during AV-D1.

The accepted AV-E1 baseline includes the corrected nine-case PostgreSQL gate and three extended cases. The MVP safeguard permits 2,048 rows per tenant/site per main fact family with a PostgreSQL sentinel at 2,049. Overflow makes only the affected site unknown. Guarded admission and settlement have independent predicates. Sparse measurements were six current SELECTs for each of 1, 10 and 100 sites, with whole-reader times of 126.3, 18.8 and 19.6 ms respectively. Loaded latency, peak memory and production deadline behavior remain unmeasured. AV-D1 required no performance or infrastructure changes.

## Next review and Git handoff

Ask Facility to establish the owner invariant for complete named motorcycle coverage and verify its category-bound candidate response. Keep motorcycle interval publication pending explicit interpretation of resource compatibility versus reservation permission. AV-D2 remains deferred until owners establish separately countable stock, membership, commitments, occupied units, overlap and release. Recommend a parallel **design review** for AV-E2 named CAR output. Eligible named CAR rows are already available internally. Complete model coverage requires agreed identity, projection scope, physical/eligibility evidence, freshness and uncertainty semantics.

Proposed staging inventory after review:

- Add `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`
- Add `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.5.md`
- Modify `ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md`

Suggested summary `docs(discovery): record named motorcycle evidence dependency [SPARK-272]`. The worktree handoff consists of the three documents above and an empty index.
