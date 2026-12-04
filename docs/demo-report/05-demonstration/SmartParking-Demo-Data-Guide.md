# Demonstration dataset and startup

**Application release** `2b6331cd9b7965bd081f1328eda371247884b31d`. Use the [MVP seed guide](../../04-testing/SmartParking-MVP-Seed-Demo-Guide.md) for the fixture ledger, service-by-service verification, exact synthetic identities and troubleshooting. Its cited compatibility revision and offline expectations are historical evidence. The following instructions are for the authorized rehearsal operator. No databases, seed commands or runtime services were exercised for this submission.

## 1. Select and prepare the environment

1. From the repository root, run `git rev-parse HEAD`. Record the deployed image/build, local clock and offset, intended Compose project and existing fixture reference time. Get approved local logins and provider configuration privately from the environment owner.
2. Use Docker Desktop with Linux containers, Compose v2, PostgreSQL 16 and the service-owned schemas. For the seed use PowerShell **7.6+ Core hosted on .NET 10+**, the .NET 10 SDK and matching build outputs. For a host frontend use the Node/npm versions in Local Setup. An active, unrestricted development Admin must already exist.
3. Use `.\setup.ps1` only for the intended standard development environment, following its prompts and preserving existing volumes. For a separately named disposable project use the seed guide’s provisioning procedure, six project-owned database volumes and unused loopback ports. The standard Docker app runner targets the default `smartpark-schema_default` network. Confirm where every service connects before trusting the demo.
4. Provision shared JWT trust, inter-service signing, configured origins and TLS, broker vhost/identities, durable bindings and outbox consumers per Local Setup. Check mail and bot challenge for registration, map/media loading, Payment mode and verified callbacks, notification delivery and any enabled assistant provider/read flags. Keep private values out of notes and slides. [Local setup](../../../LOCAL-SETUP.md) · [Reservation setup and troubleshooting](../../04-testing/postman/SPARK-273-manual-test-guide.md)

## 2. Prepare, apply or rebaseline the fixture

Run these commands in separate stages. First build the assemblies the seed actually uses and inspect its offline preview.

```powershell
dotnet restore .\SmartParking.slnx
dotnet build .\src\Services\OperationService\SmartParking.OperationService.Application\SmartParking.OperationService.Application.csproj --no-restore
dotnet build .\src\Services\PaymentService\SmartParking.PaymentService.Application\SmartParking.PaymentService.Application.csproj --no-restore
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -Preview
```

For the first apply, disconnect APIs, workers and database clients, verify the isolated project name, running databases, local context and target authorization. Choose a reference time close to the rehearsal. The script prompts privately for the local fixture account password.

```powershell
$demoProject = Read-Host 'Authorized disposable Compose project'
docker context show
docker compose --project-name $demoProject -f compose.schema-integration.yml ps
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -IsolatedProject $demoProject
```

Record the applied UTC anchor **T** and each completed verification phase. A normal replay retains T. A failed multi-service apply may leave a committed prefix. Keep writers disconnected, preserve the phase and T, and use the seed guide to reconcile before retry. If a disposable fixture needs a new clock, the environment owner can explicitly authorize this in-place reset after checking all six databases and dependent data.

```powershell
$demoReferenceTime = [DateTimeOffset]::UtcNow.ToString('o')
pwsh -NoProfile -File .\scripts\seed-mvp-data.ps1 -IsolatedProject $demoProject -Reset -ReferenceTime $demoReferenceTime
```

A blocked reset identifies a dependency that needs review. Retain the existing data and prepare an independent target if necessary. [Seed entry point](../../../scripts/seed-mvp-data.ps1) · [Canonical fixture guide](../../04-testing/SmartParking-MVP-Seed-Demo-Guide.md)

## 3. Start the services against the seeded databases

For the standard Docker project prepared by Local Setup, run `.\scripts\run-app-service.ps1 -Service All` from the repository root. The Assistant needs its documented enablement. For a differently named isolated project use the environment owner’s mapped host ports and settings. The seed guide gives these core host launch commands, one terminal per process.

```powershell
.\scripts\run-schema-service.ps1 -Service User
.\scripts\run-schema-service.ps1 -Service Facility
.\scripts\run-schema-service.ps1 -Service Operation
.\scripts\run-schema-service.ps1 -Service Payment
```

Add the Notification service and enabled Assistant using the matching environment-specific instructions in Local Setup. On a host frontend set the documented API origins privately, then run the following in a separate terminal.

```powershell
Set-Location .\FE
npm ci
npm run dev
```

Open the frontend on its displayed origin (default `http://localhost:5173`). Check `/health` on the mapped User, Facility, Operations, Payment and Notification APIs (standard ports 5035, 5045, 5055, 5065 and 5068). Check the Assistant’s `/health/live` and enabled capabilities if presenting Flow 12. Read a scoped site and account through the UI to establish target identity. [Local startup and service ports](../../../LOCAL-SETUP.md)

## 4. Select actors and sites

| Actors and scope | Prepared site and use |
|---|---|
| Fresh Owner O1 and existing active Admin | Register the first lot and review it live. O1 is distinct from fixture Owner 01. Use the browser holding the local draft for the agreement. |
| Owner 01, Operators 01–02 | **MVP-01**, outdoor. Driver 06 starts with one CAR and empty history. Use it for a new positive reservation. Driver 01 also has a historical zero receipt and a covered vehicle. |
| Owner 01, Operators 03–04 | **MVP-02**, multi-storey. Prepared protected reservation, initially empty bay, optional CAR quota. Use the correct time window. |
| Owner 01, Operators 05–06 | **MVP-03**, basement. Driver 03’s first CAR has monthly coverage. Compare the same Driver’s second CAR as a control. Existing walk-in and covered departure examples use different vehicles. |
| Owner 02, Operators 07–08 | **MVP-04**, outdoor. Includes an open unlocated CAR for Scan and a separate overstay. Capture baseline headroom before scanning. Use a separate eligible walk-in for checkout. |
| Owner 02, Operators 09–10 | **MVP-05**, basement. Prepared allocated and actual bays differ. This can make availability unknown. Preserve the mismatch for a read-only explanation. |

The fixture includes six Drivers, two Owners and ten Operators, all verified. Admin is supplied independently. Operators require a current assignment for the exact site and Drivers can open only their own personal records. Obtain account details through the private handoff.

## 5. Verify the inputs for each journey

| Check | Why it matters on stage |
|---|---|
| Search `MVPSEED` around 10.775, 106.700, choose CAR, and compare 5, 10, 20 or 50 km. Use real registered slots in the matching built-in outdoor, indoor or underground model. | All five fixtures use CAR. Model geometry and registered bay codes must agree. Present the price unit, actual observation time and any unknown data. |
| Check publication, compatible local structure/attribution, platform and site policy revisions (including late-arrival tolerance), effective CAR tariff and available inventory. | Discoverability and admission have separate prerequisites. An explicit quota limits the applicable category when present. MVP-01 has no fixture CAR quota. Reconcile any incompatible existing policy through its owner. |
| Read the applied T. Pending hold at MVP-01 can expire around T+4 minutes under preview defaults. The MVP-02 protection example starts around T+2 hours. Future rounds run from T+5h to T+23h. | After T+24h all standard future cases have elapsed. New live flows need their own policy-valid future interval or a currently eligible prepared arrival. Historical timing and application clocks can diverge. |
| Check monthly coverage for exact site, CAR plate and full interval. The three seeded covered vehicles start coverage at T−1 day for one local calendar month. Compare price and coverage on the actual quote. | The covered reservation path supports an active whole-site monthly plan with day and night coverage and no excluded zones. A pass alone does not reserve a bay. Yearly sales are unavailable. |
| Capture Driver 06’s empty history, before/after session state and current report filters. For source comparison, seeded monthly collections at MVP-01/02/03/04/05 are 600,000 / 0 / 900,000 / 750,000 / 0 VND. | These amounts describe synthetic fixture purchases. New transactions or different report dates can change the display. Unpaid holds and advance commitments are not collected revenue. |

**Seeded:** people, assignments, five published sites, tariffs, policies, selected quotas, monthly purchases, sample reservations, allocations, open/closed visits, occupation markers and financial history. Provider-shaped seed records have no corresponding provider transaction.

**Created or observed live:** new Owner/application and approval, configuration changes, new quote and submission, actual order/verified settlement or failure, gate admission, Scan result, departure, a new pass purchase, assistant answers and SignalR refresh. Name any switch to an existing record before showing it. [Discovery checks](../../04-testing/postman/SPARK-272-manual-test-guide.md) · [Reservation checks](../../04-testing/postman/SPARK-273-manual-test-guide.md) · [Preflight and fallbacks](SmartParking-Demo-Readiness.md)
