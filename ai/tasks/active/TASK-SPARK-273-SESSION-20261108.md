# Session Review — 2026-11-08

## December 4 MVP pass-reservation checkpoint

The approved continuation started on 3 December 2026 from the clean published feature tip `4a41a09716315a46d59d882c2345893a07935188`, after merge `288717a5a` of develop `e9b66203f`. DEMO-D01 connects the existing Operations pass activation records to reviewed reservation pricing and guarded admission. A matching settled active request and entitlement row must corroborate plate, tenant, site, CAR category, settlement, paid interval and frozen plan. The demo accepts site-wide monthly plans with both bands, no excluded zones and a single paid period covering the complete reservation. The purchaser and reserving Account may differ under M-09. Current Driver Account and vehicle authorization remain in admission.

Activation and admission serialize through the existing pass-vehicle transaction lock. Reservation admission takes the existing account, vehicle and site guards first, then the pass-vehicle lock before reading current paid entitlement. Activation takes the pass-vehicle lock before locking and reloading the pass request. The guarded commercial binding comparison detects changes in either direction. Missing matching entitlement evidence fails closed. A potentially applicable period or plan outside DEMO-D01 requires new review with a supported space or time.

Payment retains authoritative booked, covered and deposit amounts under the same signed QuoteId flow. D06a commits named-slot confirmation without an unpaid deadline. The existing outbox order command and zero receipt link support delayed delivery and preserve cancellation. Driver review displays the pass deduction and amount payable. Committed reservation detail supplies the slot and receipt linkage, and zero confirmation bypasses payable checkout.

M-05, M-07 and A-01 remain applicable to a future voluntary pass cancellation path. The current Driver API has list, prepare and status routes. Source inspection found no voluntary cancellation of an active pass. Existing checkout-only seed entitlements lack a matching frozen purchase request. Demo acceptance requires an activated Driver purchase on the supported plan, an effective tariff, an eligible available bay, and the existing signed services and reservation broker/outbox topology. Confirm the slot before financial linkage, then inspect its genuine zero-value record in Booking History. Check an ordinary positive booking separately. No installed services, databases, provider transactions, seeds or environment were changed.

### Focused Operations verification

`dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1 --filter 'FullyQualifiedName~ReservationSubscriptionEligibilityTests|FullyQualifiedName~PlateQuoteReviewTests|FullyQualifiedName~RecordPassSubscriptionPaymentHandlerTests|FullyQualifiedName~FinancialAppealsAndCutoffTests|FullyQualifiedName~CheckoutRealtimeTests|FullyQualifiedName~ReservationAdmissionBranchTests|FullyQualifiedName~CoverageActivationOrWithdrawalBeforeAdmissionRequiresNewReview|FullyQualifiedName~ZeroAdmissionAndFinancialLinkHaveIndependentAtomicEffects|FullyQualifiedName~ZeroDispositionUsesTheSameObligationInEitherArrivalOrder|FullyQualifiedName~RollbackAndConcurrentQuoteUseCommitOneHoldAndOneOutboxTrigger' --logger 'console;verbosity=normal'` ran outside the sandbox and refused any configured Operations database fixture. It reported 56 cases, with 52 executed, 50 passed, two registration-fixture failures and four PostgreSQL skips. The registration test omitted the connection-string shape required by normal Quartz service registration. Its test-only configuration now uses the existing unused local placeholder pattern and asserts zero-receipt and appeal-refund registrations.

Controlled passing cases include entitlement scope and whole-period boundary checks, signed quote review with a settled pass belonging to a different purchasing Account, activation, admission branch guards, paid departure replay, outstanding refund retry and checkout cutoff/preparation replay. The named-slot commit with real local entitlement evidence, coverage changes in both directions at admission, zero-receipt/cancellation ordering and the positive hold/outbox race remain gated by the disposable Operations PostgreSQL fixture. Payment's delayed zero order and genuine receipt commit remain separately gated by its disposable PostgreSQL fixture. See the [SPARK-272 integration checkpoint](TASK-SPARK-272-SESSION-20261202.md#final-mvp-integration-checkpoint--3-december-2026) for the other controlled commands and counts.

`dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1 --filter 'FullyQualifiedName~ReservationMessaging_RegistersRequiredConsumersAndOptionalLayoutRelay' --logger 'console;verbosity=normal'` rebuilt the final affected projects and passed both registration cases. The focused Operations evidence is 52 distinct passing cases plus four skipped PostgreSQL cases. The earlier two fixture failures remain recorded above.

**3 December 2026 · SPARK-272 configuration cutover.** Discovery and reservation run with the normal application services. Configure the existing Operations signing key, its matching Facility/Payment public key, User JWT/JWKS trust and the three restricted reservation broker identities. Bind the durable audit queues before starting the services. The Development Compose network uses the explicit local HTTP transport settings. Use HTTPS outside Development.

## 1. Session Information
- **Session ID:** TASK-SPARK-273-SESSION-20261108
- **Date:** 8–9 November 2026 (Asia/Saigon)
- **Agent:** Main Agent
- **Branch:** feature/SPARK-273-driver-book-parking-ahead-of-arrival
- **Related Task:** SPARK-273 / reservation first slice
- **Status:** In Progress — first slice committed; build success reported by user; tests explicitly deferred. Next phase is booking through confirmed reservation, with producer implementations retained by teammates and finalization design decisions pending.

## 2. Objectives
- [ ] Implement the attached first-slice reservation decisions D1–D4c, including automatic recovery, cancellation and financial reconciliation.
- [ ] Direct MediatR workflows, aggregate repositories and IUnitOfWork throughout the affected path; remove redundant forwarding services/stores.
- [ ] Consolidate affected schema in the original owning script only, replacing removed database guarantees in C# and disclosing bypasses.
- [ ] Reconcile canonical requirements, API/dependency contracts, tests and deployment guidance.
- [ ] Capture fresh verification; do not reuse vehicle-registration or pinned-handoff results.

## 3. Work Completed
- Read router, explicit user instructions, canonical coding guide, previous active vehicle session, architecture reference/guardrails and session protocol.
- User explicitly selected implementation of the attached reservation first slice after the branch/session mismatch was surfaced.
- Inspected Operations host, entities/mapping, repository/UoW interfaces, gate handlers, structure store, UserService outbox precedent and authorization retry policy.
- Existing Operations has no Driver JWT authentication or reservation admission Saga. Legacy gate handlers call a workflow-owning store. The structure store relies on database triggers for its site guard.
- Removed the separate commercial quote-acceptance round trip from the reservation preparation path; accepted terms are retained in the durable booking snapshot and the real Payment order is provisioned only after the hold is committed. This keeps the workflow aligned with the approved short creation flow and event-driven confirmation design.

## 4. Technical Decisions
- User's current schema/architecture instructions supersede the handoff's proposed overlays, trigger retention and additive-upgrade mechanism. No new database trigger/function or noncircular ALTER is authorized.
- Attached D1–D4c product decisions are implementation requirements; proposed routes, storage and integration details are not automatically approved architecture.
- Preserve the strict pre-T commit requirement. A pre-commit C# check or the existing BEFORE-row confirmation trigger does not prove it.
- Continue independent requirements/contract work while unresolved implementation directions are reviewed.

## 5. Files Changed
| File | Change | Reason |
|---|---|---|
| This session | Added | Dedicated reservation provenance; preserve existing vehicle session |

## 6. Issues and Blockers
- **OPEN dependency approval:** Operations needs JWT bearer, narrow AutoMapper and MassTransit PostgreSQL/RabbitMQ dependencies. Ask to reuse UserService versions; no package mutation until approved.
- **OPEN cutoff evidence:** strict commit-before-T cannot be inferred from a row-write timestamp. Confirmation must remain gated until a reviewed mechanism proves the boundary; changing to state-write time requires an explicit product amendment.
- **OPEN integration:** inspect/publish exact current-access, scoped resource, quote/coverage, financial outcome and gate evidence contracts; remote reads alone do not prove atomic acceptance against competing owners.
- **OPEN rollout:** CREATE IF NOT EXISTS does not upgrade existing tables or remove deployed triggers. Existing-volume transition requires separate owner review. Do not reset or auto-migrate databases.

## 7. Validation Results
- Build/tests: NOT RUN for this task yet.
- Git and source inspection only; all implementation/live acceptance remains [UNVERIFIED].

## 8. Git Status
- **Entry HEAD:** 7c47755d83cbe4eea2d2e887a2abc49e6decd203.
- **Entry working tree:** modified ai/AGENTS.md and ai/tasks/active/TASK-SPARK-243-SESSION-20261107.md; untracked ai/context/user-coding-instructions.md. Preserve all three.
- Latest commit already present: fix(user-service): make SPARK-373 media upgrade backward-compatible.
- No staging, commit, push, branch switch, application/container startup or database mutation authorized/performed.

## 9. Handoff / Next Steps
- [ ] Record answers to the package/cutoff questions before dependent implementation.
- [ ] Publish dated product decision and reconcile superseded reservation guidance.
- [ ] Publish reviewable API/dependency contracts and identify unresolved cross-owner atomicity decisions.
- [ ] Implement and verify each available checkpoint; distinguish scaffolding, handler-only, PostgreSQL and live evidence.

## 10. Context for Next Session
- Source: C:/Users/qtang/StudyMaterials/OJT/Project/SmartParkingTempDoc/AISession/11_6/SmartPark_Reservation_First_Slice_Decisions_2026-11-05 (2).md.
- Enter via ai/AGENTS.md and ai/context/user-coding-instructions.md.
- The source reviewed 3d3def7; current HEAD differs. UserService now publishes JWKS and has vehicle binding resolution; do not repeat the old missing-JWKS assertion.
- Approved auth ADR §9: three evaluations, new attempt IDs, 5-second reply timeout, 10/30-second waits, 90-second original deadline; unknown business effects are not failed effects.

## Continuation checkpoint — 9 November

User explicitly approved package additions, R-ARCH-01 shared consumer JWT component and listed cache/error settings, and R-ARCH-02 shared message contracts/UserService decisions/Operations retries/restricted broker trust. User chose to publish quote/coverage producer contracts for teammate integration. D4c remains unchanged; confirmation must remain gated pending commit-evidence design.

Latest user instruction: database-backed task policies and a separate idempotent defaults seed are preferred; full policy catalogue is owned by a teammate. Existing operational_policies lacks global scope/history/horizon/buffer/F. Asked before extending its shape; answer pending. This is an explicit task-scoped seed exception, not permission for schema overlays or applying SQL.

Implemented so far (not yet fully compiled): pure interval/deadline/refund-right rules; shared asynchronous JWKS cache and bearer registration; versioned Account-current DTOs; Operations durable request aggregate/direct MediatR handlers/repository/retry worker/Bus Outbox; UserService current-Account decision handler/repositories/consumer/reply; fresh request/decision/outbox CREATE declarations in original scripts; own receipt controller, actor adapter, built-in exception handler. Operations admission is opt-in and an Allowed receipt currently closes FAILED_DEPENDENCY/RESERVATION_FINALIZATION_NOT_READY with zero booking/claim/payment effect. Wiring/configuration, tests, policy persistence and legacy gate/structure refactor remain unfinished.

Verification: two restricted focused test starts returned no usable results (SDK --info showed Windows Service Control Manager access denied). One normal-access --no-restore run reached compilation but failed due stale/missing local FluentValidation/MediatR references. Solution restore subsequently passed (28 projects at that point). No tests passed yet. Further checks should be one current compile plus focused offline tests; PostgreSQL/broker/live verification goes to user deployment instructions. No container/app/database started. Do not reuse earlier vehicle test results.

Preserve initial user changes. New requirement edits propagated D1–D4c to reservation SRS/business rules/overview/use cases/transitions/policy catalogue. A transient Windows default-encoding issue in three markdown files was repaired using original Unicode characters; verify no mojibake remains. API design/architecture proposal still need status updates for approvals and implemented gated paths; links/indexes/acceptance/deployment checklist remain to finish.

## Current continuation checkpoint — 9 November (supersedes earlier pending statuses)

- Approved: reservation-only platform/site policy extension and separate default seed; late tolerance requires an explicit site choice. Policies and immutable effective snapshots have Domain types. `OperationalPolicyRow` moved from Persistence into Domain; repository retains JSON/EF conversion only. No full policy-management APIs.
- User clarified audit is owned by another service and approved versioned durable events plus fail-closed Gate behavior. Removed new IAuditLogRepository/AuditLogRepository/AuditLogRow, EF audit mapping and original Operations script's audit_logs declaration. Added OperationsGateAuditV1 shared contract, Application publisher port, Infrastructure scoped MassTransit publisher and explicit unconfigured 503 publisher. All four Gate write handlers capture events before UoW save/commit; departure replay does not publish again. Audit consumer/retention is delegated. No deployed audit rows were removed.
- `Messaging:AuditEnabled` is independently mapped from SMARTPARK_OPERATION_AUDIT_ENABLED; it does not require enabling Driver admission. The same Operations bus/outbox is used, with conditional authorization consumer/worker. Restricted broker credentials now reject whitespace. Queue binding must precede outbox relay; durable exchange without a binding is not delivery evidence.
- Explained src/Shared as previously approved JWT component + wire DTO projects, not a shared database/Domain/service. Explained account_access_decisions as approved R-ARCH-02 durable per-attempt authorization replay, not reservation/audit ownership or an ongoing access grant. No purge design implemented.
- Removed production workflow stores/forwarding service. Gate and structure workflows now live in MediatR handlers; data reads/writes use repositories/UoW; state transitions use Domain methods. All supported commitment mutations take the site guard before reads. UoW enforces held/inactive/scope/history guards and concurrency versions. Removed Operations trigger/function declarations and destructive tombstone DROP from original schema. Direct SQL/bulk/DbContext/cascade bypasses remain disclosed. No additional schema overlay.
- Tests rewritten to dispatch current Gate handlers through DI, cover guard/read/save order, rejected entry, event failure and replay; structure HTTP tests now fake repository/guard/UoW boundaries instead of workflow stores. PostgreSQL fixtures dispatch actual handlers. Test-specific ALTER/function failure injection was removed; failed Domain projection verifies transaction rollback instead.
- Added current deployment instructions at docs/04-testing/reports/SPARK-273-deployment-checklist.md and product-only acceptance scenarios. Current admission still deliberately ends timely Allowed as FAILED_DEPENDENCY / RESERVATION_FINALIZATION_NOT_READY. Verified vehicle/Facility acceptance, commercial producers, full cancellation/allocation/refund orchestration and D4c commit proof are incomplete/gated. Policy snapshot columns are not proof of a live acceptance writer.

### Verification at this checkpoint

The requested current solution build did NOT execute: automatic approval review failed due usage limit (not an unsafe-action finding). Do not bypass/retry this escalation without resolution/user guidance. No current build or tests have passed. User-run compile/focused tests and deployment database/broker scenarios are documented. Earlier restore/build attempts are historical only.

Static checks: PowerShell parser reported no errors in setup.ps1 and scripts/run-schema-service.ps1; git diff --check passed after correcting duplicated CR line endings. Source search found no remaining production/test references to removed stores or audit repository. No Operations CREATE FUNCTION/TRIGGER, ALTER or DROP remains in its original schema. Further final static checks should be recorded below.

Git at continuation includes externally staged additions, including prior task files. Preserve the index and worktree; the agent did not stage, unstage, commit, push or switch branches. No service/container/database was started or mutated.

### Latest authorization correction — user confirmed 9 November

User selected exactly one evaluation per workflow, replay its result. This supersedes the earlier per-attempt implementation for this reservation slice. Changed AccountAccessDecision and original User schema to unique WorkflowId, removed persisted AttemptId/AttemptNumber, changed repository advisory guard/find to WorkflowId, fingerprint to logical actor/operation/admission/overall-deadline fields. Handler reads access only when no persisted workflow result exists; retains a completed result even if that delivery timed out. Later timely deliveries replay original DecisionId/DecidedAt/Allowed with current envelope attempt fields. UserService reply MessageId now uses AttemptId so Operations inbox does not discard a new reply envelope carrying the same business decision. Operations accepts original decision time from admission onward while still fencing current attempt and deadline. Global ADR documents this explicit reservation exception; no global behavior changed silently.

New AccountCurrentWorkflowTests cover Allow/Deny replay after authority changes, changed-workflow actor rejection, expired delivery and retaining a completed evaluation after delivery timeout. Admission tests cover old-envelope rejection and current-envelope original-decision acceptance. Not executed: current build approval failure still unresolved. The guarantee is one durable logical result; a crash/rollback before first commit may repeat the physical read. Deployment checklist adds workflow lock/uniqueness races and lost-ack replay checks.

Final static checks for this continuation: git diff --check passed; changed project/solution XML parsed (9 files); changed text scan found no replacement-character/mojibake markers; new reservation/shared document relative links resolved. Source scan confirms the User decision entity/repository no longer stores or keys by AttemptId, while response envelopes retain AttemptId intentionally. Operations original schema contains no audit_logs declaration, CREATE FUNCTION/TRIGGER, ALTER TABLE or DROP. These checks do not establish C# compilation or runtime correctness; deployment instructions remain the current verification handoff.

## Deployment/shared-code and frontend readiness clarification — 9 November

User asked whether shared projects undermine microservices, whether Facility already has equivalent code, and whether a Driver can book through frontend/Postman now. Read current Facility composition/adapters, project references, Dockerfile/Compose and Driver booking/payment/history sources. Facility in this checkout uses HTTP identity/scope adapters (including /api/auth/me), not the shared JWT/JWKS middleware; teammate branches/deployments remain uninspected. Shared project references are source/build dependencies; per-service publish images contain their own assemblies and do not require Shared at runtime. Separate source checkout without referenced code will not build; independently versioned packages or schema contracts are future options, not silently implemented changes.

Confirmed source still deliberately gates Allowed admission; no real confirmed booking is currently possible through either client. Current frontend loads vehicles but uses local lot/booking sources and does not submit/poll new admission endpoints; payment screen waits for a real order. Created docs/05-project-management/handoffs/2026-11-09-reservation-frontend-handoff.md with priorities, backend prerequisites and frontend acceptance backlog; linked handoff index and expanded Shared README. No frontend/backend source/config changes made this turn, no builds/services/databases started. Preserved observed unrelated deletion docs/04-testing/postman/login-demo-guide.md and all existing staged/worktree changes.

## Service independence and first-slice commit checkpoint — 9 November

User explicitly requests deleting src/Shared, placing reservation necessities inside Operations and stopping at a Git summary/description before implementing the remaining workflow. This supersedes the shared-project portions of R-ARCH-01/02; approved authentication behavior, once-per-workflow result, broker trust and durable audit remain unchanged.

Preflight: current HEAD is 1ad2f929812a3f7629442d2500e24e14b4563614 (external merge since earlier checkpoint). Preserve staged/worktree changes. Deletion is explicitly authorized for C:/Github/smart-parking-system/src/Shared only, after copying JWT implementation into Operations Infrastructure, message types into Operations Application and independent authorization DTOs into UserService Application. Preserve wire namespaces/type names for MassTransit compatibility; the common namespace is no longer shared source or assembly. No inter-service project reference is introduced. The test harness references both services and uses an explicit assembly alias where necessary. JWT bearer 10.0.12 moves to Operations Infrastructure; no new package/version introduced.

Service-local relocation completed in the working tree: removed src/Shared, shared solution/project references and Docker shared-source copy. Docker now restores/publishes only selected service source. Added ServiceLocalAccountAccessContractTests for independent assembly wire identity/property shape/JSON round-trip; updated User test assembly alias and existing auth test reference. No frontend edits or remaining-workflow implementation. User happy path and unresolved post-payment/cash/zero-price/terms questions are recorded in the frontend handoff for the next phase, after user commit.

Fresh static validation: all 27 production ProjectReferences across four services resolve within their own service directory; solution project targets and edited project XML resolve; independent Account-current source definitions match; no Shared project/path references remain in source/tests/Docker/solution; local handoff links resolve; git diff --check passes; no FE diff. These are not build/runtime results. Current C# tests, service publish and PostgreSQL/broker behavior remain unverified; follow the deployment checklist, including the new contract test. No build escalation was retried after the earlier approval-system failure.

Stopped at requested commit-summary boundary. Agent did not stage/unstage/commit/push. Existing index still has old Shared additions (AD entries), so user must stage the current deletions/moves as part of the reviewed commit rather than committing the stale index. Preserve unrelated changes. Next phase begins only when the user resumes after committing.

## Local setup documentation — 9 November

User requested documenting the reservation environment settings for teammates. Added LOCAL-SETUP.md section 5.6 in the guide's existing Vietnamese language: root .env/manual key merge; each flag and credential; isolated personal-development broker credential reuse with literal values (no loader interpolation); shared/deployed service permissions; UserService whole-bus credential/relay implications; authorization queues and separately provisioned Gate audit topology; host/user-secrets/Docker reload commands; schema prerequisites; expected admission-only responses and unverified finalization limits. Updated section 5.5's outdated blanket statement to identify Operations-local JWT implementation without implying Facility/Payment coverage.

Documentation only; no .env secrets read or changed, no runtime/config/source/schema modifications, no service/container starts or database writes, no staging/commit. Current build/runtime verification remains UNVERIFIED; user-run deployment checklist is linked. Reviewed commands and keys against current runner/setup/Compose and messaging registrations. Documentation whitespace/link checks are recorded in the turn outcome; no C# tests needed for this documentation change.

## Booking-through-confirmation phase — user resumed 9 November

User reports a successful build and explicitly defers test execution until the reservation workflow can be tested through frontend/Postman. This supersedes the prior build-pending status for the first slice only; no command/output was supplied, and the agent does not claim to have run it. Test/runtime behavior remains unverified, now intentionally deferred. Observed HEAD is 0a2383bdfedf34058c4a2bae99c1ae9087162da0 (`feat(reservation): add gated admission foundation [SPARK-273]`). Initial dirty files are ai/AGENTS.md, the SPARK-243 session and untracked ai/context/user-coding-instructions.md; preserve them.

User resumed implementation and answered scope questions: next deliverable is **booking through confirmed reservation**; **producers remain with teammates**. This is not authorization to implement Payment/Facility/coverage producer APIs or change the earlier no-frontend-edit instruction. Full post-confirmation lifecycle remains subsequent work. Required hold expiry, late-money handling and reconciliation cannot be omitted from a safe booking/payment path; owner boundaries and completion gates must be explicit.

Reviewed current Payment pricing/order/status/webhook and success event, existing User vehicle-binding lookup, Operations request/Domain/UoW and policy catalogue/seed. Existing generic Payment order handler uses a fixed 15-minute expiry and client-requested amount; its event lacks accepted terms version. It is not the published reservation producer contract. Do not wire it as a substitute or use demo-pay as payment evidence. Missing owner implementations and unresolved D4c proof remain material dependencies.

Prepared a concrete continuation review in reservation-first-slice-implementation-proposal.md: owner integration prerequisites, proposed browser/Payment responsibilities, phase scope, and the limits of post-commit observation versus full lost-ack recovery. No runtime/schema/frontend changes or tests started. User's repeated constraints remain: direct MediatR/repositories/UoW, Domain entities, database policy revisions plus separate seed, durable audit events with consumption elsewhere, original schemas only, no shared source project.

PostgreSQL 16 source confirms commit timestamp recording precedes WAL flush and transaction-status marking; commit metadata alone is not proof of durable completion before T. Asked the user to resolve that specific boundary, provide delivered owner contracts or approve consumer implementation against the proposed interfaces, and approve receipt-based post-payment progression/own booking routes. These answers are pending; no dependent architecture silently implemented. Documentation diff whitespace check and proposal relative-link check pass. Runtime/test execution remains deferred at the user's request.

## Approved cutoff/binding amendments and implementation in progress — 9 November

User approved PostgreSQL-recorded commit timestamp strictly before T, with durable commit/evidence verified before exposing confirmation. This replaces the earlier durable-flush-before-T interpretation. User approved owner-contract recommendations but producer implementations remain with teammates. Form must display calculated amount as slot/time changes before payment-method submission; backend independently calculates/validates it. Frontend remains handoff-only. Vehicle binding is evaluated once per workflow and persisted; concurrent changes may compromise the accepted state, explicitly acknowledged by the user. Crash before first persisted result may repeat the physical lookup, as with Account-current. User then corrected identity: use canonical PLATE for conflict checks, including unregistered guests; vehicle ID remains registration reference. Explicitly approved extending UserService binding response with canonicalPlate.

Found stale src/Shared and two audit repository files in committed baseline (old staged additions had survived). Removed those remnants under existing authorization, without staging. Added Domain reviewed terms and reservation booking/candidate fields, Application owner ports and review/preview/progress/read handlers, original Operations schema fields/table, repository commit-metadata reader, API routes, worker progression and event publisher. Operations database Compose command now sets track_commit_timestamp=on; no container restarted. Candidate uses synchronous_commit=on and full transaction identity plus cluster ID; later transaction checks committed status and stored timestamp before exposing CONFIRMED. Missing metadata retains CONFIRMATION_PENDING/claim, not a guessed outcome. Candidate included in structure commitments. Booking facts use durable outbox, not an audit repository.

Implemented User lookup canonicalPlate extension, Operations typed HTTP lookup and once-per-workflow binding checkpoint. Gate writes take plate then site guards; active physical plate check is cross-site. Booking repository checks cross-site plate intervals/occupancy. Terms/pricing are immutable accepted snapshots, policies remain database-backed with existing separate seed. Added price-preview/terms and own-booking routes; default commercial/Facility/capacity implementations remain explicit unavailable, so live booking remains disabled. **Work in progress:** capacity/protection/quota acceptance still needs its real implementation (not a teammate Payment producer); late/additional-collection notifications/reconciliation need completion; updated API/owner/frontend/deployment handoffs and static checks still to finish. Do not describe this as finished or runtime-tested.

Build attempt: `dotnet build src/Services/OperationService/SmartParking.OperationService.API/SmartParking.OperationService.API.csproj --no-restore --nologo` returned exit 1 with "Build FAILED", zero warnings/errors and no compiler diagnostics. No test execution. Do not reuse the user's earlier first-slice build as proof of these edits. No app/DB/broker started; no secrets read; no staging/commit.

### Latest walk-in/scan decisions and pending questions

User explicitly permits walk-in entry despite a future reservation for the same plate; handle conflict when due. If physical check-in is before T and scan finds the car on another slot, request reallocation, release the unused original protected slot/claim and recover affected future reservations within allocation lead time. If it parks in the intended slot, standard reservation plus early-use pricing applies. Preserve actual occupancy; no forced displacement. Post-T different-slot parking should trigger reallocation plus a wrong-parking fee per user's proposal; amount/configuration/exceptions are not yet specified. Do not infer malicious intent from timing. New post-confirmation behavior expands the discussion beyond the selected booking-through-confirmation phase; keep exact implementation scope clear.

Asked two unresolved financial questions: (1) 4 booked hours at 1,000/hour, 2,000 deposit, one early + one booked hour used: is checkout 3,000 (unpaid booked balance + early use) or 1,000 (waive unpaid booked balance)? (2) wrong-parking fee amount/configuration authority, exceptions for unusable assigned slot/authorized change, and exact-T branch. Await answers before implementing amounts/waivers/penalties. User repeated these decisions during continuation; preserve them rather than reopening allow-walk-in or plate identity.

## Latest answers and durable Facility direction — 9 November

The financial questions above are answered: checkout is **3,000 VND**, full booked price remains due. Wrong-parking is a separate session fee, Admin default/bounds with lot-scoped Owner override; waive if assigned slot unusable or Operator/system authorized relocation. Exact T arrival is on time, enabled late tolerance retains minimum 15 minutes (existing 15–30 range). Numeric fee/formula remains unspecified; no fee seed is authorized. User explicitly kept **booking through confirmation** in this phase; scan/reallocation/checkout go in next-phase handoff. Repeated older example wording does not revoke these explicit answers.

Added dated confirmation/arrival decision, detailed current Payment producer findings, refreshed frontend/API/local-setup/deployment handoffs. Price form/review instructions, canonical plate lookup and recorded commit cutoff now distinguish target/source/runtime. Current source still unavailable for real booking; retain task in active. Fixed draft order UNKNOWN versus fenced CLOSED_NO_ORDER, collection identity contradictions/order stability, own-list CreatedAt cursor, effective policy disclosure, shared reservation repository DI instance, disabled messaging DI fallbacks and Gate test lock-order assertion. No tests/build rerun; no frontend changes.

R-ARCH-05 initially proposed a complete local Facility resource projection. User instead directed inspecting/reusing Facility's durable slot-management path for Operations dependencies. Inspected RemoveSlot handler, StructureUnitOfWork, PostgresParkingStructureRepository, StructureSynchronizationService/store/worker: durable preparing token precedes remote hold; ready outcome commits with local change; fenced recovery distinguishes abort from committed replay; worker and foreground recover. This is the approved pattern to reuse, **not permission to copy legacy workflow services/stores or 24-hour retry cadence**. Full mirrored catalogue is NOT approved. New reverse protocol must provide complete token-bound resource facts, immutable replay, exact-token completion/abort tombstones, no network inside Operations transaction/site guard, and no circular waiting with Facility's existing reverse calls. See 2026-11-09-reservation-facility-durable-dependency.md.

User explicitly approved **dedicated Operations credential restricted to new Facility handshake endpoints**. Do not reuse Services:Key or infer vehicle-lookup exception. Producer implementation remains with teammate; exact transport endpoint/header details not yet delivered. Operations-side durable state/repository/MediatR continuation is being implemented; missing producer must fail closed. No full resource projection table, new business defaults, audit repository or SQL overlay.

Static evidence so far: git diff --check passed; six revised handoff/API documents had no missing relative file links; 22 production project XML files parsed. One broad source scan included a nonexistent root Dockerfile and must not be counted as a clean scan; actual backend Dockerfile is docker/Dockerfile.backend. No compiler/runtime proof. Existing dirty router, SPARK-243 session and user instruction file preserved; no staging/commit/push.

## Durable Facility implementation checkpoint — 10 November

Added Domain ReservationFacilityDependency with PREPARING/HELD/READY/ABORTING/COMPLETED, immutable workflow/purpose/scope/fingerprint, per-workflow resource evidence, ready outcome, resolution, version and due time. Repository uses existing ReservationDbContext/UoW; MediatR handlers perform remote acquire/complete/abort outside transactions, then lock/reload/fence replies. Dedicated independent worker keeps cleanup alive after receipt completion and reschedules failures. Original Operations script gains only the final idempotent dependency table/index; no new seed/default, full mirror, audit repository or overlay. Missing Facility producer remains unavailable. Dedicated credential approved but exact remote endpoints/header not delivered; no secrets or permissive transport invented.

Integrated creation of admission/confirmation dependency intents into BookingProgressHandler. HELD facts replace the unsafe Facility read under the site guard; local hold/candidate and READY outcome commit together. Terminal rejected/expired receipt fences unused dependencies. Vehicle binding lookup moved outside SQL transaction with workflow-specific session advisory guard (separate from plate/site entitlement guards). Same workflow remains serialized through its checkpoints. Changed quote validation to reject inconsistent FULL/PERCENTAGE deposits; FIXED may exceed booked charge. Explicit request-backed SQL currency non-null check. Fixed retained-work starvation with a fresh-scope retry checkpoint and balanced scalar connection opens/closes.

Added ReservationFacilityDependencyTests (NOT RUN) for abort vs delayed acquire, immutable replay/deadline, committed outcome recovery. Existing commit-evidence and Gate tests also remain NOT RUN. No build retry, no runtime/DB/broker start, no frontend changes, staging or commit. Latest static diff check passed before final documentation checkpoint; recheck after edits. Active session stays active.

**Remaining own implementation, do not mislabel as only producer blockers:** complete capacity/quota/protection/backup and Account restriction enforcement; retire expired holds coherently before strengthening global plate SQL exclusion; move commercial acceptance/order/collection/reconciliation calls out of guarded transactions with durable effect intent/cleanup; independent financial reconciliation/notifications after terminal receipts; bounded unknown-outcome scheduling and current integration/compile evidence. Current acceptance can otherwise leak a remotely accepted commercial effect if local deadline/capacity rejects, and terminal receipts miss later collections. Default unavailable adapters prevent live progression; never replace them with success to claim readiness. Producer handoff and Facility handoff list required owner contracts. Full workflow remains unfinished.

Final static checkpoint: git diff --check clean; no frontend diff; five current handoff/decision/checklist documents have no missing relative file targets. Corrected source scan (actual docker/Dockerfile.backend) found no src/Shared path, removed audit-repository reference, or Operations CREATE FUNCTION/TRIGGER, ALTER TABLE or DROP TABLE. Git reports 67 changed/untracked paths including preserved pre-existing user work; this is not a count of solely agent edits. Static checks do not validate compilation or runtime; no new build/test pass claimed.

## Approved cutoff replacement — 10 November, latest

User explicitly approved final backend eligibility checkpoint time and requested replacing the prior implementation/docs, then a remaining-task checklist. This supersedes every historical recorded-commit/strict-commit-before-T statement above. Capture one database clock_timestamp after required guards/current booking/Facility facts; time-sensitive confirmation checks use that value, strictly <T. Persist CONFIRMED, confirmation_evaluated_at/confirmed_at (same decision time), effect ID, receipt, Facility READY and outbox in one transaction. Durable commit before visibility remains; no deadline recheck at commit. Lost acknowledgement recovers committed identity; rollback requires a fresh evaluation.

Removed candidate state, transaction/cluster evidence fields, metadata readers and Compose track_commit_timestamp command/comment. Kept SET LOCAL synchronous_commit=on. Domain ConfirmAtEvaluation replaces StageConfirmation/VerifyConfirmation; UoW enforces checkpoint/effect/first-confirmation consistency and immutability. Original Operations schema declares final timestamp/checks directly; no overlay/ALTER/migration. Capacity port now receives evaluatedAt explicitly; its missing implementation must not use another clock. Removed candidate-specific structure/plate branches. Replaced ReservationCommitEvidenceTests with ReservationEvaluationCheckpointTests; tests NOT RUN.

Updated canonical reservation requirements/SRS/state transitions/scenarios, API, architecture, local setup, producer/Facility/frontend handoffs and deployment checklist. New current decision: docs/05-project-management/decision-log/2026-11-10-reservation-evaluation-checkpoint.md. New owned completion checklist: docs/05-project-management/handoffs/2026-11-10-reservation-completion-checklist.md. Historical dated decisions explicitly point to the superseding rule. Monthly/yearly strict commit rules are outside this amendment and unchanged.

Verification: diff whitespace check passes (Git emits only normal LF/CRLF conversion notices); source/tests/original SQL/Compose scan has no old candidate state, commit-proof methods or metadata lookup/settings. Current new document links resolve; broader changed-doc check found two pre-existing missing README targets (OWNER_ONBOARDING_BE_HANDOFF.md and 2026-10-16-fe-v2.1-recovery.md), not introduced by this change. No fresh build/test result, no DB/runtime start, no frontend edit, no staging/commit. User's test deferral remains in force. Existing volumes/candidate rows, if any, need deployment inventory/reconciliation; no conversion/reset was attempted. Full reservation remains active/gated for the remaining tasks; this checkpoint replaces the cutoff implementation only.


## Commit 1 review and validation handoff — 11 November

Branch feature/SPARK-273-driver-book-parking-ahead-of-arrival, base fff33f8f after develop merge. Commit 1 draft covers Facility acquire/complete/abort with dedicated Operations JWT, guarded CAR availability/quota/plate and cancellation-history checks, transactional hold/availability/confirmation/Facility-applied facts, and Facility/Operations error and request logging. Selected-slot exclusivity, authoritative operational_capacity_configs, and explicit legacy cancellation reconciliation were approved. Facility Gate writes use repository/UoW, with structure edit/synchronization workflows in Application handlers. The index already contained restored draft paths. The agent did not stage or commit.

Reviewed current Payment producer source after the merge. A teammate can work from the published producer handoff. Operations still registers UnavailableReservationCommercialOwner. Price preview and terms fail closed before booking creation. Even with reviewed terms, quote/coverage acceptance precedes AttachBooking. A paid hold/order is therefore not waiting for a provider callback on this checkout. Real confirmation requires Payment delivery plus Operations Commit 2 wiring and durable commercial effect/reconciliation work. Keep SPARK-273 active. Validation deferred to the user's isolated environment. See the deployment checklist for current-branch versus post-integration observations.

Static validation on 11 November: git diff HEAD --check passed. Setup and host runner PowerShell syntax and the Facility Infrastructure project XML parsed. Reservation handoff, Facility API and deployment-checklist relative file targets resolved. No Payment or frontend source diff. Build, tests and live PostgreSQL/RabbitMQ behavior remain UNVERIFIED. Review the restored index alongside the working tree before committing, including new untracked files.

Local setup follow-up: documented a Windows PowerShell OpenSSL fallback and manual PEM copy for host runner, Docker and Visual Studio. Verified an ephemeral 3072-bit OpenSSL pair imports through the service's .NET RSA PEM API and has matching public parameters. No local user keys or settings changed.

## Session Review — 2026-11-11 (documentation alignment; implementation outstanding)

**Repository reference reviewed:** `feature/SPARK-273-driver-book-parking-ahead-of-arrival` at `8adf317304988098c51a948faad28a940b21667b`. **No GitHub/Jira writes, implementation, build, tests or deployment performed by this documentation update.**

**User-approved architecture direction:** [11 November decision](../../../docs/05-project-management/decision-log/2026-11-11-reservation-event-driven-confirmation.md) and [cross-team handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-11-SPARK-273-implementation-alignment.md).

1. Successful creation request terminates after the durable Operations `PENDING_PAYMENT` hold/claim/outbox; actual reservation remains pending until a separate Payment-collection consumer confirms. Preserve existing authorization and vehicle-binding workflow. Propose versioned request result token `HOLD_CREATED`; client compatibility still requires agreement.
2. Retain versioned, immutable reviewed pricing/coverage terms. Merge commercial acceptance with one idempotent post-hold `EnsureOrder`, outside guarded Operations transaction. Payment owns tariff/deposit calculation and provider verification; Operations owns H, capacity and confirmation. Owner endpoint/wire names and quote storage remain contract details to agree.
3. Payment publishes each verified collection through a transactional outbox; Operations consumes with inbox deduplication and guarded confirmation. Replace continuous pending-payment polling with targeted recovery after missing/late/additional/unknown events and after terminal receipt.
4. For live protected claims, eventual aggregate-only confirmation is allowed **only after** Facility/Operations/Gate writer serialization and timely invalidation are proved. Until then, retain the existing Facility confirmation dependency and capacity checks. Expired/invalidated holds require fresh guarded pre-T claim reacquisition or Payment reconciliation; T cutoff remains the November 10 single DB evaluation timestamp.
5. Pending release gates: Payment reservation producers and machine authorization; Facility fast-path proof; Operations order stages and event consumer; frontend integration; actual build, deployment and cross-service tests. Current commercial adapter still fails closed. Do not mark ticket Done based solely on handoff approval.

**Next steps:** owners agree OpenAPI/event DTOs, compensation/coverage handshake and topology; implement under the shared coding skill, verify test cases in the updated SPARK-273 deployment checklist, and only then consider replacing the Facility confirmation dependency with the fast path. This session appendix does not erase earlier working history.

## Continuation checkpoint — 11 November 2026 (implementation)

The earlier four-file change was preparatory only: it removed the standalone quote-acceptance call but did not make creation short, provision orders independently, add verified-event confirmation, or provide the required Postman deliverables. This continuation adds the Operations-side workflow stages that can be implemented without inventing Payment's missing wire contracts.

### Implemented in source

- `ReservationRequest.AttachBooking` now terminates the receipt as `HOLD_CREATED`; admission responses expose `contractVersion: 2`. The same guarded Operations UoW commits the `PENDING_PAYMENT` reservation, accepted review, dependency completion and hold fact. `ReservationRow.Status` remains `PENDING_PAYMENT`. `ProgressReservationHandler` no longer looks up collections or confirms paid reservations.
- `ReservationRow` persists order provisioning, zero-price acceptance, hold expiry and confirmation recovery state. A distinct background worker dispatches order, expiry and guarded zero-price handlers. Stable operation identity is the original reservation request ID. The worker persists exact accepted terms and H; `EnsureOrderAsync` runs only after its intent transaction commits. Unknown outcomes retry the same operation; created order IDs and closed-no-order outcomes are persisted. Terms are not silently repriced.
- Known no-effect `PENDING` order/zero-price acceptance work is closed when its accepted terms or H expire; an `UNKNOWN` outcome is not misrepresented as absence and remains available for same-ID owner recovery.
- Genuine zero-price terms use a separate owner acceptance operation and no synthetic order. Confirmation still requires owner acceptance and the existing Facility confirmation dependency, availability/plate guards, and the strict database evaluation timestamp before reservation start. Paid confirmation remains unavailable without a verified collection consumer.
- The Operations commercial adapter still returns `OWNER_UNAVAILABLE` for preview, review and order/zero-price acceptance. This is deliberately fail-closed; there is no fabricated quote/order or successful Payment result.
- Created the SPARK-273 Postman Collection v2.1, blank local environment, and manual guide. The collection covers actual Operations routes, stable create replay, exact hold deadline/order state, conditional real Payment checkout/status, overlapping-capacity conflict and expiry checks. It does not invent an event or API endpoint.
- Updated the API design, deployment checklist and testing index. Existing schema SQL is the original owning Operations schema script; no database was changed. A reviewed migration/reconciliation is still required for already-created databases.

### Remaining requirements and blockers

- Payment's authenticated reservation `EnsureOrder`/zero-price producer contracts and implementation are unavailable. The adapter therefore blocks live preview/review and prevents end-to-end order provisioning.
- The November 11 decision leaves the versioned verified-collection event schema, identity, topology and trust contract for cross-owner agreement. No paid reservation consumer, durable collection inbox/deduplication, paid confirmation command, late-money recovery or targeted reconciliation dispatcher has been added. Do not repurpose legacy `PaymentSucceededV1` (gate settlement) as collection evidence. `CollectionsAsync` remains a port for future targeted recovery and is not polled in normal creation.
- Preserve Facility confirmation and fresh capacity/plate/site checks. Writer-safety evidence for aggregate-only confirmation has not been produced; optimization remains pending. Paid expired-hold reacquisition/reconciliation depends on the event/recovery contract.
- `OWNER_UNAVAILABLE` means the current Postman run is blocked at preview/review; it is not evidence that the later flows passed. No PostgreSQL, RabbitMQ, provider or browser acceptance was run.

### Files created for this continuation

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationOrderProvisioning.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationConfirmationHandlers.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationOrderProvisioningWorker.cs`
- `tests/Services/SmartParking.FacilityService.Tests/ReservationCreationLifecycleTests.cs`
- `docs/04-testing/postman/SPARK-273-Reservation-Flow.postman_collection.json`
- `docs/04-testing/postman/SPARK-273-Local.postman_environment.example.json`
- `docs/04-testing/postman/SPARK-273-manual-test-guide.md`

### Validation

- **PASSED:** focused `ReservationCreationLifecycleTests` plus `ReservationEvaluationCheckpointTests` (9 tests total); Operations API project build; Postman collection and environment JSON parsing; `git diff --check`.
- **NOT RUN:** PostgreSQL/RabbitMQ integration, provider checkout/webhook, cross-service contract tests, collection confirmation/reconciliation, and Postman live run. The current fail-closed adapter blocks the last group.

## Develop merge checkpoint — 11 November 2026

- Resolved the six conflict files in the working tree against develop at `0cc18fa6`. Preserved the SPARK-273 MediatR/repository/UoW architecture and removed the incoming legacy gate stores. Consolidated the checkout consumer into the existing Operations bus registration.
- User-approved behavior: check-in opens the session while its reservation allocation remains RESERVED. Simulated scan records occupancy. PaymentService settles the checkout order; a matching payment event records settlement and triggers simulated gate departure at the event timestamp. Operations closes the session, releases the local allocation, and requests Facility release for a scanned slot. See the [scan API design](../../../docs/03-design/api/parking-session-scan-api-design.md).
- User deferred Facility claim-scoped release. A retry after a lost Facility release response can release a newer occupant. The Facility claim and release contract and schema were left unchanged. Existing Operations databases need a reviewed schema transition for the scan and checkout columns.
- Solution build succeeded with `dotnet build SmartParking.slnx --nologo -m:1 --no-restore -v:q`. Frontend regression suite passed. Backend tests remain [UNVERIFIED] because VSTest could not connect to its local test host, and the focused out-of-sandbox run was declined. No live database, broker, or provider validation ran.
- The sandbox blocked writing the Git index and staging approval was declined. Git still lists six unmerged paths. Next step is to review and stage the working-tree resolution and its supporting changes, then complete the merge. No commit or push was made.

## SPARK-273 reservation-slice finalization checkpoint — 12 November 2026

### Source review and current integration state

- Reviewed current local versions of `BookingProgressHandler`, `ReservationOrderProvisioning`, `ReservationConfirmationHandlers`, `BookingContracts`, `ReservationBooking`, `ReservationMessaging`, `ReservationOwners`, `ReservationLifecycleEvents` and `ReservationBookingRepository`, plus the application/infrastructure/persistence registrations and the existing architecture/API/Payment handoffs.
- Confirmed the source path preserves committed `PENDING_PAYMENT` hold → terminal `HOLD_CREATED` receipt → same-context outbox hold fact → hold consumer dispatch to positive-price order provisioning or zero-price acceptance. The order request is made outside the guarded Operations transaction and records Payment's returned `OrderId`; it does not manufacture an order.
- Confirmed `ReservationDepositCollectedV1` is consumed by the existing MassTransit registration and dispatched to guarded binding validation/confirmation. The pre-T evaluation, Facility dependency, plate/capacity guards and committed-only `CONFIRMED` behavior remain. Payment's generic `PaymentSucceededV1` consumer remains the separate Gate-settlement path.
- Operations owns the local `IReservationCommercialOwner` port, but the registered `UnavailableReservationCommercialOwner` still blocks preview, quote, order, zero-price acceptance, collection lookup and reconciliation. The local Payment event consumer has booking-state/`CollectionId` idempotency but no EF Inbox middleware; reliable Payment-side outcome delivery remains blocked. Facility/vehicle adapters and the Operations MassTransit Bus Outbox are real source registrations; deployment readiness is not established.
- Reviewed/updated the existing API design, 11 November implementation-alignment handoff, Payment producer handoff and deployment checklist. Added the four-item **Deferred Implementation Backlog — Post Reservation/Payment Integration**. No architecture decision, Payment implementation, Jira item, scheduler, worker, schema, or test artifact was added.
- The pre-existing worktree edit to `ReservationMessaging.cs` (hold consumer/endpoint registration) and other unrelated dirty files were preserved and not staged or committed. `ReservationOrderProvisioningWorker.cs` remains unchanged.

### Validation and status

- **PASS:** `dotnet build SmartParking.slnx --nologo -m:1 --no-restore` — build succeeded, 0 errors, 4 warnings, all pre-existing NuGet advisories: NU1902 MessagePack 2.5.302 and NU1903 SignalR StackExchangeRedis 10.0.12. No dependency or unrelated source changes were made.
- **PASS:** `git diff --check` — no whitespace errors; Git reported the existing LF-to-CRLF working-copy warning for the alignment handoff.
- Unit, integration, smoke, Postman, Docker and manual verification: **NOT RUN — USER VERIFICATION REQUIRED**, per user instruction.
- PaymentService/Facility live integration and end-to-end reservation/payment flow: **blocked/unverified**; do not claim readiness until the Payment team implementation and cross-owner contracts are reviewed.

### Git checkpoint

- Branch: `feature/SPARK-273-driver-book-parking-ahead-of-arrival`; HEAD at start: `532b09eaf89a2bfa43b00492a16e79cde5160e02`.
- The existing worktree contained unrelated instructions/session/test changes and an uncommitted `ReservationMessaging.cs` hold-consumer change. They remain unstaged and untouched by this documentation slice. No stage, commit, push, merge, Jira or deployment operation was performed.

### Next actionable step

- User reviews the source-level integration handoff and backlog. When the PaymentService implementation is available (including the user's review of PR #98 / SPARK-391), agree the exact producer DTO, topology/authentication, immutable binding, and durable outcome behavior before wiring a real adapter. Scheduler, worker removal and additional recovery remain deferred.

## PaymentService integration checkpoint — 12 November 2026

This checkpoint supersedes the preceding statement that the registered commercial adapter is entirely unavailable. The Operations→Payment adapter is now real for preview, quote and post-hold order provisioning. Zero-price acceptance and reconciliation remain deliberately fail-closed, and the current paid-confirmation path consumes the existing generic `PaymentSucceededV1` rather than the separately proposed `ReservationDepositCollectedV1`. No live cross-service, database, broker, provider or browser verification was run.

### Implemented source changes

- Replaced `UnavailableReservationCommercialOwner` with `ReservationCommercialClient` as the registered `IReservationCommercialOwner`. It calls Payment's `POST /api/v1/pricing/reservations/preview`, `POST /api/v1/pricing/reservations/quote` and `PUT /internal/reservation-deposit-orders/{operationId}`; it validates the success/data envelope, Payment `errorCode` responses, echoed order request fields and the returned authoritative order ID.
- `AcceptZeroPriceAsync` remains `503 OWNER_UNAVAILABLE` because Payment has no zero-price acceptance endpoint. `ReconcileAsync` remains `503 OWNER_UNAVAILABLE` under the no-refund-infrastructure scope. `CollectionsAsync` maps Payment's lookup, but fails `OWNER_CONTRACT_INVALID` when Payment omits the quote/terms binding (`QuoteId` empty or terms version blank), which the current `PaymentOrder` does not persist.
- `IReservationCommercialOwner.QuoteAsync` now takes the authenticated tenant ID; `ReviewReservationTermsHandler` supplies the persisted reservation tenant so the quote is issued for the correct tenant. The client also forwards the incoming bearer plus actor Account/tenant/site headers and the configured `Services:Key` as `X-Internal-Service-Key`.
- Added `ReservationPaymentEvidence`, `RecordReservationPaymentCommand` and `RecordReservationPaymentHandler`. The handler resolves the locked reservation, validates Payment order/transaction identity, amount, currency and accepted order/quote terms against persisted state, then dispatches `RecordReservationDepositCollectedCommand` for the existing guarded confirmation path.
- Added a dedicated `ReservationPaymentSucceededConsumer` registered only when reservation admission is enabled. It consumes the existing `PaymentSucceededV1` from queue `smartpark-operation-reservation-payment-succeeded-v1` and filters `ReferenceType=RESERVATION`; the existing Gate consumer now filters `PARKING_SESSION`. `ReservationDepositCollectedV1` and its consumer registration remain present but are not the active reservation-confirmation path.
- Confirmed the local `PaymentSucceededV1` URN with MassTransit 8.5.7: `MessageUrnAttribute` prepends `urn:message:`, so `[MessageUrn("SmartParking.PaymentService.Domain.Events:PaymentSucceededV1")]` matches Payment's default message identity. Payment publishes this event for reservation webhook settlement and for the demo/cash confirmation path.
- Payment compatibility fixes only: reservation preview/quote now fall back to `Guid.Empty` when tenant is absent instead of rejecting the request; `EnsureReservationDepositOrder` idempotency comparison now includes tenant/site/reference type/order type/expiry/final amount; quote binding validates tenant, site, currency and terms version. Existing Payment handler tests were checked for payload compatibility; they were not executed.

### Deliberate deviation and open contract review

- The 11 November decision says not to repurpose `PaymentSucceededV1` as collection evidence and proposes `ReservationDepositCollectedV1` with accepted quote/terms binding. The implementation uses `PaymentSucceededV1` because it is the producer actually available and because Operations already has the immutable accepted quote/order snapshot persisted. The event itself still lacks `QuoteId`, Operations terms ID/version and collection ID; those are derived/validated against the persisted reservation/order after delivery.
- This is an implementation integration choice, **not** an amendment to the approved event contract. The decision log now records the deviation and required owner review. A future dedicated event may close the schema gap without changing the guarded confirmation semantics.
- `PaymentSucceededV1` delivery has no Payment-side EF Inbox and the Operations endpoint has no general event-ID inbox; business idempotency still relies on Payment order/transaction identity plus locked reservation state. Reliable confirmation/decline outcome delivery, late/additional-collection reconciliation and production machine authentication remain open.
- Production Operations→Payment authentication is unresolved: the `X-Internal-Service-Key` shortcut is honored only by Payment's Development authentication handler. A production machine JWT/key contract is still required.

### Validation and repository state

- **PASS:** `dotnet build SmartParking.slnx --nologo -m:1 --no-restore` — 0 errors, 6 warnings: `NU1902` ×2, `NU1903` ×2 and `CS9107` ×2.
- **PASS:** `git diff --check` — no whitespace errors.
- Unit/integration/manual/Postman/PostgreSQL/RabbitMQ/payOS/Facility verification: **NOT RUN — USER VERIFICATION REQUIRED**.
- Branch `feature/SPARK-273-driver-book-parking-ahead-of-arrival`; entry HEAD `063d9a7e94ff3b23662c4029f81a73f9f9e260d3`. Existing unrelated worktree changes remain unstaged and preserved. No stage, commit, push, merge, deployment or database/broker action was performed.

### Documentation follow-up completed

- Updated the 11 November alignment handoff, producer handoff, API design, deployment checklist, Postman manual guide/collection and decision log to distinguish the real preview/quote/order adapter from the fail-closed zero-price, collection-recovery and reconciliation paths.
- Added current-status notes to the 10 November completion checklist and events/Facility handoff, and corrected the stale facility-dependency statement that the unavailable commercial adapter prevents live sales.
- Final validation after documentation edits: **PASS** `git diff --check` (only the existing LF-to-CRLF working-copy warnings); Postman collection and environment JSON parse successfully.
- Tests/live integration remain **NOT RUN — USER VERIFICATION REQUIRED**. Open blockers are production Operations→Payment authentication, quote-bound collection lookup, zero-price acceptance, reconciliation, and architecture-owner review of the generic `PaymentSucceededV1` deviation.

## 18 November 2026 — Slice 1 architecture and contract baseline

Slice 1 documentation is complete. SPARK-273 remains active for the separately authorized quote, admission and confirmation implementation slices.

Inspected feature/SPARK-273-driver-book-parking-ahead-of-arrival at 3b60787d06f3452fff276f622219de1659ee49d0 with pre-existing staged, modified and untracked work. Read Jira SPARK-273 and reconciled earlier overlap and zero-price language with the newly approved amendment. The older decision records remain historical. Source inspection found worker-based admission and the paid adapter/consumer wiring. Zero-price acceptance remains unavailable and the covered branch, reservation admission saga and progress hub are target design.

Documentation checks passed for added relative links, JSON examples, FR/BR headings, Mermaid branch balance and Git whitespace. Application builds, tests and runtime/manual checks are deferred. No stage, commit, branch, deployment or database action was performed. For later implementation, resolve owner wire compatibility, verify paid replay binding, prove Facility protection and audit acknowledged deferred commercial failures before retiring recovery paths.

### Exact Slice 1 documentation files

- Created [docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md](<../../../docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md>)
- Created [docs/05-project-management/handoffs/2026-11-18-SPARK-273-reservation-owner-handoffs.md](<../../../docs/05-project-management/handoffs/2026-11-18-SPARK-273-reservation-owner-handoffs.md>)
- Modified [docs/01-requirements/business-rules/04-reservations-allocation.md](<../../../docs/01-requirements/business-rules/04-reservations-allocation.md>)
- Modified [docs/01-requirements/business-rules/06-pricing-payments.md](<../../../docs/01-requirements/business-rules/06-pricing-payments.md>)
- Modified [docs/01-requirements/business-rules/07-monthly-passes.md](<../../../docs/01-requirements/business-rules/07-monthly-passes.md>)
- Modified [docs/01-requirements/business-rules/policy-catalogue.md](<../../../docs/01-requirements/business-rules/policy-catalogue.md>)
- Modified [docs/01-requirements/requirements-traceability/04-reservations-allocation.md](<../../../docs/01-requirements/requirements-traceability/04-reservations-allocation.md>)
- Modified [docs/01-requirements/requirements-traceability/06-pricing-payments.md](<../../../docs/01-requirements/requirements-traceability/06-pricing-payments.md>)
- Modified [docs/01-requirements/srs/authorization-operation-classification.md](<../../../docs/01-requirements/srs/authorization-operation-classification.md>)
- Modified [docs/01-requirements/srs/modules/04-reservations-allocation.md](<../../../docs/01-requirements/srs/modules/04-reservations-allocation.md>)
- Modified [docs/01-requirements/srs/modules/06-pricing-payments.md](<../../../docs/01-requirements/srs/modules/06-pricing-payments.md>)
- Modified [docs/01-requirements/srs/modules/07-monthly-passes.md](<../../../docs/01-requirements/srs/modules/07-monthly-passes.md>)
- Modified [docs/01-requirements/srs/permissions.md](<../../../docs/01-requirements/srs/permissions.md>)
- Modified [docs/01-requirements/srs/smartpark-srs-v1.1.md](<../../../docs/01-requirements/srs/smartpark-srs-v1.1.md>)
- Modified [docs/01-requirements/srs/state-transitions.md](<../../../docs/01-requirements/srs/state-transitions.md>)
- Modified [docs/01-requirements/use-cases/uc-res-01.md](<../../../docs/01-requirements/use-cases/uc-res-01.md>)
- Modified [docs/02-architecture/architecture-decisions/authorization-freshness-and-current-access.md](<../../../docs/02-architecture/architecture-decisions/authorization-freshness-and-current-access.md>)
- Modified [docs/02-architecture/architecture-decisions/reservation-first-slice-implementation-proposal.md](<../../../docs/02-architecture/architecture-decisions/reservation-first-slice-implementation-proposal.md>)
- Modified [docs/02-architecture/service-boundaries/ownership-and-events.md](<../../../docs/02-architecture/service-boundaries/ownership-and-events.md>)
- Modified [docs/03-design/api/reservation-facility-dependency-api-design.md](<../../../docs/03-design/api/reservation-facility-dependency-api-design.md>)
- Modified [docs/03-design/api/reservation-first-slice-api-design.md](<../../../docs/03-design/api/reservation-first-slice-api-design.md>)
- Modified [docs/04-testing/postman/SPARK-273-manual-test-guide.md](<../../../docs/04-testing/postman/SPARK-273-manual-test-guide.md>)
- Modified [docs/04-testing/reports/SPARK-273-deployment-checklist.md](<../../../docs/04-testing/reports/SPARK-273-deployment-checklist.md>)
- Modified [docs/04-testing/requirements-traceability/reservation-first-slice-scenarios.md](<../../../docs/04-testing/requirements-traceability/reservation-first-slice-scenarios.md>)
- Modified [docs/05-project-management/handoffs/2026-11-09-reservation-facility-durable-dependency.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-09-reservation-facility-durable-dependency.md)
- Modified [docs/05-project-management/handoffs/2026-11-09-reservation-frontend-handoff.md](<../../../docs/05-project-management/handoffs/2026-11-09-reservation-frontend-handoff.md>)
- Modified [docs/05-project-management/handoffs/2026-11-09-reservation-producer-handoff.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-09-reservation-producer-handoff.md)
- Modified [docs/05-project-management/handoffs/2026-11-10-reservation-completion-checklist.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-10-reservation-completion-checklist.md)
- Modified [docs/05-project-management/handoffs/2026-11-10-reservation-events-and-facility-integration.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-10-reservation-events-and-facility-integration.md)
- Modified [docs/05-project-management/handoffs/2026-11-11-SPARK-273-implementation-alignment.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-11-SPARK-273-implementation-alignment.md)
- Modified [docs/05-project-management/handoffs/SPARK-273 — Reservation/PaymentServiceIntegrationHandoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/SPARK-273%20%E2%80%94%20Reservation/PaymentServiceIntegrationHandoff)

## 18 November 2026 — Corrective Slice 1 review

Rechecked the four-slice baseline on feature/SPARK-273-driver-book-parking-ahead-of-arrival at 594ee7f10ef642467b70e9eaa6d5dd5d772499ed. That commit already tracks the SPARK-244 occupancy-outbox handoff. The file is separate work and is excluded from this corrective diff and reservation scope. Branch-level separation requires a separately authorized Git or delivery action.

Paid collection remains a Payment/Operations contract gate. The generic event lacks explicit collection identity and quote binding; the current Payment lookup has placeholder quote fields. Covered acceptance requires matching owner evidence and a protected claim at the guarded checkpoint strictly before H. Expiry requires fresh review and submission. The quote cutover retains legacy replay, history and unsettled obligations until owner-approved data retirement.

Passed Git whitespace, changed relative links and anchors, JSON examples, FR/BR identity checks, exact restoration of the historical proposal body, Mermaid branch balance and protected-path diff verification. Builds, tests, Postman and deployment were not run.

### Exact corrective documentation files

- Created [docs/02-architecture/architecture-decisions/reservation-workflow-target.md](<../../../docs/02-architecture/architecture-decisions/reservation-workflow-target.md>). Document current workflow, sequence and states separately.
- Created [docs/05-project-management/handoffs/2026-11-18-SPARK-273-payment-confirmation-handoff.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-18-SPARK-273-payment-confirmation-handoff.md). Separate paid collection evidence from future covered HTTP acceptance.
- Updated [docs/01-requirements/business-rules/04-reservations-allocation.md](<../../../docs/01-requirements/business-rules/04-reservations-allocation.md>). Separate paid recovery from covered expiry.
- Updated [docs/01-requirements/business-rules/07-monthly-passes.md](<../../../docs/01-requirements/business-rules/07-monthly-passes.md>). Bind coverage to canonical plate and preserve Account context.
- Updated [docs/01-requirements/srs/modules/04-reservations-allocation.md](<../../../docs/01-requirements/srs/modules/04-reservations-allocation.md>). Separate paid recovery from covered expiry.
- Updated [docs/01-requirements/srs/modules/07-monthly-passes.md](<../../../docs/01-requirements/srs/modules/07-monthly-passes.md>). Bind coverage to canonical plate and preserve Account context.
- Updated [docs/01-requirements/srs/smartpark-srs-v1.1.md](<../../../docs/01-requirements/srs/smartpark-srs-v1.1.md>). Align summary with coverage ownership and confirmation deadlines.
- Updated [docs/01-requirements/srs/state-transitions.md](<../../../docs/01-requirements/srs/state-transitions.md>). Record covered expiry and preserved plate coverage.
- Updated [docs/02-architecture/architecture-decisions/authorization-freshness-and-current-access.md](<../../../docs/02-architecture/architecture-decisions/authorization-freshness-and-current-access.md>). Link to the current reservation target.
- Updated [docs/02-architecture/architecture-decisions/reservation-first-slice-implementation-proposal.md](<../../../docs/02-architecture/architecture-decisions/reservation-first-slice-implementation-proposal.md>). Restore the original proposal body with historical scope.
- Updated [docs/02-architecture/service-boundaries/ownership-and-events.md](<../../../docs/02-architecture/service-boundaries/ownership-and-events.md>). Clarify service authority and coverage after registration changes.
- Updated [docs/03-design/api/reservation-facility-dependency-api-design.md](<../../../docs/03-design/api/reservation-facility-dependency-api-design.md>). Link the Facility contracts to the current workflow.
- Updated [docs/03-design/api/reservation-first-slice-api-design.md](<../../../docs/03-design/api/reservation-first-slice-api-design.md>). Align normalized input, paid event gate and covered expiry.
- Updated [docs/04-testing/reports/SPARK-273-deployment-checklist.md](<../../../docs/04-testing/reports/SPARK-273-deployment-checklist.md>). Separate legacy verification and add event/expiry release checks.
- Updated [docs/04-testing/requirements-traceability/reservation-first-slice-scenarios.md](<../../../docs/04-testing/requirements-traceability/reservation-first-slice-scenarios.md>). Specify distinct paid event and covered expiry cases.
- Updated [docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md](<../../../docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md>). Record the paid gate, covered expiry and slice split.
- Updated [docs/05-project-management/handoffs/2026-11-09-reservation-frontend-handoff.md](<../../../docs/05-project-management/handoffs/2026-11-09-reservation-frontend-handoff.md>). Mark legacy execution guidance superseded and link the active contract.
- Updated [docs/05-project-management/handoffs/2026-11-09-reservation-producer-handoff.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-09-reservation-producer-handoff.md). Mark legacy execution guidance superseded and link the active contract.
- Updated [docs/05-project-management/handoffs/2026-11-10-reservation-events-and-facility-integration.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-10-reservation-events-and-facility-integration.md). Mark legacy execution guidance superseded and link the active contract.
- Updated [docs/05-project-management/handoffs/2026-11-11-SPARK-273-implementation-alignment.md](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-11-SPARK-273-implementation-alignment.md). Mark legacy execution guidance superseded and link the active contract.
- Updated [docs/05-project-management/handoffs/2026-11-18-SPARK-273-reservation-owner-handoffs.md](<../../../docs/05-project-management/handoffs/2026-11-18-SPARK-273-reservation-owner-handoffs.md>). List Slice 2 retirement touchpoints and migration gates.
- Updated [docs/05-project-management/handoffs/SPARK-273 — Reservation/PaymentServiceIntegrationHandoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/SPARK-273%20%E2%80%94%20Reservation/PaymentServiceIntegrationHandoff). Mark legacy execution guidance superseded and link the active contract.
- Updated this session record to capture verification and correction scope.

## 18 November 2026 — Slice 2 implementation

Baseline `ec9fdc38ca0a4c0e786f5cc646709e48a55d9d3b` on the expected feature branch. Existing user changes in ai/AGENTS.md, ai/context/user-coding-instructions.md, the SPARK-243 session and scripts/seed-site-car-tariff.ps1 are separate.

Facility resolves a slot using its existing guarded facts query. The plate review coexists with the vehicle-based terms route used by the current checkout. Payment has no plate-bound issuance or authenticated proof read. Admission, provisioning and paid recovery still consume persisted legacy data. Coordinated booking cutover and deployed data retirement are blocked.

### ReservationTerms retirement

| Symbol or storage | Disposition | Consumer and removal condition |
| --- | --- | --- |
| Local commercial record on the new plate review | REPLACED | `ReviewReservationQuoteHandler` returns Payment's checked ID/version and disclosure with Operations policy. It has no terms repository, booking write, UoW or Facility acquisition. |
| `DepositOrderRequest.OperationsTermsId`, `.OperationsTermsVersion`, `.AcceptedTerms` and duplicate vehicle/interval fields | REMOVED | Paid provisioning now passes the exact validated Payment quote ID/version, payable amount, method, currency, scope, H and operation/booking IDs. The current Payment wire still calls its quote version `termsVersion`. |
| `ZeroPriceAcceptanceRequest.OperationsTermsId` and `.OperationsTermsVersion` | REMOVED | These fields had no owner consumer. The legacy handler still needs accepted commercial evidence. Its unavailable owner operation and existing lifecycle remain in place. |
| `POST /api/reservation-terms`, `ReviewedTerms`, `ReviewReservationTermsCommand/Handler`, `BookingSelection.VehicleId/SiteId` | TEMPORARILY RETAINED | Both existing frontend reservation clients use this contract. Stop new issuance when the paired plate-based review/create flow supports exact proof and replay and deployed clients have switched. Let outstanding unused reviews expire. |
| `ReservationTerms`, `Issue/CanAccept/Accept`, `IReservationTermsRepository.Add/LockAsync`, `ReservationTermsRepository`, EF mapping and DI | BLOCKED | Legacy admission locks by ID, checks Account, fingerprint, expiry and single-request acceptance. Retire after external proof, guarded quote single-use, paired client cutover and drainage of old requests. |
| `CreateReservationRequest.TermsId/TermsVersion`, `ReservationRequest.IntentJson/Fingerprint` | TEMPORARILY RETAINED | Admission and worker deserialize the old intent. Preserve exact Account/key replay and conflict behavior for existing receipts. Version the new intent before enabling quote-based creates. |
| `BookingTermsSnapshot`, `ReservationTerms.SnapshotJson` | BLOCKED | Progress consumes Facility version, operational-policy revisions and commercial terms. Replace its commercial content with Payment proof, preserve independent Operations policy and compare current Facility/coverage under guards. |
| `ReservationRow.TermsId/TermsVersion`, `AcceptedPricingSnapshot`, `BookingContracts.AcceptedTerms`, UoW immutability check | BLOCKED | Provisioning, zero-price legacy recovery, paid collection binding, confirmation and reconciliation require original values. Move new writes to first-class quote references only with authoritative proof. Keep historic financial evidence until orders and late collections reconcile. |
| `ReservationDepositEvidence`, `VerifiedReservationCollection` legacy terms fields | TEMPORARILY RETAINED | The present confirmation checks bind booking, collection, quote and local terms. Retire only with compatible, independently verified Payment evidence and old message drainage. |
| `reservation_terms`, FK `reservations.terms_id`, `terms_version`, `accepted_pricing_snapshot`, booking completeness CHECK, demo history seed | BLOCKED | The original SQL requires these fields for request-backed rows. The seed inserts referenced reviews. Owner-approved inventory and migration must cover pending orders, confirmed history and unsettled collections before physical retirement. No deployed data was inspected or changed. |

The operational-policy snapshot, original Account and plate, capacity claim, H/T and legitimate booked/deposit amounts remain required. Own booking history projects durable booking amounts and plate without fetching current tariffs. The confirmed notification fact uses reservation/Account/tenant/site/time. Preserve these reads and in-flight serializers through the transition. See the [Payment owner's implementation handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-18-SPARK-273-payment-quote-handoff.md).

### Verification checkpoint

The sandboxed VSTest runner timed out connecting to its test host. An outside-sandbox run reached the suites. Intermediate builds overlapped extraction of the owner interfaces and API host, and the initial Facility endpoint fixture failed authentication/configuration. The revised fixture installs explicit ephemeral signing configuration before the actual Facility host registers its authentication scheme. Final verification follows below.

The signed end-to-end test exposed a cached IdentityModel signature provider holding a request-scoped RSA key after disposal. Both Operations outbound HTTP adapters now disable signature-provider caching for that short-lived key. This preserves the existing algorithms, service identity, audiences and permissions.

### Validation and next-slice readiness

| Check | Actual outcome |
| --- | --- |
| `dotnet build SmartParking.slnx --no-restore --nologo -m:1 -v:q` | Passed with 0 errors and 6 existing NuGet advisory warnings. An intermediate rebuild encountered a DLL locked by a still-running test host. The retry after its exit passed. |
| `dotnet test SmartParking.slnx --no-build --nologo -m:1` | Final run passed across seven projects. 1,088 passed, 0 failed and 103 conditional skips. The slot-specific PostgreSQL case was also executed separately below. |
| `dotnet test tests/Services/SmartParking.OperationService.Tests --no-build` | 68 passed. Includes plate input, changed intent/coverage, mismatched quote/money, stale expiry, unknown owner route, signed issuance and existing order/history checks. The review test registers no booking persistence or acquisition service. |
| `dotnet test tests/Services/SmartParking.FacilityService.Tests --no-build` | 206 passed, 30 conditional skips without database configuration. Includes the anonymous rejection and signed lookup using the real Operations HTTP client, Facility host, auth scheme and mediator with fixture facts. |
| `dotnet test tests/Services/SmartParking.FacilityService.Tests --no-build --filter FullyQualifiedName~SlotOnlyReviewResolvesLiveFacilityFactsWithoutCreatingDependency` | 1 passed on an isolated loopback PostgreSQL 18 cluster with the real schema and repository. Verified authoritative site/tenant, unknown slot, deleted ancestry, version change and zero dependency rows. Cluster stopped and temporary files removed. |
| `node --test FE/tests/driver-reservation-api.test.cjs FE/tests/reservation-history.test.cjs` | 10 passed, including legacy accepted terms/idempotency-key reuse and Account-scoped history. |
| `node --test tests/frontend/reservation-happy-path.test.cjs` | 2 passed, 3 failed. Its checkout fixture cannot resolve the component's existing import of `../../../lib/driverReservationApi`. The failing tests stop during module loading. Both the fixture and component match HEAD. |
| `git diff --check`, documentation checks | Passed. Parsed 11 JSON examples. Checked handoff link targets and the 48-file implementation inventory against Git. |

Live plate-quote issuance, immutable proof, quote-based booking, live order replay, deployed legacy reconciliation, Postman and browser acceptance are unverified. Slice 3 can reuse the plate normalizer, slot authority, coverage policy, expected commercial binding and quote validation. Payment proof and replay-safe consent must precede guarded quote-based booking. Preserve the current booking route until that transition is exercised.

### Exact changed files

All paths are repository-relative. The four pre-existing changes listed above are excluded.

- `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`
- `docs/03-design/api/reservation-facility-dependency-api-design.md`
- `docs/03-design/api/reservation-first-slice-api-design.md`
- `docs/05-project-management/handoffs/2026-11-18-SPARK-273-payment-quote-handoff.md`
- `docs/05-project-management/handoffs/2026-11-18-SPARK-273-reservation-owner-handoffs.md`
- `src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/ReservationDependenciesController.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/BookingFacts.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/IReservationDependencyRepository.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReadBookingFactsQuery.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReservationDependencyContracts.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ResolveReservationSlotHandler.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ResolveReservationSlotQuery.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ResolveReservationSlotValidator.cs`
- `src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationDependencyRepository.cs`
- `src/Services/OperationService/SmartParking.OperationService.API/Controllers/ReservationBookingController.cs`
- `src/Services/OperationService/SmartParking.OperationService.API/Middleware/ReservationExceptionHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.API/OperationHost.cs`
- `src/Services/OperationService/SmartParking.OperationService.API/Program.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/ApplicationDependencyInjection.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AcceptZeroPriceTermsHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingWorkflowContracts.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/DepositOrderRequest.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/FacilityBookingFacts.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationCommercialOwner.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationFacilityOwner.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationSubscriptionEligibility.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PaymentReservationQuote.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PlateCoverage.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProvisionReservationOrderHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationOrderProvisioning.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationQuoteBinding.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationSubscriptionEligibility.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewReservationQuoteCommand.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewReservationQuoteHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewReservationQuoteValidator.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewedOperationalPolicy.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewedReservationQuote.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ZeroPriceAcceptanceRequest.cs`
- `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationCarPlate.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFacilityClient.cs`
- `tests/Services/SmartParking.FacilityService.Tests/EmptyReservationDependencies.cs`
- `tests/Services/SmartParking.FacilityService.Tests/PostgresStructureWorkflowTests.cs`
- `tests/Services/SmartParking.FacilityService.Tests/ReservationDependencyTestDoubles.cs`
- `tests/Services/SmartParking.FacilityService.Tests/ReservationSlotEndpointTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/PlateQuoteReviewTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/ReservationCommercialClientTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/StubHttpMessageHandler.cs`

## 19 November 2026 — Slice 3 gated implementation

The branch remains at `960aaef8742740f567008a8bf97a0133be6d950f`. See the [Slice 3 owner handoff and file inventory](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-19-SPARK-273-slice-3.md) for the Saga, admission isolation, same-site overlap, committed SignalR progress, recovery dispositions, test commands and remaining deployment gates.

Operations has 74 distinct passing cases across the final suite and its one targeted restart-test rerun. Facility passed 71, UserService passed 12 and frontend passed 20. Fresh PostgreSQL, RabbitMQ and an authenticated test WebSocket exercised the Operations path. Owner replies were controlled. Hard-crash boundaries, deployed ACLs and a real provider transaction remain unverified.

Production quote submission remains gated. Payment proof and consumption semantics, guarded quote-based hold creation, and the historical terms/data transition keep the branch open. The existing frontend review/create pair and post-hold recovery remain available. No staging, commit, push or deployment.

## 19 November 2026 — post-merge quote holds and guarded confirmation

Baseline `f06ff1a9662d301e313f4846cc257814d3f87b22` on the SPARK-273 feature branch. The receipt and protected local hold now commit with the Operations EF outbox. Normal confirmation requires a checkpoint strictly before H. Verified paid money can compete again before T. Late zero-value acceptance goes to reconciliation. Production quote ingress and commercial evidence adapters remain gated. The [Slices 2 and 4 handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/6b98692b29edc421a7b282823e347fb3fa79b975/docs/05-project-management/handoffs/2026-11-19-SPARK-273-slices-2-and-4.md) owns the current file inventory, checks, compatibility requirements and open owner decisions.

## 19 November 2026 · Payment authority and paired settlement

The Operations and Facility source is committed at `41dd3e752`, directly above `f06ff1a96`. Payment implements signed reviewed issuance and scoped proof, atomic paid/zero provisioning, a linked zero invoice, verified transfers on the existing PaymentSucceededV1 outbox, financial lookup and idempotent disposition. Operations applies quote expiry at hold commit and uses H for new commercial effects. Subscription eligibility and new production admission remain gated.

The [commercial handoff](../../../docs/05-project-management/handoffs/2026-11-19-SPARK-273-payment-authority.md) records wire contracts, the impact matrix, file inventory, exact test commands, fixture permissions, observed failures and manual merchant/browser checks. Fresh disposable stores only. The existing-data transition, live provider test and production activation remain open. The four pre-existing repository changes were preserved.

## 20 November 2026 — Workflow audit and Postman readiness

Read the approved reservation requirements, ownership decisions and current working tree at `41dd3e752`. The normal Operations host still resolves `UnavailableQuoteAdmissionStarter`, so a fresh plate/quote submission rolls back with 503 before a Saga start. Payment order and zero receipt are implemented in the prior commercial slice, but production coverage returns uncovered. The frontend still submits legacy terms. Phase B is blocked and the three existing Postman artifacts were preserved.

The [workflow audit](../../../docs/04-testing/reports/SPARK-273-reservation-workflow-readiness-audit.md) records all ten stage findings, risk and regression trace, exact verification, deferred Postman assertions and owner priorities. Current audit results were 39 UserService tests passed and 1 PostgreSQL fixture skipped, plus 7 mocked frontend tests passed. Earlier PostgreSQL/RabbitMQ results are retained separately. The next paid-path acceptance step is approval and verification of real transactional admission under normal host composition.

## 20 November 2026 — Reviewed admission activation

The normal Operations host now resolves the transactional `AdmissionMessages` starter when admission, Saga consumers and signed reviewed settlement are enabled. Compose and the host runner map the existing flags and Facility's distinct broker identity. Payment's signed quote, proof and order implementation from the previous slice was available without further Payment changes. All opt-ins default to false.

The [integration report](../../../docs/04-testing/reports/SPARK-273-reviewed-admission-integration.md) records real Driver login, signed quote and order calls, actual owner consumers on RabbitMQ, 202 and same-key replay, one PostgreSQL booking, and a genuine unpaid `PENDING_PAYMENT` order. A separate booking committed before quote expiry and recovered its real order after expiry and an Operations restart, before H. Both orders had zero transactions. The solution build passed. Selected Operations, Payment and Facility regression suites passed 85, 70 and 12 cases respectively. The three existing Postman files now stop at order readiness. The covered folder stays disabled until an authoritative plate entitlement is available. Existing-data transition and deployed verification remain open.

## 20 November 2026 — Reviewed payment settlement and evidence

The project lead approved settlement-only publication, acceptance of exact financial settlement after H, direct event column removal for fresh development data, and collection-keyed disposition with no automatic payout. Entry HEAD was `0262567c78f3b1d2de9f2ade1547cf5b4757b5f7` on the SPARK-273 feature branch. The provider-neutral order constraint, provisioning fence and zero-receipt work were already present in the working tree and were preserved.

Payment's reviewed callback now requires an exact match to the durable PayOS checkout. A callback arriving before link persistence returns retryable HTTP 503. The existing order lock, provider-reference unique index and provider-reference EF concurrency token guard acceptance and stale checkout writes. The successful collection, paid order and EF outbox commit together with the transaction ID as the event ID. Additional and cancelled-order money commits with one existing collection-keyed disposition. Bound amount mismatches remain identifiable as individual collections. Operations and NotificationAudit production consumers retain their event contract and existing rules.

Source, EF and the owning initializer contain no separate collection event ID. The [Payment handoff](../../../docs/05-project-management/handoffs/2026-11-19-SPARK-273-payment-authority.md#settlement-and-compatibility) describes the new development initializer, verification boundaries and current provider recovery gap. The [decision log](../../../docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md#settlement-amendment-and-open-decisions--20-november-2026) records the cancelled-order and notification wording backlog. Legacy settlement behavior, permanently unbound provider transfers, and populated-database rollout remain separate decisions. No active database or messaging state was changed.

The fresh solution build passed. The first PostgreSQL fixture run passed Payment 273, Operations 83, and NotificationAudit 202 tests, with zero failures and six RabbitMQ-dependent skips. Payment exercised real competing writes, stale checkout concurrency, and SQL rollback of the collection and actual EF outbox or disposition. Prior regression reports are independent of this run.

With the disposable RabbitMQ fixture, Payment passed 276/276 and the Facility reservation gate filter passed 8/8. The full Operations run passed 85/86 and timed out waiting for the broker delivery in `SignedQuoteOrderAndVerifiedTransfersReachGuardedConfirmation`. That test passed on an isolated rerun with the committed paid-state assertion and MassTransit warnings enabled. All 86 distinct Operations tests passed across the two runs. The isolated test exercised real broker redelivery, lookup retry, guarded confirmation, post-H financial settlement and additional disposition rollback/replay with a PayOS HTTP double. Merchant callback behavior and manual Postman remain unverified in this session. The disposable PostgreSQL and RabbitMQ services were stopped.

## Reservation handoff consolidation

Current handoffs are indexed in the [handoff README](../../../docs/05-project-management/handoffs/README.md). The three entry points cover the Driver frontend, reservation owners and Payment authority. Dated snapshots above preserve the context of earlier decisions and test runs.

## 24 November 2026 — Checkpoint A recovery and verification

The user approved A on branch `feature/SPARK-273-driver-book-parking-ahead-of-arrival`, based on `cc01213f1` and architecture decisions v0.2. At recovery there were seven unstaged edits and nine new A files. The four previously staged files belong to the user. Review covered both diffs, the changed source and tests, the AI router, explicit coding instructions, coding skill, session rules and A approvals.

- Operations now queries effective reservations for canonical-plate overlap at the same site. Both repository queries use the accepted claim end, strict half-open overlap and the same active-status and payment-hold expiry rules. Physical occupancy has a separate read.
- The existing Domain evaluator matches simultaneous claims, visits and backup requirements to distinct compatible resources at each change in the requested interval. Active claims and allocations identify the occupied resource. The original target is the fallback when neither supplies a slot. An allocation that extends past its booking still consumes physical capacity. The site booking limit is enforced independently.
- Changed production files are `RequireReservationAvailabilityHandler.cs`, `ReservationAvailability.cs`, `ReservationAvailabilityRepository.cs` and `ReservationRepository.Bookings.cs`. Domain types in individual files are `AvailabilityDecision`, `CapacityAllocation`, `CapacityBackup`, `CapacityDemand`, `CapacityResource`, `CapacityVisit`, `OperationalCapacityConfig` and `ReservationCancellationEvidence`. Tests are in `ReservationAvailabilityTests.cs`, `QuoteBookingDatabaseTests.cs`, its new `CapacityConcurrency` partial and `ReservationPlateGuardTests.cs`.
- The quoted and reviewed-terms production writers both require a specific slot. Operations has reservation and allocation identities, visit facts and aggregate capacity configuration. It lacks a complete source for ordinarily bookable compatible slots by zone/floor. A relevant unallocated commitment with insufficient evidence produces `SCOPED_CAPACITY_EVIDENCE_REQUIRED`. The two/three-slot positive and negative results use controlled supply. The race fixture uses real PostgreSQL rows, transaction guards and EF outbox writes.
- Initial sandbox verification could restore only with a separate restore invocation, and a sandboxed VSTest run aborted during test-host startup. The interrupted PostgreSQL run has no recoverable result. A fresh SCRAM-authenticated PostgreSQL 18 run passed 89 Operations tests with 2 broker-dependent skips. The availability filter passed 17 tests. Final source verification follows below.
- For B, the admission token currently supplies fixed-slot resource facts. Before removing it, account for each fixed-slot physical/backup input. For production zone/floor decisions, the smallest proposal for separate approval is to bind compatible ordinary slot identities and scope membership to Operations' existing capacity configuration, with explicit completeness for the requested interval. Aggregate totals alone cannot certify an assignment.

### Final A evidence

| Affected path | Prior behavior and risk | After-change evidence |
|---|---|---|
| Quoted admission, reviewed-terms admission and shared plate check | High. A physical visit could veto a future booking and a PARKING reservation could escape the overlap rule. | Database checks cover cross-site acceptance, same-site contention, physical visits, PARKING, exact expiry and accepted buffers. The late-paid conflict fixture now uses a genuine competing reservation. |
| Availability and allocation | High. An ancestor maximum or a whole-interval choice of allocation could give the wrong decision. | Controlled inputs cover two and three ordinary slots, excluded backups, nested scopes, linked visits and timed reallocation. A real admission test verifies that a lingering allocation blocks its own slot through its own end, even when the same plate's reservation has already ended. |
| Concurrent local hold and outbox writes | High. Two independent accepted quotes can compete for the same remaining resource. | Two PostgreSQL connections observed actual blocking through `pg_blocking_pids`. After commit only one hold and one correlated outbox fact survived. After rollback the waiter could acquire the capacity and produce the sole surviving fact. Direct SQL writers outside the guard protocol are outside this guarantee. |

Final verification used a disposable loopback PostgreSQL 18 cluster with SCRAM authentication. Initialize a fresh test database with `scripts/database/microservices/03b-reservation-operations-service-db.sql`. Set `SMARTPARK_QUOTE_TEST_DB` to that database and `SMARTPARK_STRUCTURE_TEST_CONNECTION` to a disposable server login with database/role creation rights. The verification cluster was stopped and removed after the run.

```powershell
dotnet build SmartParking.slnx --no-restore --nologo -m:1
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --no-restore --nologo -m:1
dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-build --no-restore --nologo -m:1 --filter "FullyQualifiedName~Reservation|FullyQualifiedName~Gate|FullyQualifiedName~SlotOnlyReviewResolvesLiveFacilityFacts"
```

Build passed with 0 errors and 3 warnings in existing IoT/repository code. Operations passed 90, failed 0, skipped 2. Facility selection passed 87, failed 0, skipped 0. `git diff --check` passed. The skipped Saga restart and paired settlement transport tests need the isolated broker and multi-owner fixtures identified by `ReservationTransportFactAttribute` and `PairedSettlementFactAttribute`. Operations/Payment integration owners can rerun the same Operations command with those fixtures. Live provider, UI and unrelated suites were outside this A run.

A is ready for review. The existing confirmation handler still calls availability on a valid hold until the separately approved C cutover. The next implementation gate is explicit approval for B. Suggested commit subject for later use: `fix(operations): preserve scoped reservation capacity [SPARK-273]`.

## 24 November 2026 — v0.3 approved nine-file correction

The user approved corrections to A after the D04a/D04b audit and clarified that a walk-in scan records physical occupancy. Entry HEAD was `cc01213f1ba31cfcabaa393b539e3909864c74d3`. The four user-staged files and the other existing A edits were outside this correction. The earlier 177 passing cases covered the pre-correction source.

| Changed file | Responsibility |
|---|---|
| ReservationAvailability.cs | Compute a continuous, compatible assignment for the affected component. Resolve evidenced substitutions, independent occupancy, local booking quotas, and temporal exclusions. |
| CapacityAllocation.cs | Carry effective status, ownership, session and corroborating scan time in the existing calculation input. |
| CapacityResource.cs | Accept optional interval exclusions in controlled resource evidence. |
| RequireReservationAvailabilityHandler.cs | Map authoritative local rows and pair scan evidence by matching reservation, session and slot. Forward cancellation while evaluating under the transaction guard. |
| ReservationAvailabilityRepository.cs | Expand the guarded read through full intervals of overlapping flexible bookings. Always read open sessions independently of allocations. |
| ReservationRepository.Bookings.cs | Share explicit time bounds and the effective-status filter. Keep canonical-plate conflicts local to the candidate site and interval. |
| ReservationAvailabilityTests.cs | Cover staggered blockers, indirect constraints, scoped future pins, scans, backups, exclusions and occupancy projection. |
| QuoteBookingDatabaseTests.CapacityConcurrency.cs | Exercise persisted assignment history, physical-session independence after projection, competing orders, rollback and surviving holds/outbox facts. |
| TASK-SPARK-273-SESSION-20261108.md | Record the corrected scope, evidence and handoffs. |

For a named booking, a conflicting assignment requires corroboration. A reservation-linked occupied assignment and a matching scanned session can supersede the original named claim during the effective interval. A separately conflicting active claim, competing assignments or an uncorroborated different reserved slot remain indeterminate. An existing independently advanced active claim also identifies its resource. Preserve the original target and released allocation rows. The existing schema does not prove every past supersession reason or usability change.

The solver keeps one resource choice per unallocated reservation across its interval, except at an evidenced actual transition. It intersects feasible slots, tries the smallest candidate sets first, and uses simultaneous matching to prune impossible choices and cover transient unlocated visits and dynamic backups. Disconnected time/resource components cannot veto a request. Fixed-only cases use a direct conflict check. Worst-case search grows exponentially with the number of interacting flexible bookings; no branch limit converts an unfinished search to a business conflict. Cancellation propagates to the caller. Search creates no database assignment.

Only the configured site/category advance-booking ceiling limits booking counts. The 5 November first-slice decision D2 preserves commercial capacity quotas; the Operations database contract describes the maximum advance bookings and its physical upper bound. Count each active quota-bearing reservation once during the proposed effective interval. Enforce a valid site configuration. Descendant aggregate maxima are not additional vetoes. Fixed backups and configured backup counts apply independently, with overlap counted once. The policy catalogue specifies evaluation time plus effective occupancy validity, default four hours. An allocation tail and the accepted reservation buffer are separate from this horizon.

### Walk-in producer handoff for the gate and simulation owner

- `ParkingSessionsController` dispatches `ScanParkingSessionCommand`. `CheckInWalkInCommandHandler` creates the admitted session. `ScanParkingSessionCommandHandler` obtains a Facility slot lease, then under the Operations plate/site guards creates a session-only `SlotAllocationRow`, sets its end to `DateTimeOffset.MaxValue`, calls `Occupy` and records the scan on `ParkingSessionRow`. Verified or simulated paid departure closes the session and releases linked assignments through `GateDeparture`.
- The slot-allocation exclusion, structure snapshot/impact reads, session-history and active-walk-in slot fallbacks, vehicle-location read, and departure cleanup currently see these rows. The existing `BoundCheckoutPaymentRecordsSettlementAndSimulatesDepartureAtEventTime` test asserts a released allocation for a walk-in. That assertion describes the legacy producer. Rework it with the producer to keep its settlement, departure, outbox and release guarantees.
- The producer is `ScanParkingSessionCommandHandler.cs` (walk-in branch at line 60). Its entry point is `ParkingSessionsController.cs`. The session and allocation entities are `ParkingSessionRow.cs` and `SlotAllocationRow.cs`. Trace the read and release dependencies through `ParkingSessionRepository.cs`, `VehicleLocationRepository.cs`, `GetCurrentVehicleLocationQueryHandler.cs`, `StructureRepository.cs`, `SlotAllocationRepository.cs`, `GateWriteHandlers.cs` and `SimulatePaidGateDepartureCommandHandler.cs`. The physical slot lease and active-allocation exclusion currently participate in exclusivity.
- For random simulation, select an appropriate available physical slot for an admitted, unlocated vehicle. For explicit simulation, validate the chosen slot. Both paths should use the same observation transition, update session current slot/scan time and applicable slot occupancy state, and preserve compatibility and single physical occupancy under competing scans. Keep verified departure and its occupancy notification. Replace any dependence on the allocation-table exclusion for physical exclusivity before removing the walk-in insert. Retain the reservation-linked gate allocation and fulfillment checks.
- Support legacy occupied session-only rows and session-only observations during the handoff. Inspect actual environments before proposing any data cleanup. Test same-slot concurrent scans, repeat scans, unlocated accounting, old/new representations, verified/replayed departure, slot release, projections, history and genuine reservation check-in/fulfillment. The corrected reservation evaluator can be reviewed before the teammate changes the producer.

### Remaining integration dependencies

The current fixed-slot workflow still uses the existing Facility snapshot. Its data does not prove complete local hierarchy or interval maintenance for mixed-scope production admission. Preserve distinct missing evidence when material. B must identify authoritative fixed-slot compatibility, backup exclusions and alternative capacity for unlocated visits before retiring the token. Future D08/D09 work must persist versioned maintenance and structural facts under the same site guard so events received before hold creation still constrain it, and events received later trigger the same state-dependent reconciliation. Cross-service contracts, projection storage, recovery infrastructure, payment and worker changes require their own approvals.

### v0.3 verification scope and commands

The tests use an isolated SCRAM-authenticated PostgreSQL 18 cluster on loopback, the original Operations initializer `03b-reservation-operations-service-db.sql`, `SMARTPARK_QUOTE_TEST_DB` and `SMARTPARK_STRUCTURE_TEST_CONNECTION`. These settings enable the actual database fixtures. Owner responses and the complete scoped resource inventory in the capacity races are controlled. The admission tests dispatch the normal command and inspect committed rows. The isolated Saga and paired settlement broker fixtures are separate from this setup.

```powershell
dotnet build SmartParking.slnx --no-restore --nologo -m:1
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --no-restore --nologo -m:1
dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-build --no-restore --nologo -m:1 --filter "FullyQualifiedName~Reservation|FullyQualifiedName~Gate|FullyQualifiedName~SlotOnlyReviewResolvesLiveFacilityFacts"
```

| Verification area | Named cases |
|---|---|
| Continuous matching, compatibility and eligibility | `NamedBookingPreservesUnassignedZoneDemand`, `StaggeredBlockersNeedOneContinuousSlot`, `OverlapChainOutsideRequestCanDetermineItsOnlyCompatibleSlot`, `JointAssignmentCanBacktrackAndIgnoreDisconnectedInfeasibility`, `FloorSpareCanServeFloorButCannotServeAnotherZone`, `UnknownMotorcycleCannotConsumeAnIncompatibleCarOnlySlot` |
| Assignment evidence and occupancy | `AllocationSupersedesOriginalTargetOnlyWhileAssigned`, `OrdinaryFutureAssignmentConstrainsTheWholeScopedBooking`, `WalkInUsesOneProjectedUnitWithOrWithoutLegacyScanRow`, `AllocationOutlastingItsBookingStillOwnsItsSlotWithoutUsingBookingQuota`, `AlreadyAllocatedBackupConsumesOnlyThatBackup`, `LinkedVisitAndReservationConsumeOneResource`, `MissingScopedEvidenceOnlyBlocksAnOverlappingUnallocatedUnit` |
| Production-shaped Operations/DB flow | `AdmissionUsesScannedReplacementAndPreservesOriginalAndReleasedHistory`, `FutureQuoteLeavesLegacyWalkInPhysicallyOpenAfterProjection`, `AdmissionHonorsAllocationPastBookingEndUntilItsOwnEnd`, `SpecificSlotAdmissionRefusesUnprovenScopedCapacityButIgnoresExpiredScopedHolds`, `HistoricalVehicleTermsHoldProvisionsAndConfirmsFromTheLegacyPaymentWire` |
| Time, cancellation and canonical plate | `NamedSlotUsesEachAcceptedBufferedEnd`, `AdjacentIntervalsDoNotConflict`, `SameSiteOverlapsSerializeAndPhysicalVisitsDoNotCreateReservationConflicts`, `PlatePredicateUsesAcceptedBufferAndStopsCountingUnpaidHoldAtH`; the production scoped-expiry case also seeds a cancelled same-slot/same-plate row. |
| Commit, rollback and outbox | `CompetingNamedSlotHoldsHaveOneWinner`, `DifferentSlotsCompeteForLastCompatibleUnit`, `RolledBackHoldReturnsLastCompatibleUnitToWaitingWriter`, `StaggeredEarlyWriterCommits`, `StaggeredLateWriterCommitsFirst`, `StaggeredWriterRollsBack`, `BothStaggeredWritersCanCommitWithAContinuousSpare`, `RollbackAndConcurrentQuoteUseCommitOneHoldAndOneOutboxTrigger` |
| Gate and fulfillment regression | `WalkInAcquiresGuardBeforeReadAndCommitsOnce`, `DuplicateVehicleDoesNotWriteOrCommit`, `PreferredSlotWithoutAllocationCannotBecomeActualParking`, `ReservedSlotBecomesOccupiedOnlyAtScanAndIsReleasedAtDeparture`, `BoundCheckoutPaymentRecordsSettlementAndSimulatesDepartureAtEventTime` |

The staggered writers take different named slots in adjacent halves of a scoped reservation. With two ordinary slots, either first commit wins because committing both would force the existing scoped reservation to switch. Rolling back that attempt frees its capacity and rolls back its outbox fact. With a third ordinary slot the scoped reservation can stay there and both writers can commit. The fixture observes actual blocking via `pg_blocking_pids`, compares persisted hold IDs to all correlated outbox IDs, and verifies hypothetical assignments did not insert allocation rows.

**Final result: A VERIFIED for the approved correction scope.** On the final C# source the solution build succeeded with 0 errors and 3 existing warnings (IoT NU1510 and two repository CS9107 warnings). Operations passed 96, failed 0, skipped 2. The Facility selection passed 93, failed 0, skipped 0. Combined result: 189 passed, 0 failed, 2 skipped. The isolated PostgreSQL process stopped and the command completed with exit code 0. The skipped tests were `DurableCaptureOwnerRepliesTerminalFencingAndRestart` and `SignedQuoteOrderAndVerifiedTransfersReachGuardedConfirmation`. Broker recovery, live provider and manual Postman evidence remain separate. No shared database was reset. The correction added or deleted no files and created no commit. B awaits separate approval.

Suggested commit subject: `fix(operations): enforce continuous reservation capacity and distinguish walk-in occupancy [SPARK-273]`.

## 24 November 2026 — v0.5 B1 development implementation

**Scope and baseline.** User explicitly approved B1 and withdrew the deployed legacy-data inventory prerequisite. Automatic allocation/reallocation is deferred and does not gate the development reservation checkpoints. Started from `7e1414601a341e6b72836b730b4e84f45008e7c6` on `feature/SPARK-273-driver-book-parking-ahead-of-arrival`. Applied root and AI router instructions, `ai/rule.md`, explicit user coding instructions, SmartPark Coding Skill v1.0 (November 4, 12, 16 and 20 decisions/amendments), Session Tracking Skill v1.0, v0.5 architecture and the reservation/Facility rules. Checkpoint A verification remains historical.

**Implemented.** `ReservationAvailability.Evaluate` checks one named slot across the half-open effective interval. Allocation and scan boundaries preserve authoritative reassignment, contradictory-evidence fencing and finite tails. The calculation uses observed occupancy and the accepted projection horizon, associates linked visits with their reservation and never reserves a speculative slot for an unlocated walk-in. The current session-only occupied allocation expires for projection purposes without releasing the live session. The repository retains the guarded local reads, including owners of allocations that outlast their booking, and reads the genuine site/category quota. Canonical plate checks, exact H and hold/outbox persistence continue through their existing writers. The Application handler takes only the selected-slot eligibility facts from the existing Facility snapshot, including fixed backup exclusion. Its three callers remain quoted admission, reviewed-terms admission and confirmation.

**Retired and replaced.** Removed anonymous mixed-scope matching, backtracking, nested-scope options, flexible interval expansion, hypothetical unlocated visits, dynamic backup demand and `SCOPED_CAPACITY_EVIDENCE_REQUIRED`. Deleted reservation-domain `CapacityBackup.cs` and `CapacityResource.cs`; the discovery-domain resource remains. Replaced zone/floor and staggered shared-supply fixtures with named whole-interval checks and competing/independent named holds. Replaced the former assertion that an unlocated visit consumes a spare resource with acceptance until a slot is observed. Replaced backup count veto assertions with acceptance for ordinary slots and rejection for an explicitly designated backup. Kept commercial quota, buffer, current producer accounting, actual recovery evidence and shared confirmation-token coverage.

**File inventory.** Modified Operations Domain `ReservationAvailability.cs`, `CapacityDemand.cs`, `CapacityVisit.cs`, `AvailabilityDecision.cs`; Application `RequireReservationAvailabilityCommand.cs` and `RequireReservationAvailabilityHandler.cs`; Persistence `ReservationAvailabilityRepository.cs`; tests `ReservationAvailabilityTests.cs`, `QuoteBookingDatabaseTests.CapacityConcurrency.cs`, `ReservationPlateGuardTests.cs`; and this session. Deleted the two reservation-domain files above. No files created. The index remained empty. Existing user edits to the AI router and SPARK-243 session plus the untracked explicit instructions and walk-in handoff were preserved.

### Verification

```powershell
dotnet build SmartParking.slnx --nologo -m:1
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --nologo -m:1
dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-build --nologo -m:1 --filter "FullyQualifiedName~Reservation|FullyQualifiedName~Gate|FullyQualifiedName~Maintenance|FullyQualifiedName~PostgresStructureWorkflow"
```

- Build succeeded with 0 errors and 67 warnings. The output includes NU1900 because the sandbox could not reach the NuGet vulnerability feed, plus existing source/package/analyzer warnings outside the edited B1 paths.
- Operations: 96 passed, 0 failed, 2 skipped. Facility selection: 114 passed, 0 failed, 0 skipped. Combined: 210 passed, 0 failed, 2 skipped. Broker-dependent `DurableCaptureOwnerRepliesTerminalFencingAndRestart` and `SignedQuoteOrderAndVerifiedTransfersReachGuardedConfirmation` were skipped.
- Tests used a fresh isolated loopback PostgreSQL 18 fixture initialized from `scripts/database/microservices/03b-reservation-operations-service-db.sql`, with `SMARTPARK_QUOTE_TEST_DB` and `SMARTPARK_STRUCTURE_TEST_CONNECTION`. The sandbox blocked loopback initially. The isolated fixture and tests succeeded with escalated execution. Real independent database connections showed contention through `pg_blocking_pids`, fresh guarded reads, one winning same-slot or same-site plate hold, two independent or adjacent named holds, quota enforcement across slots, and rollback letting a waiting writer proceed. Surviving rows matched the correlated hold outbox facts exactly. The test owner replies are controlled. Manual Postman remains user-owned.

**B1 VERIFIED.** Automatic scope suggestion, automatic allocation/reallocation, Facility backup configuration retirement, walk-in producer/simulation, D08 reconciliation, B2–B4 and C–E remain deferred or separately approval-gated. Shared Facility eligibility/token handling remains in use by the current callers. There is no development database reset or migration required for B1.

Suggested commit subject: `refactor(reservations): simplify availability to named-slot claims [SPARK-273]`.

## 25 November 2026 — B2 Operations implementation

B1 baseline `a8bab041f88e0a56f1d8376a6773805189f9ee67` on `feature/SPARK-273-driver-book-parking-ahead-of-arrival`. The user approved the revised Operations scope and coordinated owner contracts, then separately approved updating only the assertions in the Facility endpoint test. Index empty. The pre-existing router and SPARK-243 session edits and untracked user instructions and walk-in occupancy handoff were preserved.

Quote review now takes the exact slot, site and tenant identities from the signed slot-only Facility GET. It constructs the Payment binding from that metadata, authenticated Account, canonical plate, normalized UTC interval, method, coverage and operational policy revisions. A typed missing slot, an invalid identity response and dependency unavailability have distinct handling. Review has no admission effect. The Saga sends the persisted start and end, checks the entire echoed slot envelope and records the first matching decision for the pending branch. Facility evaluates the parking interval; Operations applies its accepted conflict buffer locally.

The hold handler checks the immutable Payment proof directly against the Driver intent and the joined Account, Vehicle and Facility evidence, then checks current policy/coverage, expiry and local availability under the existing guards. Both quoted Facility version comparisons are removed. The temporary ADMISSION token retains exact intent and selected identities, held-snapshot and completion fingerprints, deadline, selected-slot usability checks and durable abort/complete. The site-qualified legacy facts read and confirmation token still use the original snapshot. B1 availability, H, single quote binding and atomic reservation/outbox persistence remain in service.

### Exact B2 file inventory

All paths below are relative to the repository root.

| Directory | Files and purpose |
|---|---|
| `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/` | Add `SelectedSlotMetadata.cs`. Modify `IReservationFacilityOwner.cs` and `ReviewReservationQuoteHandler.cs` for review metadata, `ReservationQuoteBinding.cs` for the Payment wire, `ProcessAdmissionSignalHandler.cs` for interval dispatch/decision handling, and `CommitQuoteHoldHandler.cs` for independent proof and token checks. |
| `src/Services/OperationService/SmartParking.OperationService.Application/Contracts/ReservationAdmission/` | `SlotCheckV1.cs` adds UTC Start/End. `SlotDecisionV1.cs` removes Version. |
| `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/` | `ReservationRequest.cs` removes the obsolete field and RecordSlot parameter. |
| `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/` | `ReservationFacilityClient.cs` reads the smaller slot-only response. |
| `scripts/database/microservices/` | `03b-reservation-operations-service-db.sql` removes only the nullable facility_version declaration from reservation_requests. EF maps the remaining fields by convention. Fresh initialization was verified. An existing database can retain the unused column. No migration, reset, data rewrite or manual cleanup is required for B2. |
| `tests/Services/SmartParking.OperationService.Tests/` | `PlateQuoteReviewTests.cs` verifies metadata and the Payment wire. `ReservationAdmissionBranchTests.cs` covers terminal fencing and same-token replay. `ReservationSagaTransportTests.cs` updates the wire assertions. `QuoteBookingDatabaseTests.cs` covers direct binding mismatches, actual interval dispatch/echo handling, inventory independence, token identity and hold effects. `QuoteBookingDatabaseTests.CapacityConcurrency.cs` adapts the existing B1 fixtures. `QuoteBookingDatabaseTests.Paired.cs` updates fresh reviewed issuance in the paired fixture. |
| `tests/Services/SmartParking.FacilityService.Tests/` | `ReservationSlotEndpointTests.cs` asserts the three identities returned by the Operations client. The producer fixture still supplies legacy booking facts. |
| `docs/03-design/api/` | `reservation-first-slice-api-design.md` and `reservation-facility-dependency-api-design.md` distinguish the B2 consumer and pending producers. |
| `docs/05-project-management/handoffs/SPARK-273 — Reservation/` | Correct `2026-11-19-SPARK-273-payment-authority.md`. Add [SPARK-273-B2-Facility-Handoff.md](<../../../docs/05-project-management/handoffs/SPARK-273 — Reservation/SPARK-273-B2-Facility-Handoff.md>) and [SPARK-273-B2-Payment-Handoff.md](<../../../docs/05-project-management/handoffs/SPARK-273 — Reservation/SPARK-273-B2-Payment-Handoff.md>). |
| `ai/tasks/active/` | `TASK-SPARK-273-SESSION-20261108.md` records approval, implementation, verification and remaining gates. |

### Verification

```powershell
dotnet build SmartParking.slnx --no-restore --nologo -m:1
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-build --nologo -m:1
dotnet test tests/Services/SmartParking.FacilityService.Tests/SmartParking.FacilityService.Tests.csproj --no-build --nologo -m:1 --filter FullyQualifiedName~ReservationSlotEndpointTests
```

- Solution build succeeded with zero errors and 35 warnings using restored assets. There were 31 NU1900 vulnerability-feed warnings, one existing IoT NU1510, two CS9107 in unchanged Operations repositories and one xUnit1031 in an unchanged Payment test.
- Operations passed 102, failed 0, skipped 2. A fresh SCRAM-authenticated PostgreSQL 18 cluster on loopback was initialized with the original Operations initializer and supplied through SMARTPARK_QUOTE_TEST_DB. The sandbox initially denied local connections. The rerun with loopback access completed, stopped the isolated cluster and removed its generated directory. Facility endpoint filter passed 1, failed 0, skipped 0 after the sandboxed testhost initially timed out.
- The regression cases exercise signed review with controlled HTTP owners, capture of the serialized slot check in the actual EF outbox, missing/default/mismatched echoes, first accepted reply, controlled Facility rejection and late success, direct scope/interval/plate/Account/method/policy/coverage mismatches, wrong token, contradictory replay, and an unrelated inventory change followed by successful booking of the original slot at its accepted amount. Real PostgreSQL exercises competing named claims, rollback, single quote binding, correlated hold outbox, exact H, paid/zero and historical terms behavior. Scope of proof is Operations plus the endpoint client assertion.
- Skipped `DurableCaptureOwnerRepliesTerminalFencingAndRestart` and `SignedQuoteOrderAndVerifiedTransfersReachGuardedConfirmation`. Dedicated broker/vhost and paired Payment fixtures were not configured. The current Payment validator still requires FacilityVersion. The current Facility consumer lacks the interval-aware producer and the authoritative scoped/open-ended maintenance source remains to be demonstrated. Activation requires the same real slot to yield different results for different intervals, and a fresh signed Payment issuance/proof and order workflow. No live payment or Postman execution.
- Temporary QuoteVersion retention is required by reviewed-order routing and financial handling of the rq1- prefix. Reassess QuoteId and authoritative Payment state once legacy creation, order routing and financial evidence have been accounted for. B3/B4 each require explicit approval. D08 affected-slot ordering, C settlement and subsequent worker retirement remain deferred.

**B2 OPERATIONS VERIFIED — FACILITY AND PAYMENT INTEGRATION PENDING**. Suggested commit: `refactor(reservations): bind admission directly to the accepted quote [SPARK-273]`. No staging or commit.

## 25 November 2026 — Reservation owner handoffs and B3 guarded admission

Approved scope is Payment B2, Facility reservation metadata and interval-aware admission, read-only use of existing authoritative maintenance, and B3 guarded quoted admission. Entry HEAD was `a2ee0a6c6af5d85044bcc6f71deb01941e0f0f87` on `feature/SPARK-273-driver-book-parking-ahead-of-arrival`. The local upstream ref remained B1 (`a8bab041f88e0a56f1d8376a6773805189f9ee67`). The index was empty. Existing edits to the AI router and SPARK-243 session and the untracked coding instructions were preserved. The committed walk-in handoff was left intact.

- Payment removed `FacilityVersion` from the reviewed binding and validator. New persistence follows the typed proof. The existing serializer reads older evidence, and `QuoteVersion` remains until reviewed-order routing and financial replay can be retired separately.
- Facility's signed slot-only GET derives three identities without a site snapshot. The broker producer echoes the exact normalized interval and checks selected-slot scope, ancestry, CAR compatibility, ordinary backup exclusion and restrictions in one coherent database read. Overlapping acknowledged bounded site windows are ineligible. Applicable pending, failed or inconsistent evidence is unavailable. Cancellation and half-open adjacency are respected. A missing future maintenance capability does not block ordinary admission. SPARK-244 retains the maintenance lifecycle, enforcement, and affected-slot events. The teammate response was summarized in the approval prompt. The separate reply file was unavailable, and the committed teammate ref did not establish the reported event implementations.
- Reviewed Operations admission reads signed Payment proof in the existing fresh evaluation scope, then fences the request and uses the Account, plate and site guards, fresh database time and B1 local availability. Joined owner evidence and exact proof drive one atomic named claim, (H = min(creation + effective hold duration, T)), `HOLD_CREATED`, progress and outbox. A local structure edit defers through the existing worker. Operations did not add a replacement Facility token or snapshot. Legacy terms and confirmation retain the extracted selected-resource checks and shared token processing. The authorization, Facility dependency and order provisioning workers retain their remaining responsibilities.
- Production activation remains gated. `ReservationAdmission:Enabled` can close ingress, and `ReservationAdmission:SagaConsumersEnabled` and `ReservationIntegration:ReviewedSettlementEnabled` participate in composition. There is no switch between quoted token implementations. The existing Operations structure hold and site-state fences do not establish current affected-slot restrictions or reconcile money. D08 remains separately approval-gated for restriction-before-hold and hold-before-restriction, including financial disposition. B4–E remain deferred.


### Verification and activation

The three suites ran against fresh loopback PostgreSQL 18 with the owning initializers. Facility's PostgreSQL fixture creates its own disposable databases. The test command was `dotnet test tests/Services/SmartParking.<Service>.Tests/SmartParking.<Service>.Tests.csproj --no-restore --nologo -m:1 --logger 'console;verbosity=normal'` for PaymentService, FacilityService and OperationService. The scoped environment settings were `SMARTPARK_PAYMENT_ORDER_TEST_DB`, `SMARTPARK_STRUCTURE_TEST_CONNECTION` and `SMARTPARK_QUOTE_TEST_DB`. The temporary PostgreSQL process and database files were cleaned up.

The Operations suite was rerun after prioritizing the in-flight structure hold over site state that can change during the edit. It passed again. `dotnet build SmartParking.slnx --no-restore --nologo -m:1 --verbosity quiet` passed with 0 errors and 32 warnings (31 NU1900 vulnerability-feed retrieval warnings and one existing IoT NU1510 reference warning). `git diff --check` passed.

| Suite | Passed | Failed | Skipped | Coverage |
|---|---:|---:|---:|---|
| Payment | 274 | 0 | 3 | Signed POST and Account/quote/version-scoped GET through the actual Payment controller and PostgreSQL; persisted proof, historical JSON, paid and zero-value behavior, exact H, idempotency and settlement regressions. |
| Facility | 261 | 0 | 0 | Signed endpoint and typed absence, PostgreSQL metadata, actual interval-aware consumer over MassTransit in-memory transport, and maintenance, structure, gate and occupancy regressions. The maintenance test uses the actual create/cancel writer for bounded site windows and seeds the effective acknowledgement for reader verification. |
| Operations | 102 | 0 | 2 | Controlled owner decisions, exact proof binding, H capped at T, accepted buffer, zero quoted token rows, local structure deferral, real PostgreSQL contention and rollback, atomic request/hold/outbox, preserved confirmation and legacy terms. |

The disposable RabbitMQ containers could not initialize Erlang because the cookie read returned `eacces`. The Operations Saga restart and signed paired settlement tests and the three Payment live RabbitMQ checks were skipped. The complete four-service Driver-to-order acceptance and the pre-B3 tokenized baseline were not established in this run. No provider charge or manual Postman execution occurred. The current evidence supports local B3 development and the owner contracts exercised above. Keep reviewed ingress closed for production pending joint integration, both restriction orderings and financial safety.

### Exact selective staging inventory

Paths are repository-relative. The milestone has no deleted files. The pre-existing router, SPARK-243 session and explicit coding instructions are outside this list.

**Payment contract and signed proof regression**

- Modify `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/IssueReviewedQuoteValidator.cs`
- Modify `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReviewedQuoteBinding.cs`
- Modify `tests/Services/SmartParking.PaymentService.Tests/Persistence/ReviewedOrderDatabaseTests.cs`

**Facility metadata, eligibility contract, owner read and transport regression**

- Modify `src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/ReservationDependenciesController.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Application/Contracts/ReservationAdmission/SlotCheckV1.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Application/Contracts/ReservationAdmission/SlotDecisionV1.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/IReservationDependencyRepository.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ResolveReservationSlotHandler.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ResolveReservationSlotQuery.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Infrastructure/ReservationSlotConsumer.cs`
- Modify `src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationDependencyRepository.cs`
- Modify `tests/Services/SmartParking.FacilityService.Tests/EmptyReservationDependencies.cs`
- Modify `tests/Services/SmartParking.FacilityService.Tests/PostgresStructureWorkflowTests.cs`
- Modify `tests/Services/SmartParking.FacilityService.Tests/ReservationSlotEndpointTests.cs`
- Add `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/CheckReservationSlotEligibilityHandler.cs`
- Add `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/CheckReservationSlotEligibilityQuery.cs`
- Add `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/CheckReservationSlotEligibilityValidator.cs`
- Add `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReservationSlotEligibility.cs`
- Add `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/SelectedSlotMetadata.cs`

**Operations hold transaction, shared evidence checks and regressions**

- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdvanceFacilityDependencyHandler.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CommitQuoteHoldHandler.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ConfirmReservationHandler.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProgressReservationHandler.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireReservationAvailabilityCommand.cs`
- Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireReservationAvailabilityHandler.cs`
- Modify `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.CapacityConcurrency.cs`
- Modify `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.Paired.cs`
- Modify `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`
- Add `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireSelectedSlotEvidence.cs`

**Session, APIs and owner handoffs**

- Modify `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`
- Modify `docs/03-design/api/reservation-facility-dependency-api-design.md`
- Modify `docs/03-design/api/reservation-first-slice-api-design.md`
- Modify `docs/05-project-management/handoffs/SPARK-273 — Reservation/2026-11-19-SPARK-273-payment-authority.md`
- Modify `docs/05-project-management/handoffs/SPARK-273 — Reservation/SPARK-273-B2-Facility-Handoff.md`
- Modify `docs/05-project-management/handoffs/SPARK-273 — Reservation/SPARK-273-B2-Payment-Handoff.md`

## 25 November 2026 — Checkpoint B4 reviewed-only admission cutover

The user approved the Operations, Facility and frontend cutover at `7fd9bf912843fef912eea0be0d42a85af8664082`. The branch and local origin tracking ref matched. Existing edits to the AI router and SPARK-243 session and the untracked user coding instructions belong to the user.

- Operations accepts one typed specific-slot CAR reviewed quote contract on `POST /api/reservation-requests`. Removed terms issuance and both legacy Account and Vehicle progression chains, the legacy hold and token writer, its adapters and EF terms model. MVC and MediatR serve the existing machine-readable error contract. The production-host Saga run exposed ASP.NET MVC's default ProblemDetails overriding the configured binding error factory. A route-scoped factory selection in OperationHost reuses the existing ApiErrors result for typed reservation creation. Other MVC actions keep their current result factory. Receipt version, idempotency and owned reads remain on the reviewed path.
- Facility retired the site-qualified booking-facts GET. Slot-only metadata and interval-aware Slot decisions remain in use. Token acquire, complete and abort use `CONFIRMATION`. Shared snapshots, structure-edit fencing, physical occupancy and confirmation retries remain active.
- Frontend retries the exact saved reviewed intent and key until it knows the request ID. A known request ID opens server progress without asserting that a hold committed. A terms-only save without an ID returns to quote review.
- The one-second authorization sweep, three 5-second Account attempts, 10/30-second retry delays, 90-second admission deadline, evaluation recovery and terminal fencing remain in use. The confirmation dependency worker and five-second order worker retain their current responsibilities.
- Existing committed booking evidence stays readable and usable for order recovery, collection validation and confirmation. The Operations initializer retains `reservation_terms`, its FK, historical state fields and the existing booking shape. These are cleanup candidates after reviewing committed obligations and demo history. B4 changed no database initializer and left the user's databases untouched.
- `QuoteVersion` is still used by Payment proof, reviewed-order routing, consumption and financial replay. Its removal remains a separately approved candidate for Checkpoint C or financial-contract simplification. C–E, D08, maintenance and candidate discovery remain separate.

For existing development data, inspect `smartpark_operations.reservation_facility_dependencies` and `smartpark_facility.reservation_dependencies` by token and workflow ID. Check `reservation_requests.id` and `reservations.request_id` for committed hold, order, collection or confirmation evidence. A historical Facility `HELD` token can still fence structure edits. The database owner can resolve genuinely abandoned test tokens manually after the legacy writers are stopped, or initialize a separate fresh development database without prior history. See the [inspection queries and cutover options](../../../docs/04-testing/reports/SPARK-273-deployment-checklist.md#existing-development-databases).

### B4 verification and handoff

- Final solution build `dotnet build SmartParking.slnx --no-restore --nologo -m:1` succeeded with 0 errors and 32 warnings. These were 31 NU1900 warnings from unavailable NuGet vulnerability metadata and one NU1510 package-pruning warning.
- The initial isolated full solution attempt `dotnet test SmartParking.slnx --no-restore --nologo -m:1 --logger 'console;verbosity=normal'` returned 1. Its completed assemblies reported 1,819 passed, 38 failed and 7 skipped. Four Facility fixture failures were corrected. UserService's broader database/identity suite reported 34 failures, including fixture requests returning 400 and an existing schema/session mismatch. The concurrent Operations testhost locked its assembly during that attempt (MSB3027/MSB3021). Targeted outcomes below supersede the initial Facility/Operations evidence.
- Facility suite `dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo -m:1 --logger 'console;verbosity=normal'` on PostgreSQL and its isolated broker vhost reported 261 passed, 1 failed and 0 skipped. The only failure was an Npgsql read timeout in `BatchRejectsUnsupportedActionsAndItemCountsOutsideOneToFifty`. It passed alone with `--no-build --no-restore --filter 'FullyQualifiedName~BatchRejectsUnsupportedActionsAndItemCountsOutsideOneToFifty'`. The MediatR acquire/abort rejection test asserted zero new dependencies. Facility's real slot-consumer route, confirmation snapshot checks and occupancy/structure replay tests passed.
- Payment suite `dotnet test tests/Services/SmartParking.PaymentService.Tests --no-build --no-restore --nologo -m:1 --logger 'console;verbosity=normal'` reported 277 passed, 0 failed and 0 skipped, including all three previously skipped live RabbitMQ tests. The corrected Operations production-host filter `FullyQualifiedName~ReservationSagaTransportTests` reported 3 passed, 0 failed and 0 skipped. The paired signed quote, order, collection and guarded confirmation test passed on the isolated broker with a provider double. PostgreSQL contention, rollback and hold/outbox verification and historical terms financial replay passed.
- UserService focus `dotnet test tests/Services/SmartParking.UserService.Tests --no-build --no-restore --nologo -m:1 --filter 'FullyQualifiedName~AccountCurrentWorkflowTests|FullyQualifiedName~AccountCurrentAuthorityTests|FullyQualifiedName~ServiceLocalAccountAccessContractTests|FullyQualifiedName~OwnReservationReadHttpTests'` reported 14 passed, 0 failed and 0 skipped.
- Frontend focused `node --test tests/frontend/reservation-happy-path.test.cjs FE/tests/driver-reservation-api.test.cjs FE/tests/reservation-history.test.cjs` reported 18 passed. `npm --prefix FE run build` passed with Vite chunk-size and ineffective dynamic import notices. `node --test tests/frontend/*.test.cjs` reported 316 passed and 7 failed. An archive of the accepted HEAD reproduced the same seven operator/owner failures (315 passed). The separate `node FE/node_modules/typescript/bin/tsc --noEmit -p FE/tsconfig.json` check still reports unrelated Assistant target-library and missing frontend test dependency diagnostics, with none in the B4 files.
- RabbitMQ started via the existing disposable `compose.tests.yml` recipe. The health check passed, the cookie had owner `rabbitmq:rabbitmq` and mode 400, and the reported prior Erlang read `eacces` did not recur. No cookie content or credentials were read into the report. The generated broker project and PostgreSQL fixture cluster were stopped and removed after verification.

- Final Operations suite `dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo -m:1 --logger 'console;verbosity=normal'` reported 105 passed, 0 failed and 0 skipped. The final run passed the durable Saga restart, paired Payment transport, real PostgreSQL contention/rollback and historical financial replay tests again.
- `git diff --check` passed and the index remained empty. Recommended commit subject: `refactor(reservations): retire terms-based reservation admission [SPARK-273]`.

**B4 DEVELOPMENT VERIFIED — DISTRIBUTED INTEGRATION PENDING.** Across the three B4 service suites 644 distinct tests passed, counting the successful isolated rerun of the one timed-out Facility test. The complete four-service Driver-to-order scenario and D08 remain [UNVERIFIED] activation requirements. Manual Postman belongs to the user. No live provider charge or existing database change occurred.

### Exact B4 selective staging inventory

Scope for review only. Staging has not been performed. Exclude the three unrelated paths listed above. The UserService test change updates only the Operations assembly anchor. The API error middleware change exposes the existing result for the reservation-only binding fix.

- M `FE/src/lib/driverReservationApi.ts`
- M `FE/src/lib/reservationsApi.ts`
- M `FE/src/roles/driver/booking/ReservationCheckout.tsx`
- M `FE/tests/driver-reservation-api.test.cjs`
- M `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`
- M `docs/03-design/api/reservation-facility-dependency-api-design.md`
- M `docs/03-design/api/reservation-first-slice-api-design.md`
- M `docs/04-testing/reports/SPARK-273-deployment-checklist.md`
- M `src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/ReservationDependenciesController.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReadBookingFactsHandler.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReadBookingFactsQuery.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReservationDependencyHandlers.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Domain/Entities/ReservationDependency.cs`
- M `src/Services/OperationService/SmartParking.OperationService.API/Controllers/ReservationBookingController.cs`
- M `src/Services/OperationService/SmartParking.OperationService.API/Controllers/ReservationRequestsController.cs`
- M `src/Services/OperationService/SmartParking.OperationService.API/Middleware/ApiErrors.cs`
- M `src/Services/OperationService/SmartParking.OperationService.API/Middleware/ReservationExceptionHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.API/OperationHost.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdmitReservationCommand.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdmitReservationHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdmitReservationValidator.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdvanceFacilityDependencyHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdvanceReservationAuthorizationHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingContracts.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingReviewHandlers.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingWorkflowContracts.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CreateReservationRequest.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationCommercialOwner.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationFacilityOwner.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationRequestRepository.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProgressReservationHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordAccountAccessDecisionCommand.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordAccountAccessDecisionHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationWorkFailureHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Domain/Entities/ReservationRow.Booking.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationFacilityDependency.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationRequest.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationTerms.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/InfrastructureDependencyInjection.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/AccountAccessDecisionConsumer.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/QuoteResponse.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/QuoteSelection.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationAuthorizationWorker.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFacilityClient.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationMessaging.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationOwners.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/PersistenceDependencyInjection.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationFacilityDependencyRepository.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationRequestRepository.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationTermsRepository.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/ReservationDbContext.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/OccupancyProjectionRepositoryTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/PostgresStructureWorkflowTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationAdmissionRuleTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationAvailabilityTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationCreationLifecycleTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationEvaluationCheckpointTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationFacilityDependencyTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationAdmissionBranchTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationCommercialClientTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationHistoryTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationSagaTransportTests.cs`
- M `tests/Services/SmartParking.UserService.Tests/ServiceLocalAccountAccessContractTests.cs`
- M `tests/frontend/reservation-happy-path.test.cjs`
- A `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/DependencyIntentValidator.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PreviewReservationPriceHandler.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PreviewReservationValidator.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFactsPublisher.cs`


## Checkpoint C v0.7 implementation review — 25 November 2026

**C IMPLEMENTATION COMPLETE — MANUAL ACCEPTANCE PENDING.** This entry supersedes earlier C proposals and preliminary evidence. B4 remains accepted. Local branch `feature/SPARK-273-driver-book-parking-ahead-of-arrival` and its local origin tracking ref both point to `31a66a24964b3782643e98789980f05d95e52875` at recovery. The accepted tracking baseline was `2756ef707f3c8caa89594092389f65deb850f104`, two commits behind this HEAD. The index was empty. The following inventory excludes the user's router, SPARK-243 session and untracked coding instructions.

### Review units and handoffs

| Unit | Implementation, ownership and review focus |
|---|---|
| Payment | The generic writer rejects RESERVATION before idempotency lookup for every order type. Reviewed creation validates the persisted immutable quote, Account and binding under transaction-scoped locks and unique reservation/quote indexes. Positive first creation at H fences. True zero creates a paid zero order, settled invoice and directed receipt in one transaction after valid admission, including after T. Exact replay preserves identity. Two owner-scoped reads expose readiness and return linkage. Verify deployed broker access and service-signed proof reads. |
| Operations admission | The existing three-branch Saga and guarded whole-interval decision atomically persist either a named-slot PENDING_PAYMENT hold with H and HOLD_CREATED, or a CONFIRMED zero commitment, no H, original time and unique confirmation effect. Both commit the order command through the existing EF outbox. A zero deposit requires explicit validated amounts and coverage. Ordinary provisioning acknowledgements, retries and intermediate zero acceptance have been retired. Hold expiry and admission timing remain. |
| Operations settlement and lifecycle | The existing shared PaymentSucceededV1 establishes positive order and collection identity in the first atomic entitlement decision. Before H the protected claim stands subject to independent invalidation. Between H and T, reacquisition considers the original slot, accepted buffer and current occupancy projection. At or after T a first settlement cannot grant entitlement. A verified denial stages one obligation using the original collection. A genuine zero receipt only links two financial IDs under guards. Independent zero cancellation evidence works in either ordering. Only paired, first financial linkage on an already-confirmed zero booking gets the narrow structure-eligibility exception. |
| Gate departure | Reserved check-in creates a distinct physical session ID. The pre-C reservation checkout caller supplied its reservation ID as Payment sessionId; the shared PARKING_SESSION event could miss the visit. Both departure paths now send the physical session ID, retaining their previous business idempotency keys. A pre-existing financially misbound order produces the existing conflict under its original key. Such records require owner review and were not modified. |
| Facility | Retain signed slot metadata and eligibility, physical site locking, occupancy facts and structural edit responsibilities. The former token repository, reverse workflow, retry and token schema are retired. The retained slot-read logic and physical site guard have dedicated names. |
| Frontend | The existing authenticated SignalR group carries a presentation hint. Frontend subscribes before the two owner reads, fences older responses and recovers after reconnect. Positive checkout needs matching unexpired H. Return navigation resolves the Payment order before Operations settlement. Zero confirmation works with both financial IDs null. History conditionally displays the genuine zero receipt ID. Historic order return retains the existing own-request lookup for legacy records. |
| Schema and contracts | Review the three owning SQL initializers with the corresponding EF mappings. They cover terminal CONFIRMED admission, permanent INVALIDATED, null zero H, joint zero IDs, protected claim/identity constraints, and zero orders with null expiry. Reviewed quote version, order-provisioning and Facility token storage are removed. Historical terms, collections, refund obligations and financial records are retained. No populated database migration or reset was executed. |
| SPARK-244 and later work | Reviewed collection readers must accept a null termsVersion and bind by quote, order and collection identity. Independent collections and reconciliation HTTP remain available. The verified PaymentTransactionId is the collection ID. SPARK-244 owners retain responsibility for independent cancellation and financial workflow acceptance. D timing replacement, E's later integration scope and D08 affected-slot invalidation/reallocation remain separate. |

See the [current Payment contract and queue handoff](../../../docs/05-project-management/handoffs/SPARK-273%20%E2%80%94%20Reservation/2026-11-19-SPARK-273-payment-authority.md#checkpoint-c-v07-owner-contract-25-november) and the [manual startup, preflight and acceptance guide](../../../docs/04-testing/postman/SPARK-273-manual-test-guide.md#7-manual-checkpoint-c-acceptance).

### Execution evidence

| Classification | Command or scenario | Observed result |
|---|---|---|
| Previously verified | `dotnet test tests/Services/SmartParking.PaymentService.Tests --no-restore --nologo -m:1` | Latest log `spark273c-payment-evidence.log`: 281 passed, 0 failed, 0 skipped. Earlier counts were 279 and 280. Additional tests cover the exact H fence using a controlled clock and late zero order/invoice/outbox rollback using real PostgreSQL, then simultaneous redelivery. |
| Previously verified | `dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --nologo -m:1` | Latest log `spark273c-operations-evidence.log`: 103 passed, 0 failed, 0 skipped. The initial paired timeout (99/100) came from a shared test Payment outbox with intentionally disabled delivery. A separate fixture database removed that interference (102/102). The last added case proved denial and one disposition after T. |
| Previously verified | `dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --nologo -m:1` | `spark273c-Facility.log`: 251 passed, 0 failed, 0 skipped on disposable fixtures. Combined latest backend results: 635 passed, zero failures and skips. Recorded warnings include NU1900 (vulnerability feed unavailable), xUnit1031 and CS9107. |
| Previously verified | Paired signed HTTP and real RabbitMQ/PostgreSQL | A noncharging fixture webhook produced a genuine Payment collection and shared settlement. The reverse read returned the order before Operations processed settlement. The paired test checks foreign and unauthenticated reads, then receives the shared event and commits the outcome. Distinguish fixture gateway behavior from merchant acceptance. SignalR transport regressions exercised owned groups and reconnect using test authentication. |
| Previously verified | Four normal API processes, fresh service databases, RabbitMQ, real Driver login/JWKS | A registered CAR and accepted quote reached positive admission and Payment-owned readiness/return lookup with Operations order ID still null. An effective zero tariff reached direct confirmation followed by actual zero financial linkage. This run did not charge a provider. Fixture broker credentials were local to the disposable vhost. Deployment permissions still need owner verification. |
| Previously verified | `node --test tests/frontend/reservation-happy-path.test.cjs tests/frontend/payment-checkout.test.cjs tests/frontend/request-scheduling.test.cjs` and `npm --prefix FE run build` | 22 passed, 0 failed, 0 skipped. These are controlled client regressions. Vite built 1,353 modules with chunk-size and ineffective dynamic-import warnings. The resume changed only the conditional receipt label in the frontend. |
| Newly verified | `dotnet test tests/Services/SmartParking.OperationService.Tests --no-build --no-restore --nologo --filter FullyQualifiedName~DepartureUsesPhysicalSessionAndPreservesItsExistingRetryKey` | 2 passed, 0 failed, 0 skipped. Reserved and walk-in preparation sent the actual session ID and preserved their respective retry keys. The initial build succeeded; its sandboxed test host timed out before execution. A single no-build run of the same filter completed in 633 ms outside the sandbox. No services or databases were started. |
| Newly verified | Git status, revision comparison, worktree inventory, `git diff --check`, owning contract byte comparison, scoped retired-symbol search, Postman JSON/script syntax | Matching copies of four messages and the endpoint-address file. The two Postman collections parsed, including 76 Payment and 33 reservation scripts compiled in async context. Environment JSON parsed. No retained production references found for the removed reviewed version or acknowledgement paths. |
| Blocked | `FE/node_modules/.bin/tsc.cmd --noEmit -p FE/tsconfig.json` | Exit 1. Installed TypeScript library targets lack replaceAll/hasOwn in two unrelated assistant modules. Vitest, Testing Library and MSW declarations are missing in existing tests. No errors in touched C files after correcting the payment-return lookup type. No dependencies installed. |
| Requires manual verification | Customer UI, QR, real notification delivery/reconnect, payment return, history, gate, deployment permissions, supported provider test mode | Use section 7 of the manual guide and Postman 04.4, 05.1, 05.2 and 06.1. An earlier headless attempt could not access browser session storage. No browser pass is claimed. Provider test capability depends on the operator's environment. |
| Not executed on resume | Service suites, browser workflows, Postman requests, provider charges or production acceptance | Existing backend evidence was reused. No full-solution result is claimed for C. |

### Temporary infrastructure and release considerations

The recovery inventory found no remaining containers named `spark273c-verify-pg` or `spark273c-verify-mq` and no matching fixture API, Vite or headless Edge processes. No temporary Edge profile matching `spark273c-edge-*` remained in the user's temp directory. The task-specific logs and `%TEMP%\spark273c-full-check` remain; the directory includes development-only key material. Keep them local. For cleanup after review, list `Get-ChildItem $env:TEMP -Filter 'spark273c-*'` and remove only individually verified task artifacts. Existing frontend build output under `FE/dist` is generated and excluded from staging. No test packages, virtual environment or development database changes were needed on resume. Use newly initialized C schemas for manual acceptance. An existing populated deployment needs a separately coordinated cutover. A missing order or a retrying technical fault remains unknown until Payment commits a result; the cutoff fence is a committed closure.

### Proposed staging inventory

Exact unstaged C paths grouped by review unit (123 modified, 41 added and 47 deleted). A denotes a new path, M an edit and D a deletion. Git currently exposes logical moves as separate additions and deletions, including the Facility slot reader/physical guard extraction and the replacement of the Operations provisioning worker by the retained hold-expiry worker. The two changes to existing user-owned files and the user's untracked instructions are excluded. Suggested atomic commit: `feat(reservations): settle reviewed bookings and confirm zero deposits at admission`.

#### Payment order, checkout, collection and disposition

- M `scripts/database/microservices/04-payment-pricing-service-db.sql`
- M `src/Services/PaymentService/SmartParking.PaymentService.API/Controllers/InternalReservationOrdersController.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.API/Controllers/PaymentsController.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.API/Controllers/ReviewedReservationQuotesController.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Common/Interfaces/Persistence/IPaymentOrderRepository.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Common/Interfaces/Persistence/IReservationQuoteRepository.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Contracts/ReservationPayments/EnsureReservationOrderV1.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Contracts/ReservationPayments/RequestReservationDispositionV1.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Contracts/ReservationPayments/ReservationCheckoutChangedV1.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Contracts/ReservationPayments/ReservationPaymentEndpoints.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Contracts/ReservationPayments/ReservationZeroReceiptIssuedV1.cs`
- D `src/Services/PaymentService/SmartParking.PaymentService.Application/DTOs/Reservations/EnsureReservationDepositOrderRequestDto.cs`
- D `src/Services/PaymentService/SmartParking.PaymentService.Application/DTOs/Reservations/EnsureReservationDepositOrderResponseDto.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/DTOs/Reservations/VerifiedCollectionDto.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/IReservationFinancialNotifications.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/IssueReviewedQuoteHandler.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReadReservationCheckout.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReadReservationCheckoutHandler.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReadReviewedQuote.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReadReviewedQuoteHandler.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/RecordZeroDisposition.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/RecordZeroDispositionHandler.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/RequestReservationDisposition.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/RequestReservationDispositionHandler.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReservationCheckoutState.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ReviewedQuoteProof.cs`
- D `src/Services/PaymentService/SmartParking.PaymentService.Application/Reservations/ZeroQuoteSelection.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Usecase/CreatePaymentOrder/CreatePaymentOrderCommandHandler.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Usecase/Reservations/Commands/EnsureReservationDepositOrder/EnsureReservationDepositOrderCommand.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Usecase/Reservations/Commands/EnsureReservationDepositOrder/EnsureReservationDepositOrderCommandHandler.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Usecase/Reservations/Commands/EnsureReservationDepositOrder/EnsureReservationDepositOrderCommandValidator.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Application/Usecase/Reservations/Queries/GetReservationCollections/GetReservationCollectionsQueryHandler.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Domain/Entities/ReservationQuote.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/InfrastructureDependencyInjection.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/Messaging/EnsureReservationOrderConsumer.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/Messaging/ReservationDispositionConsumer.cs`
- A `src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/Messaging/ReservationFinancialNotifications.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Persistence/Configurations/ReservationQuoteConfiguration.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Persistence/Outbox/PaymentOutboxRegistration.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Persistence/Repositories/PaymentOrderRepository.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Persistence/Repositories/ReservationQuoteRepository.cs`
- M `src/Services/PaymentService/SmartParking.PaymentService.Persistence/Repositories/UnitOfWork.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/Application/CreatePaymentOrderCommandHandlerTests.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/Application/EnsureReservationDepositOrderCommandHandlerTests.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/Application/ReviewedPaymentSettlementTests.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/Persistence/ReviewedOrderDatabaseTests.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/Persistence/ReviewedSettlementDatabaseTests.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/TestDoubles/FakePaymentOrderRepository.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/TestDoubles/FakeReservationQuoteRepository.cs`
- M `tests/Services/SmartParking.PaymentService.Tests/TestDoubles/FakeUnitOfWork.cs`
- A `tests/Services/SmartParking.PaymentService.Tests/TestDoubles/RecordingReservationNotifications.cs`

#### Operations admission, entitlement, linkage and reconciliation

- M `src/Services/OperationService/SmartParking.OperationService.Application/Common/Interfaces/Services/ICheckoutPaymentClient.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/ReservationUseCases.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Clients/CheckoutPaymentClient.cs`
- M `tests/Services/SmartParking.OperationService.Tests/CheckoutReturnUrlTests.cs`
- M `scripts/database/microservices/03b-reservation-operations-service-db.sql`
- M `scripts/database/seeds/demo/06-reservation-history.sql`
- M `src/Services/OperationService/SmartParking.OperationService.API/Realtime/ReservationProgressRelay.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Contracts/ReservationPayments/EnsureReservationOrderV1.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Contracts/ReservationPayments/RequestReservationDispositionV1.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Contracts/ReservationPayments/ReservationCheckoutChangedV1.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Contracts/ReservationPayments/ReservationPaymentEndpoints.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Contracts/ReservationPayments/ReservationZeroReceiptIssuedV1.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AcceptZeroPriceTermsHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdmitQuoteReservationValidator.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdvanceFacilityDependencyHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingContracts.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingView.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/BookingWorkflowContracts.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CommitQuoteHoldHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ConfirmPaidReservationCommand.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ConfirmReservationHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ConfirmZeroPriceReservationCommand.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/DepositOrderRequest.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/DepositOrderResult.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ExpireReservationHoldCommand.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ExpireReservationHoldHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/FacilityBookingFacts.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/FacilityDependencyContracts.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/FacilityDependencyHandlers.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationBookingRepository.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationCommercialOwner.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationFactsPublisher.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationProgressRelay.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationQuoteOwner.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/LinkReservationZeroReceipt.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/LinkReservationZeroReceiptHandler.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/LockReservationBooking.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/LockReservationBookingHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PaymentReservationQuote.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PreviewReservationPriceQuery.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/PricePreview.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProcessReservationHold.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProcessReservationHoldHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProvisionReservationOrderHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/QuoteReservationIntent.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReadOwnReservationProgressHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordReservationDepositCommand.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordReservationDepositHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordReservationDepositValidator.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordReservationPaymentHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireReservationAvailabilityCommand.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireReservationAvailabilityHandler.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireSelectedSlotEvidence.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationConfirmedV1.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationDepositEvidence.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationOrderProvisioning.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationPaymentEvidence.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationPricePreview.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationProgress.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewReservationQuoteHandler.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReviewedReservationQuote.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/VerifiedCollection.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ZeroOrderBinding.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ZeroOrderDecision.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ZeroOrderEvidence.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ZeroPriceAcceptanceRequest.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ZeroQuoteSelection.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Domain/Entities/ReservationRow.Booking.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationFacilityDependency.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationRequest.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/InfrastructureDependencyInjection.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Messaging/PaymentSucceededConsumer.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Messaging/PaymentSucceededV1.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Messaging/ReservationCheckoutChangedConsumer.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Messaging/ReservationPaymentSucceededConsumer.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Messaging/ReservationZeroReceiptIssuedConsumer.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/CollectionItem.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/DisabledReservationFactsPublisher.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/OrderResponse.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFacilityClient.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFacilityDependencyWorker.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationFactsPublisher.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationHoldChangedConsumer.cs`
- A `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationHoldExpiryWorker.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationMessaging.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationOrderProvisioningWorker.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationProgressConsumer.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/UnavailableReservationQuoteOwner.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/PersistenceDependencyInjection.cs`
- D `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationFacilityDependencyRepository.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationRepository.Bookings.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationRepository.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/UnitOfWork.cs`
- M `src/Services/OperationService/SmartParking.OperationService.Persistence/ReservationDbContext.cs`
- D `tests/Services/SmartParking.OperationService.Tests/PaymentAcknowledgementFault.cs`
- M `tests/Services/SmartParking.OperationService.Tests/PlateQuoteReviewTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.CapacityConcurrency.cs`
- M `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.Paired.cs`
- M `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationAdmissionBranchTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationCommercialClientTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationHistoryTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationPlateGuardTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationSagaTransportTests.cs`
- M `tests/Services/SmartParking.OperationService.Tests/ReservationTestSubscription.cs`

#### Facility physical facts and guard retirement

- M `scripts/database/microservices/02-facility-service-db.sql`
- M `src/Services/FacilityService/SmartParking.FacilityService.API/Controllers/ReservationDependenciesController.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.API/FacilityHost.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Application/Common/Synchronization/StructureEditHandlers.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/BookingFacts.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/CheckReservationSlotEligibilityHandler.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/DependencyIntentValidator.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/IReservationDependencyRepository.cs`
- A `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/IReservationSlotReader.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReservationDependencyContracts.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ReservationDependencyHandlers.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Application/Reservations/ResolveReservationSlotHandler.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Domain/Entities/ReservationDependency.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Persistence/OccupancyProjectionRepository.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Persistence/OperatorGateSlotRepository.cs`
- M `src/Services/FacilityService/SmartParking.FacilityService.Persistence/ParkingDbContext.cs`
- A `src/Services/FacilityService/SmartParking.FacilityService.Persistence/PhysicalSiteGuard.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationDependencyGuard.cs`
- D `src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationDependencyRepository.cs`
- A `src/Services/FacilityService/SmartParking.FacilityService.Persistence/ReservationSlotReader.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ApplicationWorkflowTests.cs`
- A `tests/Services/SmartParking.FacilityService.Tests/CapturingReservationFacts.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/EmptyReservationDependencies.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/FacilityStructureEndpointTests.cs`
- D `tests/Services/SmartParking.FacilityService.Tests/FakeBookingRepository.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/OccupancyProjectionRepositoryTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/PostgresStructureWorkflowTests.cs`
- D `tests/Services/SmartParking.FacilityService.Tests/RecordingHandler.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationAdmissionRuleTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationAvailabilityTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationCreationLifecycleTests.cs`
- D `tests/Services/SmartParking.FacilityService.Tests/ReservationDependencyTestDoubles.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationEvaluationCheckpointTests.cs`
- D `tests/Services/SmartParking.FacilityService.Tests/ReservationFacilityDependencyTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/ReservationSlotEndpointTests.cs`
- M `tests/Services/SmartParking.FacilityService.Tests/StructureHoldReleaseTests.cs`
- A `tests/Services/SmartParking.FacilityService.Tests/StructureTestMediator.cs`

#### Driver checkout, return and history

- M `FE/src/lib/paymentApi.ts`
- M `FE/src/lib/reservationProgress.ts`
- M `FE/src/lib/reservationsApi.ts`
- M `FE/src/roles/driver/booking/ActiveBookings.tsx`
- M `FE/src/roles/driver/booking/LiveReservations.tsx`
- M `FE/src/roles/driver/booking/ReservationCheckout.tsx`
- M `FE/src/roles/driver/history/BookingHistory.tsx`
- M `FE/src/roles/driver/payments/PaymentResultPage.tsx`
- M `tests/frontend/reservation-happy-path.test.cjs`

#### API examples, owner handoffs and review evidence

- M `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`
- M `docs/04-testing/postman/PaymentService.postman_collection.json`
- M `docs/04-testing/postman/SPARK-273-Local.postman_environment.example.json`
- M `docs/04-testing/postman/SPARK-273-Reservation-Flow.postman_collection.json`
- M `docs/04-testing/postman/SPARK-273-manual-test-guide.md`
- M `docs/05-project-management/handoffs/SPARK-273 — Reservation/2026-11-09-reservation-frontend-handoff.md`
- M `docs/05-project-management/handoffs/SPARK-273 — Reservation/2026-11-18-SPARK-273-reservation-owner-handoffs.md`
- M `docs/05-project-management/handoffs/SPARK-273 — Reservation/2026-11-19-SPARK-273-payment-authority.md`


## Checkpoint D implementation and verification, 26 November 2026

The user approved the revised D1-D5 inventory, Option C, bounded native retries, retained exhausted jobs, the expiry-only structure exception and isolated durability verification. At the time of this implementation entry, the branch and tracked upstream both resolved to `6edc3ea35514787901529457f17d8128d8414ec5` and the D changes were local and unstaged. See the current Checkpoint E entry below for Git and acceptance status.

| Slice | Implementation and evidence |
|---|---|
| D1 | Three existing Saga branches send one logical command each. Account retains AttemptId, wire attempt 1 and D as its reply cutoff. Database admission time plus the configured validity produces one D. The joined evaluation and local deadline handler enforce distinct outcomes. Structure busy ends admission on the existing progress path. |
| D2 | Quartz 4.5.0 restored for .NET 10. The registration consumer persists the one-shot and durable job before acknowledgment. Registration uses the scoped Operations outbox. A Quartz DI scope runs the local MediatR handler. It commits business state and outgoing effects before job cleanup. The native 1/5/15-second retry sequence, retained job and exact-key redrive passed with the real Quartz library and an in-memory scheduler store. A separate clock-skew regression verified a future wake when the scheduler clock already passed the original deadline. PostgreSQL/RabbitMQ crash recovery remains unverified. |
| D3 | Exact-H handling checks original subject, status, deposit, expected timestamp and database time. ReleaseExpiredHold changes only Status and ActiveClaimSlotId. The per-entry persistence exception retains the site/plate guards and checks database time independently. EF version increment follows validation. Database-backed early, late, duplicate, settlement, cancellation and mixed-mutation tests are present; execution requires an isolated initialized Operations database. |
| D4 | Both polling workers, registrations, worker-only commands/handlers, due-work queries, backoff state, constraints and due index retired. FindForWorkerAsync still serves evaluation and Account result routing. Related static source search found no remaining worker/due-work path. |
| D5 | Collection folder 09 and the existing guide and deployment checklist cover negative admission, SignalR expiry, order state, capacity release, readiness and recovery. The environment example already provides the Postman values. Customer acceptance belongs to the user. |

### Verification ledger

* Prior accepted evidence: A-C's 635 tests and the user's C Postman check. No suite-wide rerun.
* Operations: `dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --filter "FullyQualifiedName~ReservationQuartz|FullyQualifiedName~ReservationAdmissionBranchTests|FullyQualifiedName~ReservationSagaTransportTests|FullyQualifiedName~QuoteBookingDatabaseTests"` produced 14 passes, 30 fixture skips and zero failures. Skips refer to this run's discovery. Later additions to those opt-in fixtures compiled.
* New skew case only: `dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --filter "FullyQualifiedName~SchedulerClockAlreadyPastDeadlineUsesRemainingDatabaseInterval"` produced one additional pass. Earlier verified tests were carried forward.
* Facility test project: `dotnet test tests/Services/SmartParking.FacilityService.Tests --no-restore --filter "FullyQualifiedName~ReservationAdmissionRuleTests|FullyQualifiedName~ReservationCreationLifecycleTests"` produced six passes. Its structure harness still uses the existing UnitOfWork constructor.
* User test project: the normal filtered build encountered unrelated Checkpoint C contract drift in `StructureHttpContractTests.NoopReservationFacts` (EnsureOrderAsync and RequestDispositionAsync). The affected own-read store stub was updated. A temporary copy of the User test project definition compiled only the own-read fixtures and AccountCurrentWorkflowTests against the repository's actual project references. `dotnet test <temp>/spark273-d-user-fixture/FocusedUserTests.csproj` produced eight passes. No UserService production change or repository build exclusion.
* Final builds: `dotnet build tests/Services/SmartParking.OperationService.Tests --no-restore` (including the Operations API) and `dotnet build <temp>/spark273-d-user-fixture/FocusedUserTests.csproj --no-restore` both succeeded with zero errors, 16 and 20 warnings respectively. Warnings included NuGet advisory lookup failures and existing AutoMapper, MessagePack and SignalR dependency advisories. No unrelated packages were upgraded.
* Static verification compared the twelve Quartz table definitions and eight mandatory indexes with upstream v4.5.0, confirmed the absence of destructive DDL in the Quartz section, parsed all four new Postman scripts and compared the rest of the collection to HEAD. The scoped Git whitespace check passed.
* The running deployment initially had zero CHECKING/EVALUATING requests and zero positive unpaid holds. Only the development Operations database and RabbitMQ vhost were available. The isolated transport/quote fixture settings were absent. At the final readiness check the Operations DB and broker containers were stopped. Current live readiness and historical unfinished rows require the checklist queries at cutover. No schema, broker state, deployment, job or customer data was changed by this task.
* Real database transaction isolation, actual interrupted registration/firing, process/cluster failover, broker-down local commit, post-restart redelivery and a database interruption around firing remain unverified. The isolated durability test models the residual-job window; it does not perform a process kill. The exhausted-job redrive and error-queue procedure were not run on development data.

### Operational and manual handoff

Use the existing SPARK-273 deployment checklist, manual test guide and Reservation Flow Postman collection. Before coordinated activation, apply an owner-reviewed compatible Operations schema, verify cluster check-in, registration queue and outbox delivery, and inspect outstanding obligations with admission quiesced. The checklist includes exact-key CLI invocation and error-envelope replay. Ordinary post-H lifecycle progress can lag effective capacity. Exhausted execution needs operator recovery. The CLI lives in the existing Operations API executable and opens no new HTTP endpoint. The extracted User test helpers and HTTP dispatch fixture follow the repository's one-type-per-file rule.

### Exact proposed staging inventory for Checkpoint D


#### Added (14)

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CheckAdmissionDeadlineHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RegisterReservationDeadline.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationAdmissionOptions.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationDeadlineKind.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationDeadlineResult.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/RegisterReservationDeadlineConsumer.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationDeadlineJob.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationQuartzConfiguration.cs`
- `tests/Services/SmartParking.OperationService.Tests/AdmissionHttpDispatch.cs`
- `tests/Services/SmartParking.OperationService.Tests/ReservationQuartzDeadlineTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/ReservationQuartzDurabilityTests.cs`
- `tests/Services/SmartParking.UserService.Tests/OwnReservationReadClock.cs`
- `tests/Services/SmartParking.UserService.Tests/OwnReservationReadFixture.cs`
- `tests/Services/SmartParking.UserService.Tests/OwnReservationReadStore.cs`

#### Modified (40)

- `.env.example`
- `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`
- `compose.app.yml`
- `docs/02-architecture/architecture-decisions/authorization-freshness-and-current-access.md`
- `docs/02-architecture/architecture-decisions/reservation-workflow-target.md`
- `docs/03-design/api/reservation-first-slice-api-design.md`
- `docs/04-testing/postman/SPARK-273-Reservation-Flow.postman_collection.json`
- `docs/04-testing/postman/SPARK-273-manual-test-guide.md`
- `docs/04-testing/reports/SPARK-273-deployment-checklist.md`
- `scripts/database/microservices/03b-reservation-operations-service-db.sql`
- `scripts/database/seeds/demo/06-reservation-history.sql`
- `scripts/run-schema-service.ps1`
- `src/Services/OperationService/SmartParking.OperationService.API/Program.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdmissionMessage.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdmitQuoteReservationHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CheckAdmissionDeadline.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/CommitQuoteHoldHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ExpireReservationHoldCommand.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ExpireReservationHoldHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IAdmissionMessages.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IQuoteAdmissionStarter.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationBookingRepository.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationRequestRepository.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ProcessAdmissionSignalHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationRequest.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/AdmissionMessages.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationAdmissionMachine.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationMessaging.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/UnavailableQuoteAdmissionStarter.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/SmartParking.OperationService.Infrastructure.csproj`
- `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationRepository.Bookings.cs`
- `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationRequestRepository.cs`
- `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/UnitOfWork.cs`
- `tests/Services/SmartParking.FacilityService.Tests/ReservationAdmissionRuleTests.cs`
- `tests/Services/SmartParking.FacilityService.Tests/ReservationCreationLifecycleTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.CapacityConcurrency.cs`
- `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/ReservationAdmissionBranchTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/ReservationSagaTransportTests.cs`
- `tests/Services/SmartParking.UserService.Tests/OwnReservationReadHttpTests.cs`

#### Deleted (6)

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdvanceReservationAuthorizationCommand.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AdvanceReservationAuthorizationHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RecordReservationWorkFailureCommand.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationWorkFailureHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationAuthorizationWorker.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationHoldExpiryWorker.cs`

Excluded user files: `ai/AGENTS.md`, `ai/context/user-coding-instructions.md`, `ai/tasks/active/TASK-SPARK-243-SESSION-20261107.md`, `scripts/seed-site-car-tariff.ps1`.

Suggested commit: `feat(operations): schedule reservation deadlines with Quartz (SPARK-273)`.

## Current checkpoint E audit and handoff — 26 November 2026

Checkpoint C (`6edc3ea35514787901529457f17d8128d8414ec5`) was accepted and manually verified by the user. D was implemented, committed and pushed. Local HEAD and tracked upstream `origin/feature/SPARK-273-driver-book-parking-ahead-of-arrival` both resolve to `3dc3a57322158507a59c4028851f0b4cecc7d162`. The index was empty at entry. Pre-existing modifications to `ai/AGENTS.md`, the SPARK-243 session, and `scripts/seed-site-car-tariff.ps1`, and the untracked `ai/context/user-coding-instructions.md`, are user work. E is current. The user assigned D runtime durability and customer acceptance to the tester. [Tester handoff](../../../docs/04-testing/reports/SPARK-273-checkpoint-e-tester-handoff.md)

### Source audit and findings

Paths below use **Operations** for `src/Services/OperationService` and **Operations tests** for `tests/Services/SmartParking.OperationService.Tests`.

| ID and severity | Source, current callers and impact | Proposed action, assumptions and regression check | Owner and approval |
|---|---|---|---|
| **E1-01 · justified cleanup** | Operations `SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs` implements `IReservationCommercialOwner.ReconcileAsync`. Checked-in production code has no caller. The only other implementation is a test-double method in Operations tests `QuoteBookingDatabaseTests.cs` that appends to an otherwise unread list. The method formerly staged reconciliation via HTTP and validated an acknowledgement. The supported paid-denial and zero-disposition paths send durable `RequestReservationDispositionV1` via the outbox. | Remove that method and its private acknowledgement shape, plus the unused fixture implementation/list. Retain shared preview and proof, `CollectionsAsync` (paired callback rollback/binding evidence and client auth tests), and the Payment endpoints/financial obligation. Low risk within the checked-in Operations call graph. Verify compile and focused disposition tests after approval. Payment owner must assess external usage before considering any server endpoint removal. | Operations, approval required |
| **E2-01 · genuine historical-return defect** | `FE/src/roles/driver/payments/PaymentResultPage.tsx` receives a Payment `HISTORICAL` order and resolves the request via `ReadOwnOrderRequestHandler` and `ReservationRequestRepository.FindOwnByOrderAsync`. The render compares the snapshot's reservation ID with the request ID. For a historical paid return carrying distinct IDs, the authorized snapshot is ignored and a confirmed result can keep saying that it is awaiting confirmation. `ReservationRow.PrepareQuote` uses equal IDs for the reviewed path. SPARK-286 demo history demonstrates distinct ID shape with synthetic orders, so a return test needs an actual paired historical fixture. | Hand off to frontend. Carry Payment's authoritative reservation ID alongside the separately resolved request ID and match the scoped snapshot to that reservation. Cover distinct-ID, reviewed, mismatched and standalone results. Moderate regression risk at return routing and owner isolation. Impact is conditional on offering historical return for populated cutover. | Frontend, with Payment and Operations contract support. Separate approval required for code. |
| **E3-01 · documentation-only** | `docs/03-design/api/reservation-first-slice-api-design.md` still prescribes `quoteVersion` and a confirmation token. Copying its body can fail the strict reviewed POST. The architecture target still routes booking through Facility protection and HTTP order provisioning. The Facility API design includes retired acquire/complete/abort instructions. `LOCAL-SETUP.md` contains an old finalization smoke path. The deployment report already has a correct D section but its historical body and an earlier readiness report can still be reached from setup links. | Put current reviewed contracts and the D cutover section first. Label historical examples and point old entry points to the active handoff. Keep Facility signed slot metadata, historical evidence and decision log entries. Check snippets against controller DTOs and existing collection without runtime calls. Low regression risk, focused on setup and contract consumers. | Operations docs with Facility and Payment review where applicable. Broader edits proposed for approval. |
| **E4-01 · verification blocker** | `tests/Services/SmartParking.UserService.Tests/StructureHttpContractTests.cs` has a stale `NoopReservationFacts` used by its structure harness. It omits two required methods in Operations `IReservationFactsPublisher.cs`. The committed ledger reports a build blocker for the ordinary User test project. | Hand off the fixture repair to User/structure owner. Verify the two missing methods and the fixture's expected call behavior before rebuilding its project. Risk is fixture fidelity. The temporary focused User build supplied narrower evidence. | User/structure, separate approval required for changes |
| **E4-02 · documentation-only evidence gap** | Operations tests `ReservationQuartzDurabilityTests.cs` sends a duplicate, then reads triggers without waiting for evidence that the duplicate was handled. It uses an orderly host stop and a residual-job replay. Its offline branch starts ADO Quartz alone, and redrive calls `TriggerJob` directly. The required infrastructure run remains unexecuted. | Require evidence of both deliveries and the actual crash/outage/CLI boundaries in tester cases I03–I12. A clean fixture run alone leaves those gaps. No infrastructure or business change is proposed for E. | Tester and Operations, handoff authorized |

### Completed or retained by source inspection

- **Admission and deadlines.** `AdmitQuoteReservationHandler` captures authenticated Driver intent and D. `ReservationAdmissionMachine` and owner consumers join one Account, Vehicle and Facility decision. `QuoteEvaluationConsumer` continues to `CommitQuoteHoldHandler` with signed QuoteId proof, same-site canonical plate and named-slot checks, and terminal `STRUCTURE_BUSY` when a live joined evaluation sees the structure hold. `CheckAdmissionDeadlineHandler` fences late progress. The A–D removals cover terms-based creation, anonymous-scope paths, Facility token orchestration, reviewed quote versioning, Account backoff and both polling workers. `FindForWorkerAsync` is used by Account decision routing, joined evaluation and deadline registration. Attempt identity, owner correlation, transport retries, and policy/tariff/coverage revisions remain meaningful.
- **Financial and reader integration.** `CommitQuoteHoldHandler` commits H and order intent with the positive hold, or confirms zero immediately with null H. `EnsureReservationOrderConsumer`, Payment checkout reads, the shared `PaymentSucceededV1`, `RecordReservationPaymentHandler` and `LinkReservationZeroReceiptHandler` cover order readiness, exact binding, pre-H confirmation, ordinary pre-T reacquisition, terminal denial/disposition and asynchronous zero linkage. The own booking handlers and SPARK-286 history accept optional financial IDs, and the scoped SignalR watcher uses connect/reconnect reads and hints. Expiry progress is queued by Operations `UnitOfWork.SaveChangesAsync` from the changed booking. Gate/session settlement has its independently gated `PaymentSucceededConsumer` for `PARKING_SESSION`. The manual guide already records the legacy departure-reference collision and directs it to the owners.
- **Persistence and setup.** The owning `03b-reservation-operations-service-db.sql` and Operations EF mappings keep the request, Saga, financial evidence and Quartz persistence. No remaining worker due query/index or token table was identified. The Payment `is_provisioning_fence` is used by the reviewed order/checkout path for cutoff closure. The Operations historical terms FK, snapshots and legacy request states support old reads and the `06-reservation-history.sql` SPARK-286 demo seed. D updated its request columns. The seed represents historical closed bookings, including a historical zero row, and supplies no evidence for live zero admission. Keep that purpose and use handoff Z01 for live zero. Compose, host runner and application options agree on the 15-second default and 1–90-second override.
- **Activation.** Quartz registration is an outbox intent with a durable endpoint and exact key. The persistent clustered job uses original D/H, local MediatR, bounded retry, durable exhaustion and exact-key operator redrive. Source preserves the expiry-only guard exception. Runtime cutover, fault boundaries and customer acceptance are pending. D08 affected-slot coordination remains with SPARK-244. D09 stays withdrawn.

### Proposed implementation inventory

- **E1, approval requested.** Modify `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationCommercialOwner.cs`, `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs` and `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`. Delete `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/DispositionAcknowledgement.cs`. This removes only the unused reconciliation write and test stub. Verify an Operations build and the existing commercial client and paid/zero disposition regressions, including opt-in guard cases where appropriate. Leave the paired collection lookup available for its recorded purpose.
- **E2.** No Operations production edits proposed. Refer E2-01 to the frontend owner. The smallest separate candidate touches `FE/src/roles/driver/payments/PaymentResultPage.tsx` and `tests/frontend/reservation-happy-path.test.cjs`. Owner approval and a historical fixture are needed to validate the proposed correction.
- **E3.** No schema, seed or runtime configuration edits proposed. For the documentation reconciliation, update `docs/03-design/api/reservation-first-slice-api-design.md`, `docs/03-design/api/reservation-facility-dependency-api-design.md`, `docs/02-architecture/architecture-decisions/reservation-workflow-target.md`, `docs/04-testing/reports/SPARK-273-reviewed-admission-integration.md`, `docs/04-testing/reports/SPARK-273-reservation-workflow-readiness-audit.md` and `LOCAL-SETUP.md`. Keep old decisions and reports identifiable as historical. The scope is the implemented specific-slot contract and its activation instructions, with documentation checks after approval.
- **E4, delivered.** Added `docs/04-testing/reports/SPARK-273-checkpoint-e-tester-handoff.md` and updated this active session and the current guide/checklist entry links. The handoff links the existing Facility/SPARK-244, walk-in and Payment owner records. Tester execution and any fixture repair remain pending.

E verification used source and recorded evidence only. No test, service/container startup, deployment or data operation was performed. The approval choice is whether to apply the small E1 Operations cleanup and E3 documentation reconciliation, or close E with the authorized handoff and retain the dormant method.

## Checkpoint E completion record — 26 November 2026

### Final baseline and scope

- Branch `feature/SPARK-273-driver-book-parking-ahead-of-arrival`; HEAD and upstream remain `3dc3a57322158507a59c4028851f0b4cecc7d162`. No commit or push was made.
- Final index inspection: `git diff --cached --name-only` empty. All changes remain in the working tree.
- Preserved user work: `ai/AGENTS.md`, `ai/tasks/active/TASK-SPARK-243-SESSION-20261107.md`, `scripts/seed-site-car-tariff.ps1`, `ai/context/user-coding-instructions.md`, and the pre-existing Postman guide/checklist changes.
- Applied only the approved E1 cleanup, E2/E4 handoffs, E3 seven-file documentation inventory, and this session record. No frontend production code, schema, seed, runtime configuration, database, broker, service, package, commit, or push was changed.

### E1 and background-worker closure

- Removed unused `IReservationCommercialOwner.ReconcileAsync`, its HTTP implementation, the private `DispositionAcknowledgement` shape/file, and the unread Operations test fixture list/stub.
- Preserved Payment-owned `/internal/reservation-reconciliations`, paired `CollectionsAsync`, paid denial/zero disposition outbox effects, durable EF outbox delivery, MassTransit infrastructure, Quartz hosted service/internal trigger acquisition, occupancy outbox, and all independent allocation/gate/occupancy/checkout/maintenance responsibilities.
- Source-level matrix closure: no reachable `ReservationFacilityDependencyWorker`, `ReservationOrderProvisioningWorker`, `ReservationAuthorizationWorker`, or `ReservationHoldExpiryWorker`; no obsolete hosted-service registrations, worker-only commands, due-work scans, or retry persistence specific to those workers. `FindForWorkerAsync` remains independently used by account decision routing, joined evaluation, and deadline registration.
- No replacement worker scan or polling admission/checkout path was introduced. Runtime durability, crash/outage, actual CLI redrive, populated-schema transition, and customer acceptance remain tester-owned.

### E2/E3/E4 documentation and handoffs

- E2-01 is a frontend handoff only: `docs/05-project-management/handoffs/SPARK-273 — Reservation/SPARK-273-E2-payment-return-frontend-handoff.md`, linked from the handoff README and tester handoff. No `PaymentResultPage.tsx` edit was authorized.
- E3 corrected exactly seven files: the Operations API and Facility API designs, workflow target, reviewed-admission integration report, readiness audit, `LOCAL-SETUP.md`, and `FE/docs/REALTIME_REQUEST_HANDOFF.md`.
- Corrections put current `quoteId`-only, nullable Operations `OrderId`, Payment-owned checkout readiness, immediate zero-deposit coverage confirmation, B4/C/D retirement chronology, and no-recurring-reservation-polling facts first. Historical reports retain original baseline, commands, results, observations, and source references under historical labels with separate dated current-status sections.
- Corrected approved broken handoff links to the `docs/05-project-management/handoffs/SPARK-273 — Reservation/` directory. Current guide/checklist/tester-handoff links were added where needed.
- E4 remains a handoff: `docs/04-testing/reports/SPARK-273-checkpoint-e-tester-handoff.md` with 13 customer/regression and 15 infrastructure cases. The UserService `NoopReservationFacts` blocker remains untouched pending its owner.

### Static verification evidence

- `git -c core.safecrlf=false diff --check`: passed with no whitespace errors; Git emitted only existing LF-to-CRLF normalization warnings.
- Local Markdown target scan over the seven E3 files: `ALL_LOCAL_MARKDOWN_TARGETS_EXIST`. Destination-file existence was verified for every non-HTTP Markdown link in scope.
- Anchor spot-check: `owner-agreement-and-wire-contracts`, `owner-queues-and-broker-trust`, `covered-acceptance-recovery`, `schema-and-rollout`, `verification-totals`, `reproducing-the-checks`, `request-to-confirmation`, and `checkpoint-d-coordinated-cutover-and-recovery` all resolve to existing headings in their target files.
- Final diff review inspected the E1 removals and the seven E3 documentation paths. No stage, commit, push, restore, build, test, package, service, container, database, or broker operation was performed.
- Compilation remains `[UNVERIFIED]` and was not authorized in this turn. Minimal candidate if approved: `dotnet build tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-restore --nologo`.

### Proposed staging inventory (not staged)

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationCommercialOwner.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/ReservationCommercialClient.cs`
- `src/Services/OperationService/SmartParking.OperationService.Infrastructure/Reservations/DispositionAcknowledgement.cs` (deletion)
- `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`
- `docs/02-architecture/architecture-decisions/reservation-workflow-target.md`
- `docs/03-design/api/reservation-first-slice-api-design.md`
- `docs/03-design/api/reservation-facility-dependency-api-design.md`
- `docs/04-testing/reports/SPARK-273-reviewed-admission-integration.md`
- `docs/04-testing/reports/SPARK-273-reservation-workflow-readiness-audit.md`
- `LOCAL-SETUP.md`
- `FE/docs/REALTIME_REQUEST_HANDOFF.md`
- `docs/04-testing/reports/SPARK-273-checkpoint-e-tester-handoff.md` (new)
- `docs/05-project-management/handoffs/SPARK-273 — Reservation/SPARK-273-E2-payment-return-frontend-handoff.md` (new)
- `docs/05-project-management/handoffs/README.md`
- `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`
- Exclude all preserved user work listed in the final baseline.

Suggested commit: `refactor(operations): close checkpoint E cleanup and documentation (SPARK-273)`.
 Historical frontend return and the User test blocker are separate owner work.

## Post-Checkpoint-E optional commercial quota correction — 26 November 2026

### Baseline and approved decision

- Branch `feature/SPARK-273-driver-book-parking-ahead-of-arrival`. HEAD and the local origin-tracking ref both pointed to `d523ce7764419600f86a7dcadbe2d61e35d8efed`, a descendant of the supplied earlier HEAD `003c65950ae770a4fd2a74c1c877558d9620cdaf`. The index was empty. Existing edits in `scripts/seed-site-car-tariff.ps1` were preserved. Unrelated edits appeared in `scripts/seed-demo-site.ps1` during the audit and were preserved around the quota-only hunk.
- The user's Owner-created site passed Account, plate and Facility checks and received `CAPACITY_CONFIGURATION_REQUIRED` with no payment order. The previous mandatory active site/category configuration was approved at the time. The demo supplied it, while the normal Owner, reservation policy and CAR tariff paths supplied no quota row. The current decision supersedes the mandatory site row and physical upper bound. Facility eligibility and Operations named-slot availability establish physical admission independently of the optional commercial ceiling. [Approved amendment](../../../docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md#optional-commercial-quota--26-november-2026)

### Source audit and behavior

| Surface | Checked-in responsibility |
| --- | --- |
| `ReservationAvailabilityRepository.ReadAsync` | Sole production quota read, scoped to tenant/site/category under plate and site guards. It projects at most two active limits, distinguishes duplicate evidence from a successful empty lookup, and lets technical read failures propagate. |
| `ReservationAvailabilityFacts`, `RequireReservationAvailabilityHandler`, `ReservationAvailability.Evaluate` | Facts pass an optional integer to the existing evaluator. The old list, descendant filter, mandatory-row rejection and physical threshold are retired. The existing `CountsQuota` flag continues to isolate the vehicle category while cross-category physical occupancy remains visible. The evaluator counts unique reservation rows and the proposal once across the same effective intervals. A distinct allocation or visit does not add a quota unit. |
| `CommitQuoteHoldHandler` and `RecordReservationPaymentHandler` | The live callers are reviewed admission and late-payment reacquisition. Admission uses the request, Account, plate and site guards before fresh reads and commits the hold and order intent together. The same site lock serializes different-slot admissions against an active quota. Timely confirmation of a valid intact hold returns before current quota evaluation. Late reacquisition uses the same optional limit and treats 503/technical faults as retryable failures rather than definitive entitlement loss. Confirmed/zero-deposit effects, H, and disposition/outbox contracts retain their existing code paths. |
| `ReservationDbContext`, base initializer, demo SQL and runner | The new single table retains ID, tenant/site/category, numeric quota, active flag and timestamps. The nonnegative constraint and unique scope index govern stored values. Compose and the workflow initializer consume the base for fresh databases. Demo SQL inserts explicit fixture rows and its runner verifies them. No checked-in runtime quota writer, Owner management route or public configuration API was found. |
| `site_capacity_pools` | Structure completion updates it, structure safeguards read its commitment counters, the UoW guards relevant writes and site ownership validation may use it as a fallback. No direct discovery reader of the commercial quota table was found. The independent pools and their seeds and constraints are retained. Facility's own physical capacity fields also have independent readers and writers. |

A successful lookup with no active matching quota, including an inactive row, reaches normal slot evaluation. Active zero rejects new quota-bearing reservations. Above-quota count produces `RESERVATION_QUOTA_EXCEEDED`, with equality permitted. Duplicate active rows or a negative persisted quota are indeterminate and use `RESERVATION_QUOTA_CONFIGURATION_INVALID`. Query failure rolls back the affected evaluation and follows the existing retry/deadline flow. [Local schema adoption](../../../docs/02-architecture/database/microservices/03-parking-operations-service-db-docs.md#local-adoption-of-the-reservation-quota-schema)

### Verification and handoff

- Source reference audit, C# syntax and one-type-per-file parsing, PowerShell demo-runner parsing, quota DDL/model/seed alignment, and `git diff --check` passed. The original tariff-script hash matched the end of the turn. Removing the quota-only hunk in memory reproduced the unrelated demo-runner worktree hash.
- Regression source covers optional, inactive and zero quotas, equality/overflow, effective interval and accepted buffer, tenant/site/category isolation, expired and live holds, walk-ins, linked allocation and visit accounting, physical conflict and reconciliation, same-site plate and different-site independence, guarded different-slot concurrency, invalid values, storage read failure, timely settlement and late reacquisition/disposition.
- Compilation, PostgreSQL and broker execution, schema adoption, and customer acceptance are `[UNVERIFIED]`. No build, test, service, container, package, database, or payment operation was run. Use a disposable PostgreSQL Operations database initialized with updated 03b and set `SMARTPARK_QUOTE_TEST_DB` for `QuoteBookingDatabaseTests`. Use the [manual acceptance cases](../../../docs/04-testing/postman/SPARK-273-manual-test-guide.md#owner-created-site-and-optional-quota-acceptance) for the normal Owner-created site and the separately configured fixture. The listed `ai/context/user-coding-instructions.md` was absent in the current checkout and at the supplied prior HEAD.
- An initialized local Operations database must adopt the renamed table before the new binary or demo seed. The documented data-preserving rename stops on any descendant rows. Those rows require separately authorized review and archival/cleanup. No shared or populated database was inspected or altered. Runtime behavior and any out-of-repository readers or writers remain unverified.

### Exact change and proposed staging inventory

The following paths form the quota correction. In `scripts/seed-demo-site.ps1`, select only the quota verification/output hunk. Exclude `scripts/seed-site-car-tariff.ps1` and all unrelated demo runner edits.

**Added**

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/IReservationAvailabilityRepository.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireBookingPermissionCommand.cs`
- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/ReservationAvailabilityFacts.cs`
- `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationQuotaConfig.cs`
- `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.Quota.cs`
- `tests/Services/SmartParking.OperationService.Tests/ReservationQuotaReadFault.cs`

**Modified**

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/RequireReservationAvailabilityHandler.cs`
- `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/AvailabilityDecision.cs`
- `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/ReservationAvailability.cs`
- `src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ReservationAvailabilityRepository.cs`
- `src/Services/OperationService/SmartParking.OperationService.Persistence/ReservationDbContext.cs`
- `tests/Services/SmartParking.FacilityService.Tests/ReservationAvailabilityTests.cs`
- `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.CapacityConcurrency.cs`
- `tests/Services/SmartParking.OperationService.Tests/QuoteBookingDatabaseTests.cs`
- `scripts/database/microservices/03b-reservation-operations-service-db.sql`
- `scripts/database/seeds/demo/03-reservation.sql`
- `scripts/seed-demo-site.ps1` (quota verification/output hunk only)
- `LOCAL-SETUP.md`
- `scripts/database/README.md`
- `docs/01-requirements/business-rules/policy-catalogue.md`
- `docs/02-architecture/api/operation-service/00-api-contract-workflow.md`
- `docs/02-architecture/architecture-decisions/reservation-first-slice-implementation-proposal.md`
- `docs/02-architecture/architecture-decisions/reservation-workflow-target.md`
- `docs/02-architecture/database/data-dictionary.md`
- `docs/02-architecture/database/database-architecture.md`
- `docs/02-architecture/database/microservices/03-parking-operations-service-db-docs.md`
- `docs/03-design/api/reservation-first-slice-api-design.md`
- `docs/04-testing/postman/SPARK-273-manual-test-guide.md`
- `docs/04-testing/reports/SPARK-273-checkpoint-e-tester-handoff.md`
- `docs/04-testing/reports/SPARK-273-deployment-checklist.md`
- `docs/05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md`
- `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md`

**Deleted or replaced**

- `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AvailabilityContracts.cs` (types extracted to individual files)
- `src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/OperationalCapacityConfig.cs` (renamed and simplified)

Proposed commit subject `fix(operations): make named-slot reservation quotas optional [SPARK-273]`. Index remains empty. The session stays active for tester verification.

### Focused verification and closure check — 26 November 2026

- Rechecked `feature/SPARK-273-driver-book-parking-ahead-of-arrival`. HEAD and the local upstream ref both point to `d523ce7764419600f86a7dcadbe2d61e35d8efed`. The index is empty. The 6 added, 26 modified and 2 deleted or replaced paths above match the task inventory. The tariff script and unrelated demo-runner edits matched their earlier hashes. In the demo runner, select only the quota count query and its status message during manual staging.
- `ai/context/user-coding-instructions.md` remains absent. The existing repository instructions continued to apply and no replacement instruction file was created.
- Both authorized no-restore test filters compiled successfully on .NET SDK 10.0.401. Initial sandboxed attempts stopped before discovery. Diagnostics reported access denied to Roslyn's compiler-server pipe. The retry ran with `-m:1 -nr:false -p:UseSharedCompilation=false` outside the sandbox. Package advisory and advisory-feed warnings were reported.
- `ReservationAvailabilityTests` reported 14 passed, 0 failed, 0 skipped. The evaluator evidence covers optional and zero quota, equality and overflow, effective overlap and buffer, category accounting, linked visits and allocations, named-slot conflicts and occupancy reconciliation.
- The `QuoteBookingDatabaseTests` filter with the paired settlement test excluded reported 0 passed, 0 failed, 33 skipped. `SMARTPARK_QUOTE_TEST_DB` was unset, so the fixture skipped at discovery. No database was connected, provisioned, or altered. PostgreSQL quota isolation, different-slot serialization, committed slot/H/outbox evidence, and settlement rollback/retry remain `[UNVERIFIED]`.
- `git diff --check`, untracked-source whitespace, the staging inventory and the user-edit hash checks passed. No implementation changes were needed for the focused verification. The existing acceptance test checks for a persisted H and exactly one order intent; exact H equality between the persisted hold and outbox payload remains a customer evidence point. Schema adoption and manual acceptance remain user-owned. Keep the session active until the disposable PostgreSQL fixtures and manual acceptance pass.

## Approved reviewed payOS correction — 26 November 2026

Branch `feature/SPARK-273-driver-book-parking-ahead-of-arrival`, HEAD and local upstream `d523ce7764419600f86a7dcadbe2d61e35d8efed`. The index was empty. The 35 pre-existing worktree entries include the quota correction and user changes. `ai/context/user-coding-instructions.md` remained absent. The existing instruction hierarchy applies.

- **A — Incoming signatures.** The provider's published HMAC vector proves the prior empty-field omission defect. Incoming webhook canonicalization now uses ordinal keys and invariant integer formatting, preserves empty and null values, and rejects unsupported or repeated fields. Fixed-time verification, outbound signing, provider-status reconciliation and reviewed webhook timestamp formats retain their existing behavior. The original signed callbacks and merchant delivery attempts remain unavailable, so the actual incident's rejection boundary is still open.
- **B — Canonical errors and settlement diagnostics.** Payment uses the ASP.NET exception handler with deterministic mappings and a sanitized fallback. Payment frontend, Operations quote and gate Payment HTTP clients, and fixtures consume `code`. The callback keeps its existing acknowledgement and retry response. Diagnostic stages include request arrival/completion, signature, branch, transfer and binding outcomes, staging, reviewed commit, Operations consumption and the entitlement outcome. No raw callback, secret, bank field or reference is logged. An uncertain commit is identified as unconfirmed.
- **C — Financial SignalR.** The user confirmed agreement from the Payment and affected consumer/topology owners on the exact nullable `SettlementClassification` contract. Only reviewed PENDING-to-PAID settlement sets `REVIEWED_RESERVATION_ORDER_PAID`. Existing publishers are legacy webhook settlement, legacy status reconciliation, cash collection and `PaymentSucceededPublisher`. Existing consumers are Operations session checkout, Operations reservation entitlement and NotificationAudit. Their contracts retain the existing URN and exchange. Older and unknown classification values are ignored by the new independent Operations realtime consumer. The authenticated existing hub sends a scoped financial notice. The frontend gates by Account generation and reservation/order binding, retains paid state over earlier pending responses, and leaves entitlement independent. The new queue requires deployment permission and binding verification.
- **D — Handoff.** Automatic QR preparation stays deferred. The original order `314423683246459` has two distinct 30,000 VND provider transfers and no verified recovery in the historical record. Any replay or recovery needs separate authorization. No runtime payment or application database changes were made for this implementation.

### Proposed staging inventory for the payment correction

Each path below is relative to the directory written in its row. Select only the appended payment correction in the session and the new payment blocks in the API design, manual guide and deployment checklist. Those four paths also include the earlier quota work. Exclude all quota-only paths, `LOCAL-SETUP.md`, `scripts/seed-site-car-tariff.ps1` and the entire mixed `scripts/seed-demo-site.ps1` diff from this payment commit.

| Directory | Modified, added or deleted files |
| --- | --- |
| `src/Services/PaymentService/SmartParking.PaymentService.API/` | `Program.cs`, `Authentication/PaymentAuthChallengeWriter.cs`, `Controllers/InvoicesController.cs`, `Controllers/PaymentsController.cs`, add `Middleware/PaymentExceptionHandler.cs`, delete `Middleware/ExceptionHandlingMiddleware.cs` |
| `src/Services/PaymentService/SmartParking.PaymentService.Application/` | `Common/Interfaces/Ports/PaymentCallbackResult.cs`, `Usecase/ProcessWebhook/ProcessPayOsWebhookCommandHandler.cs`, `Usecase/ProcessWebhook/ProcessPayOsWebhookResult.cs` |
| `src/Services/PaymentService/SmartParking.PaymentService.Domain/` | `Events/PaymentSucceededV1.cs` |
| `src/Services/PaymentService/SmartParking.PaymentService.Infrastructure/` | `Adapters/Outbound/PayOsAdapter.cs`, `Services/PayOsSignatureService.cs` |
| `src/Services/OperationService/SmartParking.OperationService.API/` | `Realtime/ReservationProgressRelay.cs` |
| `src/Services/OperationService/SmartParking.OperationService.Application/Reservations/` | `IReservationProgressRelay.cs`, `RecordReservationPaymentHandler.cs`, add `ReservationPaymentSucceededNotification.cs` |
| `src/Services/OperationService/SmartParking.OperationService.Infrastructure/` | `Clients/CheckoutPaymentClient.cs`, `Messaging/PaymentSucceededV1.cs`, `Messaging/ReservationPaymentSucceededConsumer.cs`, add `Messaging/ReservationPaymentSucceededNotificationConsumer.cs`, `Reservations/PaymentErrorEnvelope.cs`, `Reservations/ReservationCommercialClient.cs`, `Reservations/ReservationMessaging.cs` |
| `FE/src/` | `lib/paymentApi.ts`, `lib/reservationProgress.ts`, `roles/driver/booking/ReservationCheckout.tsx`, `roles/driver/payments/PaymentCheckout.tsx`, `roles/driver/payments/PaymentResultPage.tsx` |
| `tests/Services/SmartParking.PaymentService.Tests/` | `Application/ProcessPayOsWebhookCommandHandlerTests.cs`, `Application/ReviewedPaymentSettlementTests.cs`, `Infrastructure/PayOsAdapterTests.cs`, add `Integration/PaymentExceptionHandlerTests.cs`, `Persistence/ReviewedOrderDatabaseTests.cs`, `Persistence/ReviewedSettlementDatabaseTests.cs` |
| `tests/Services/SmartParking.OperationService.Tests/` | `QuoteBookingDatabaseTests.Paired.cs`, `ReservationSagaTransportTests.cs`, `ReservationTestSubscription.cs` |
| `tests/frontend/` | `payment-checkout.test.cjs`, `reservation-happy-path.test.cjs` |
| Repository documentation | `docs/03-design/api/reservation-first-slice-api-design.md`, `docs/04-testing/postman/SPARK-273-manual-test-guide.md`, `docs/04-testing/reports/SPARK-273-deployment-checklist.md`, `docs/05-project-management/handoffs/SPARK-273 — Reservation/2026-11-19-SPARK-273-payment-authority.md`, `ai/tasks/active/TASK-SPARK-273-SESSION-20261108.md` |

Proposed commit subject `fix(payment): verify payOS callbacks and relay reviewed settlement [SPARK-273]`.

### Verification for the payment correction

The focused suites used restored assets and shared compilation disabled for .NET. Payment's initial sandboxed test host timed out on its loopback connection. Approved loopback execution then succeeded. The first Operations compilation identified a paired fixture that referenced the obsolete middleware. The fixture was updated to use the replacement and the rerun succeeded.

```powershell
dotnet test tests/Services/SmartParking.PaymentService.Tests/SmartParking.PaymentService.Tests.csproj --no-restore --filter 'FullyQualifiedName~PayOsAdapterTests|FullyQualifiedName~ProcessPayOsWebhookCommandHandlerTests|FullyQualifiedName~ReviewedSettlementDatabaseTests|FullyQualifiedName~ReviewedPaymentSettlementTests|FullyQualifiedName~ReviewedOrderDatabaseTests|FullyQualifiedName~PaymentExceptionHandlerTests|FullyQualifiedName~GetPaymentStatusQueryHandlerOutboxTests|FullyQualifiedName~InitiatePaymentCheckoutCommandHandlerTests|FullyQualifiedName~CollectCashPaymentCommandHandlerTests' -m:1 -nr:false -p:UseSharedCompilation=false
dotnet test tests/Services/SmartParking.OperationService.Tests/SmartParking.OperationService.Tests.csproj --no-restore --filter 'FullyQualifiedName~ReservationSagaTransportTests|FullyQualifiedName~QuoteBookingDatabaseTests' -m:1 -nr:false -p:UseSharedCompilation=false
node --test tests/frontend/payment-checkout.test.cjs tests/frontend/reservation-happy-path.test.cjs
node FE/node_modules/typescript/bin/tsc --noEmit -p FE/tsconfig.json
git -c core.safecrlf=false diff --check
```

| Run | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Focused Payment, compiled | 61 | 0 | 10 |
| Focused Operations, compiled | 2 | 0 | 35 |
| Focused frontend | 18 | 0 | 0 |

The disposable PostgreSQL and RabbitMQ settings were unset. The skipped cases leave database settlement/rollback, live broker routing and SignalR delivery unverified. The full frontend type check reports errors outside the edited files, including ES-library targets for assistant modules and missing Vitest, Testing Library and MSW dependencies. The focused frontend tests and the whitespace check passed. Existing .NET advisory and analyzer warnings remain.

Read-only Docker inspection still shows Payment `40d9c00208ae` with image `0a2280e16238…` and Operations `712b4be02736` with image `62a0921a9460…`. Neither image exposes an OCI source revision. This worktree was not deployed. No live payment, replay, provider setting change or incident recovery was performed. Manual acceptance and actual incident resolution remain open.
