# SESSION-20261112: US-D04 Driver Parking History Refactoring (Sprint 3 / SPARK-241)

**Date:** 2026-11-12  
**Jira Issue:** SPARK-241 (Driver Parking History)  
**Story:** [US-D04] Tài xế — Xem lại lịch sử đỗ xe (Driver Parking History)  
**Traceability:** FR-GATE-08, BR-GATE-02, BR-GATE-03, BR-GATE-04, BR-PAY-05, BR-PAY-06, M-04, UC-GATE-02  
**Status:** Completed  

---

## 1. Objectives & Architectural Alignment
- Align with `docs/07-skills/SmartPark-Coding-Skill-v1.0.md`.
- Replace legacy `IReservationGateStore` with `IParkingSessionRepository` (`ListSessionsByAccountAsync`).
- Fail-closed actor extraction: use `[Authorize]` attribute, parse `account_id` or `ClaimTypes.NameIdentifier`, reject spoofable `X-Account-Id` headers or `sub` inference.
- CQRS query pattern: `GetDriverParkingHistoryQuery`, `GetDriverParkingHistoryQueryValidator`, and `GetDriverParkingHistoryQueryHandler` under `Application/Usecase/ParkingSessions/Queries/GetDriverParkingHistory/`.
- Provide automated unit and handler tests for all cases.


## PR #135 backend CI repair · 3 December 2026

The owner approved CI-F01–CI-F05 and isolated full-solution verification. The checkout at `C:\Github\SmarkParkingTesting` started clean on `feature/SPARK-241-driver-parking-session-history`, HEAD `53c15a5b9337ad5c9dc79ab71ad37d093bd6bfec`. The upstream and published feature were `df53e359b73a1626ab80a3c32335e1ac3660c3ed`, 12 commits behind local HEAD. GitHub ran the failed job on `5e61b66cc9675ca01e91ed2fb0770d60a62fb9b9`. A fresh read of the published refs confirmed develop at `0fea178b79ad6fab0a8960d7f8dbaa9874a3a16c`, six commits beyond `e9b66203fd992f3d42c8ac2f74259e4209b43d08`. Local HEAD contains the frontend and database integration from those six commits. Its divergence from develop was 28 ahead and zero behind. [Failed job](https://github.com/Quangthm/Mock-Project-Smart-Parking/actions/runs/47050735209/job/144061715948)

| Finding | Test infrastructure change |
|---|---|
| CI-F01 | The cancellation repository explicitly throws if a caller requests internal history. The production repository and Facility gate fake already implemented the interface. |
| CI-F02 | Five Facility factories select Testing and an ephemeral 2048-bit Operations RSA public PEM. An empty path prevents a key file from overriding the fixture PEM. Existing token-signing fixtures retain their paired keys. |
| CI-F03 | Five User hosts supply restricted synthetic broker credentials from local configuration. Composition fixtures build without starting the bus, and the HTTP fixtures retain their hosted-service overrides. Turnstile builds with isolated configuration in each environment under test. |
| CI-F04 | All six structure cases share one TestServer with HTTPS Facility and Payment origins, 60-second discovery age, five-second skew, synthetic issuer/audience/JWKS settings, a generated RSA public PEM and synthetic broker values. Final container configuration replaces persistence and publication with the existing fakes and removes background workers. |
| CI-F05 | PayOS tests use synthetic credentials in production broker registration and exercise the counting outbound handler without starting a bus. Payment DI resolution uses the registered in-memory transport. |

Operations compilation exposed additional host prerequisites. The Operations HTTP fixtures use the same isolated discovery, key and messaging prerequisites. Realtime uses its loopback authority for actual hub scope requests. Historical-location authorization uses its local signing-key fixture. Missing-JWT tests retain their missing-trust inputs and all assertions.

### Focused verification

Windows .NET SDK 10.0.401. Child processes received an allowlist of Windows runtime variables, an isolated profile, CLI home, AppData and user-secrets directories, and the installed NuGet package cache. The allowlist omitted SmartPark settings, connection strings and opt-in integration variables. The gated Payment PostgreSQL fixture checks its opt-in variable before its root `.env` fallback. Existing developer files stayed in place. Package restore used the normal NuGet feed. During the first Structure run, Quartz attempted to resolve `unused.invalid` and failed before connecting. Moving worker removal to final container registration eliminated the attempt and all six cases passed.

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --filter "FullyQualifiedName~Cancellations"
dotnet test tests/Services/SmartParking.FacilityService.Tests --filter "FullyQualifiedName~AdminFacilityDirectoryEndpointTests|FullyQualifiedName~DiscoveryCatalogueTests|FullyQualifiedName~FacilityStructureEndpointTests|FullyQualifiedName~OperationalLayoutEndpointTests|FullyQualifiedName~ResourceAvailabilityClientAndCompositionTests"
dotnet test tests/Services/SmartParking.UserService.Tests --filter "FullyQualifiedName~AccessRevocationCompositionTests|FullyQualifiedName~AuthorizationScopeTests|FullyQualifiedName~JwtJwksTests|FullyQualifiedName~RequestSizeTests|FullyQualifiedName~TurnstileVerifierTests|FullyQualifiedName~StructureHttpContractTests"
dotnet test tests/Services/SmartParking.PaymentService.Tests --filter "FullyQualifiedName~PayOsAuthorityHardeningTests|FullyQualifiedName~DependencyInjectionTests"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --filter "FullyQualifiedName~StructureHttpContractTests"
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --filter "FullyQualifiedName~DisabledAdmissionReturns503|FullyQualifiedName~OperationHost_WithoutJwt|FullyQualifiedName~HistoricalLocationTests.PublicRoute|FullyQualifiedName~RealtimeMonitoringHubTests|FullyQualifiedName~RealtimeSharedHubTests"
```

| Focused run, in command order | Passed | Failed | Skipped |
|---|---:|---:|---:|
| Cancellation after compilation repair | 25 | 1 | 0 |
| Facility | 62 | 0 | 0 |
| User including initial Structure registration | 96 | 6 | 0 |
| Payment | 8 | 0 | 0 |
| Structure after final container registration | 6 | 0 | 0 |
| Additional Operations host checks | 11 | 3 | 0 |


The first solution run after the Structure correction exposed an unrelated isolation problem. Three NotificationAudit factories set `RabbitMQ:UseInMemory` in an app-configuration callback, after infrastructure registration selected a transport. The log recorded refused AMQP authentication at localhost. Moving the same setting to `IWebHostBuilder.UseSetting` made it available during registration. The focused command below passed 76 tests with a synthetic non-routable broker hostname as a backstop. Its log recorded the in-memory loopback transport and zero RabbitMQ connection failures. The final full suite used the standard isolated environment without this backstop.

```powershell
dotnet test tests/Services/SmartParking.NotificationAuditService.Tests --no-restore --verbosity normal --filter "FullyQualifiedName~AdversarialMilestone3ChallengeTests|FullyQualifiedName~ApiSecurityAndRoutingIntegrationTests|FullyQualifiedName~NotificationMilestone3AdversarialTests"
```

### Changed-file inventory

All changes are unstaged. The two files marked A are new. The session filename retains its original SPARK-217 prefix and identifies SPARK-241 in its title and Jira field.

```text
M	ai/tasks/completed/TASK-SPARK-217-SESSION-20261109-driver-parking-history.md
M	tests/Services/SmartParking.FacilityService.Tests/AdminFacilityDirectoryEndpointTests.cs
M	tests/Services/SmartParking.FacilityService.Tests/DiscoveryCatalogueTests.cs
M	tests/Services/SmartParking.FacilityService.Tests/FacilityStructureEndpointTests.cs
M	tests/Services/SmartParking.FacilityService.Tests/OperationalLayoutEndpointTests.cs
M	tests/Services/SmartParking.FacilityService.Tests/ResourceAvailabilityClientAndCompositionTests.cs
M	tests/Services/SmartParking.NotificationAuditService.Tests/Adversarial/AdversarialMilestone3ChallengeTests.cs
M	tests/Services/SmartParking.NotificationAuditService.Tests/Integration/ApiSecurityAndRoutingIntegrationTests.cs
M	tests/Services/SmartParking.NotificationAuditService.Tests/Integration/NotificationMilestone3AdversarialTests.cs
M	tests/Services/SmartParking.OperationService.Tests/Cancellations/CancellationTestHarness.cs
M	tests/Services/SmartParking.OperationService.Tests/Cancellations/ReservationCancellationsHttpPipelineTests.cs
M	tests/Services/SmartParking.OperationService.Tests/HistoricalLocationTests.cs
M	tests/Services/SmartParking.OperationService.Tests/PassPlans/PassPlanHttpPipelineTests.cs
M	tests/Services/SmartParking.OperationService.Tests/RealtimeHubTestHarness.cs
M	tests/Services/SmartParking.OperationService.Tests/RealtimeMonitoringHubTests.cs
M	tests/Services/SmartParking.OperationService.Tests/ResourceAvailability/ResourceAvailabilityHttpTests.cs
M	tests/Services/SmartParking.PaymentService.Tests/Authentication/UserJwtAuthenticationTests.cs
M	tests/Services/SmartParking.PaymentService.Tests/Integration/DependencyInjectionTests.cs
M	tests/Services/SmartParking.PaymentService.Tests/PayOsAuthorityHardeningTests.cs
M	tests/Services/SmartParking.UserService.Tests/AccessRevocationCompositionTests.cs
M	tests/Services/SmartParking.UserService.Tests/AuthorizationScopeTests.cs
M	tests/Services/SmartParking.UserService.Tests/JwtJwksTests.cs
M	tests/Services/SmartParking.UserService.Tests/RequestSizeTests.cs
M	tests/Services/SmartParking.UserService.Tests/StructureHttpContractTests.cs
M	tests/Services/SmartParking.UserService.Tests/TurnstileVerifierTests.cs
A	tests/Services/SmartParking.FacilityService.Tests/FacilityHttpTestTrust.cs
A	tests/Services/SmartParking.OperationService.Tests/OperationsHttpTestInfrastructure.cs
```

The source diff is confined to test projects. Production code, runtime configuration, package references and workflows match HEAD. The continuation below records the approved expectation changes.

### Full-solution verification

```powershell
dotnet restore SmartParking.slnx
dotnet build SmartParking.slnx --no-restore --nologo
dotnet test SmartParking.slnx --no-restore --verbosity normal --logger trx --results-directory TestResults
```

### Continuation after interruption

Recovered entry and exit branch and upstream are the same as above. Entry had 22 unstaged tracked changes and two new test helpers. The latest published develop and feature tips were independently read again with `git ls-remote`. The existing passed solution restore still applies because the changes are confined to C# tests and this session. Local ignored logs are in `.cache/ci241-53c15a5/`. The initial focused Facility, User broker, Structure, PayOS and NotificationAudit evidence above was retained without repeating the unchanged focused suites.

| Recovered state | Disposition |
|---|---|
| CI-F01–F05 and NotificationAudit | Implemented. Prior logs verified the compilation repair and affected fixture behavior. NotificationAudit's 76-test run followed its factory edits. |
| Earlier adjustment to Kestrel ordering | Partial. The last interrupted full run failed because `UseUrls` wrote a value after clearing all providers. Both hosts now clear configuration, install the synthetic memory provider, then set the ephemeral loopback URL. |
| Operations security expectations | Outstanding on entry. The prior tests expected retired admission or optional bearer trust. Current controller and startup contracts justify the expectation changes below. |
| Other previously intermittent failures | Earlier full log records two five-second test synchronization timeouts, a discovery response deadline and an unavailable Payment test JWKS. The focused rerun exercised the concurrency and discovery cases with original limits. Payment now serves its fixture JWKS through the named client's in-process TestServer handler. The JWT remains RSA-signed and follows the same validation and account checks. |

`ReservationCancellationsController`, `ReservationRequestsController` and `PassSubscriptionsController` require an authenticated driver. The cancellation and pass-plan fixtures now verify 401 and the authentication envelope for anonymous requests. The configured pass-plan host still exercises health, purchase, reservation creation, list/status, owner routes and freeze protection. The approved SPARK-272 cutover registers admission normally.

`ConsumerAuthenticationRegistration.AddConsumerAuthentication` requires issuer, audience and a trusted JWKS URL at startup. The realtime suite now asserts the exact startup exception for missing trust. A separate test keeps the HTTP 503, WebSocket rejection and zero scope calls when the configured JWKS endpoint is unavailable. The resource-availability routing test separately exercises a missing credential (401 with no JWKS access) and a bearer token with an unavailable key source (503 with a JWKS lookup). Existing scope, signature, concurrency, financial and history assertions still run.

New focused commands:

```powershell
dotnet test tests/Services/SmartParking.OperationService.Tests --no-restore --filter "FullyQualifiedName~RealtimeMonitoringHubTests|FullyQualifiedName~AnonymousCancellationStatusRequiresDriverAuthentication|FullyQualifiedName~ConfiguredOperationHostChallengesAnonymousPassAndReservationRequests|FullyQualifiedName~RoutingKeepsAliasesSeparateAndExistingRoutesReachable|FullyQualifiedName~IssuedFine_CompetingWriterReloadsAfterGuard|FullyQualifiedName~MeasuresMaximumSerializedPayloadAndRejectsOverflowBeforeSuccess"
dotnet test tests/Services/SmartParking.UserService.Tests --no-restore --filter "FullyQualifiedName~RequestSizeTests"
dotnet test tests/Services/SmartParking.PaymentService.Tests --no-restore --filter "FullyQualifiedName~DevelopmentPolicyScheme_RoutesRealJwt"
```

Focused verification passed 27 Operations cases, five User request-size cases and one Payment JWT case. Full solution restore was reused (exit 0), full Debug build exited 0 with 31 warnings and zero errors, and the exact CI test command exited 0 in 4m 44s on Windows. Counts use the seven TRX paths emitted by this invocation.

| Test project | Passed | Failed | Skipped |
|---|---:|---:|---:|
| SmartParking.Architecture.Tests | 12 | 0 | 0 |
| SmartParking.FacilityService.Tests | 398 | 0 | 38 |
| SmartParking.IoTService.Tests | 624 | 0 | 7 |
| SmartParking.NotificationAuditService.Tests | 282 | 0 | 0 |
| SmartParking.OperationService.Tests | 418 | 0 | 76 |
| SmartParking.PaymentService.Tests | 558 | 0 | 23 |
| SmartParking.UserService.Tests | 499 | 0 | 73 |
| Total | 2791 | 0 | 217 |

The existing gates account for the skips: isolated PostgreSQL schemas, paired database/broker vhosts, broker delivery and disposable crash/recovery fixtures. The skipped count per project matches the preceding combined run. No new skips. The final log recorded in-memory transports and no AMQP URI, broker login refusal, Quartz connection failure or port-binding collision. Parallel execution remained enabled. The terminal test run used an allowlisted child environment without a transport override. No source edits followed it. Logs are local command evidence, not a network capture. Production integration, sustained-load latency and Linux GitHub Actions remain unqualified.

Exit has 25 modified tracked files and two new test helpers, all unstaged, with the same HEAD and upstream. The local feature already includes the observed published develop. Manual publication and a green GitHub Actions run on the resulting PR merge checkout are outstanding.

Suggested commit: `test(ci): align backend fixtures with required service configuration [SPARK-241]`. Supply synthetic trust and messaging settings, isolate HTTP hosts and broker transport, and cover startup rejection and request-time authorization after configuration retirement.
