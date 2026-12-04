# Verification — 03 December 2026

## Calendar-day rebase correction — 04 December 2026 (latest)

User approved the additional rebase plan after the guarded fresh-time failure below. History now shifts by Vietnam calendar dates and retains reviewed local hours; live entry/allocation times continue using the exact reference instant. No manifest amounts, DB rows, runtime credentials, containers or Apply guards were changed.

| Check | Latest result |
|---|---|
| Python suite | 51 passed, including Vietnam/UTC midnight, equivalent offset representations, stable day/night probe hours, end-of-month/leap-year expiry, policy/pass consistency across year/month boundaries |
| Production Preview at current reference | PASS at 2026-12-04T01:13:42Z (08:13:42 Vietnam); 1,200 calculations, 600 bookings, 612 sessions, 6 phases/18 SQL |
| All 1,200 calculated final amounts versus original applied Preview | Unchanged, individually compared; net 179,805,000 VND |
| Production Previews at 31/12 23:59:59 and 01/01 00:00:00 Vietnam | Both PASS; all prices and net unchanged |
| New-reference real repository fixture tests | Both PASS, zero skipped; exactly 612 sessions attributed to seven Drivers and registration/plate negatives preserved |
| New-reference WithoutLive real repository fixture tests | Both PASS, zero skipped; exactly 600 sessions |
| PS runner/production calculator guards | 28 assertions PASS |
| Serial solution build after rebase | 0 errors, 25 upstream warnings |
| Generated SQL/source SHA256 and original frozen manifest | All checked and matched for current/year-end/year-start/WithoutLive outputs |

Latest Preview: `outputs/customer-demo-calendar-rebase-20261204/current/preview.json`, hash `738079dac6ab3b02eac22c0060f67f86c39bdfa03afaa7cf8f110fcf78474e7c`. Mode is `VIETNAM_CALENDAR_DAYS`, timezone `Asia/Ho_Chi_Minh`, shift 1 calendar day; live mode is `EXACT_REFERENCE_TIME`. Individual pricing reconciliation: `outputs/customer-demo-calendar-rebase-20261204/rebase-reconciliation.json`. Year-boundary outputs are separate evidence, not live Apply targets.

Final result and limits: `outputs/customer-demo-calendar-rebase-20261204/RESULT.md`. WithoutLive Preview at the same current reference passed, net unchanged; hash `ecab6aa23e234c60833cc419fce368040eefafb59aa9a2264f5a085600fb06ec`.

Previous history-only comparison outputs and the failed rehearsal are preserved as historical evidence. Their hashes and exact-duration timestamps are superseded by the new compiler and must not be used to bypass source/receipt guards. The actual existing database still needs a separately approved rollout/patch; do not replay Apply over progressed fixture rows. PostgreSQL, service JWT/API/browser E2E and Docker rollout remain NOT RUN in these correction slices.

## History correction — 04 December 2026

User approved the five-step compiler/history/financial regression/Preview plan. This section records the completed history-only checkpoint before the separately approved calendar-day correction above. No DB Apply/Verify, runtime configuration/key change or container lifecycle was performed.

| Check | Current result |
|---|---|
| Python integrity/failure suite | 45 passed (11 added cases) |
| PS runner/calculator assertions | 28 passed; no Docker/DB |
| Solution serial no-restore build | 0 errors, 25 upstream warnings |
| Operation history/fine/appeal/pass regressions | 63 passed, 0 failed/skipped, including both new real-reader tests with the generated 612-session fixture |
| WithoutLive generated fixture and real-reader tests | Preview passed; both tests passed with 600 sessions |
| Original-reference row reconciliation | 58 tables compared; exactly 212 `parking_sessions.account_id` values changed to null; every other field/row and all financial tables, fines and appeals unchanged |
| Original-reference production Preview | 1,200 calculations; net 179,805,000 VND; 6 phases/18 SQL files |
| Fresh-time rehearsal Preview | STOPPED correctly: 180 historical bookings moved into night tariffs by existing exact-duration rebasing; no completed Preview or DB call |
| Python AST / tracked git diff whitespace | Passed |

Current evidence: `outputs/customer-demo-history-fix-20261204/`. Original-reference Preview is `comparison/preview.json`, hash `b12b84e8fc51742725b85a2fa20b7e4c45498b83e8b7ee6f51bff9b5ac265286`. WithoutLive Preview hash `f23be5634ff95fca6c9616387983a638420169f0856c18ba18840b8ca827e0d1`. These fixed historical references are for comparison, not fresh live Apply approval. Do not replace the old receipt or replay Apply on the existing progressed database.

The new history contract tests run only with `SMARTPARK_CUSTOMER_DEMO_HISTORY_FIXTURE` set to generated `history-contract.json`; without that variable they explicitly skip. They use production `ParkingSessionRepository` with EF InMemory, not PostgreSQL/HTTP or a mocked repository. All seven Drivers receive exactly their expected sessions with no duplicates; bad plate/registration period excludes walk-ins; ACTIVE filtering and a foreign account with no registration are checked. Service JWT trust and PostgreSQL translation remain unverified in this slice.

Two new C# files each declare one named type. No package, schema, production service or permission contract changed. The frozen Excel manifest/provenance and money-owner fields are preserved; compiler source hashes now include the history contract/readers and relevant appeal/settlement paths.

### Historical verification record from 03 December

Implementation/offline verification completed. No authoritative DB queries, Apply, container lifecycle or runtime configuration changes were performed.

| Check | Observed result |
|---|---|
| Python integrity/failure suite | 34 passed |
| PowerShell runner/Docker-mock/production calculator assertions | 28 passed; no Docker/DB calls |
| Solution build, serial, no restore | Passed: 0 errors, 36 existing warnings |
| Solution tests outside sandbox, no build/restore | 2,695 passed, 226 opt-in integration tests skipped, 0 failed; 7 test assemblies |
| Production Preview | Passed: 1,200 pricing calculations, 6 phases, 18 SQL files |
| Saved SQL SHA256 reconciliation | All 18 files match Preview |
| Offline row count | 20,471 rows across service phases, including mirrors and history |
| Financial reconciliation | Collected 184,215,000 − refunded 4,410,000 = net 179,805,000 VND |
| Excel reconciliation | 237 checkout adjustments; net difference −237,000 VND |
| Syntax / whitespace | Python AST and PowerShell parser passed; no trailing whitespace in implementation/test files |

The first unbounded build/child PowerShell encountered memory pressure. A serial build with bounded .NET processor count/heap completed. The first sandboxed solution test attempt could not connect to testhost before timeout; it was stopped and rerun outside the sandbox successfully. SMARTPARK integration environment variables were removed from that test process so opt-in DB/provider tests remained disabled.

Executed commands (from repo root):

```powershell
dotnet build SmartParking.slnx --nologo --no-restore -m:1 --disable-build-servers
dotnet test SmartParking.slnx --nologo --no-build --no-restore -m:1 --disable-build-servers --logger trx --results-directory outputs/customer-demo-test-results-unsandboxed
python -B -m unittest discover -s tests/scripts -p test_customer_demo_seed.py
./tests/scripts/seed-customer-demo.Tests.ps1
./scripts/seed-customer-demo.ps1 -Mode Preview -OutputDirectory outputs/customer-demo-validation
```

The build/test process used `DOTNET_PROCESSOR_COUNT=2` and `DOTNET_GCHeapHardLimit=0x20000000`. These were process-local verification settings, not project/runtime configuration changes.

Final fixed-time Preview: `outputs/customer-demo-validation/preview.json`.
Plan hash: `56cf97957b16f48c44479223ab0687c555be80be053204935fc214dfc87aab3b`.
Reference: 03 December 2026 00:00 Vietnam time. This frozen reference is for review; a live Apply requires a fresh ReferenceTime and newly reviewed hash.

**[UNVERIFIED]** Actual SQL execution on PostgreSQL, DB schema compatibility of an existing target, pg_dump/restore, cross-service commit interruption/replay, authentication, discovery/map/3D and fresh booking/check-in/out/payment/refund flows. Offline checks and passing existing unit tests do not establish those outcomes. Follow README preflight and rehearsal steps on an authorized local target.
