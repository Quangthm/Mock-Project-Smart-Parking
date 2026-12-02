# Session Review — 2026-12-02

## 1. Session Information
- Agent: Main Agent
- Branch: cleanup-ai-chatbot
- Baseline: 2f7811447def5bea836f5234137d09b017dafdc6; clean working tree.
- Status: Completed — approved compatibility implementation and offline review. Live dataset acceptance remains OPEN in the original seed session.
- Approval: User approved the concrete PowerShell 5.1 launcher / PowerShell 7 on .NET 10 worker plan, parameter/secret/error handling tests, unchanged fixture identity/pricing, and a post-change data review.

## 2. Objectives
- [x] Launch the existing MVP seed from Windows PowerShell 5.1 and PowerShell 7.
- [x] Preserve fixture identities, timestamps, fingerprints, money and safety checks.
- [x] Review current schema and consumer compatibility; separate offline evidence from live acceptance.

## 3. Work Completed
- Original script has 27 Windows PowerShell 5.1 parse errors and requires .NET 10 assemblies.
- Fixed-time and offset-qualified previews pass on PowerShell 7.6.9 / .NET 10.0.14.
- Captured the original fixed-time manifest and full ledger in ignored `.cache/mvp-seed-review/baseline.json` for structural comparison.
- Implemented the 5.1-compatible public launcher and adjacent .NET 10 worker. The worker's fixture functions, SQL helpers, schedule, credentials, isolation guards, transaction order, replay and reset logic are unchanged. Assembly preflight now runs before inventory/Docker inspection. Corrected the worker's syntax minimum from 7.2 to 7.3 and added an immediate .NET runtime guard.
- Complete manifest/ledger structural comparison against the original: PASS, including a repeat after building the current checkout. No normalized/ignored fixture fields; only console execution time is ignored when comparing two separate preview runs.
- Twelve offline tests pass, including parser checks in both shells, UTC/offset preview parity and Vietnamese text, a 70 KB literal payload with quotes and PowerShell-looking text, SecureString hash parity, explicit true/false switches, inherited Read-Host input, missing runtime/worker/assemblies, error propagation without retry, UUIDv5, 165 supplied column names across 10 lifecycle tables, all 131 intent and User fingerprints, 109 collection fingerprints, invoice totals and the 52h/51h history boundary.
- Re-read current production consumers: AdmitQuoteReservationHandler, AccountCurrentEvaluation, RecordReservationPaymentHandler, ReviewedQuoteProof.From, EnsureReservationDepositOrderCommandHandler, GetPaymentStatusQueryHandler, CheckoutPaymentClient, current vehicle location and pass revenue readers. No new source-contract discrepancy was found in the unchanged fixture. This is source/offline evidence, not persisted integration acceptance.

## 4. Technical Decisions
- Preserve production .NET pricing and serialization instead of duplicating financial rules in .NET Framework.
- Keep the public script path/parameters; compatible callers delegate to the same worker.
- Windows PowerShell 5.1 still requires an installed PowerShell 7 runtime on .NET 10. No package or runtime installation is authorized.
- Forward parameters using an inherited anonymous pipe; never put credentials in command arguments, environment variables or temporary files. Keep the child's console input available for existing prompts.

## 5. Files Changed
| File | Change | Reason |
|---|---|---|
| `scripts/seed-mvp-data.ps1` | Compatible launcher, runtime selection and anonymous-pipe handoff | Launch from 5.1 without rewriting pricing/serialization |
| `scripts/seed-mvp-data.core.ps1` | Original implementation moved beside launcher; early runtime/assembly validation | Preserve all existing relative paths and data behavior |
| `tests/scripts/test_mvp_seed.py` | Standard-library offline regression suite | Reproduce shell, transport and data consistency checks |
| `docs/04-testing/postman/SPARK-272-manual-test-guide.md` | Runtime prerequisites, both shell commands and test command | Accurate operator handoff |
| This session | Approval, decisions, validation and review limitations | Recovery and audit |

### Existing-call-path impact matrix
| Component | Consumers | Modification / preserved behavior | Risk | Evidence / remaining gap |
|---|---|---|---|---|
| Public seed entry point | Operators invoking `-Preview`, `-Reset`, explicit project/reference/password | Same parameters; older hosts delegate to installed compatible pwsh | MEDIUM: transport, quoting or lost failures | Both-shell previews, typed SecureString hash, switches, 70 KB payload, interactive input, missing-runtime and failure tests PASS |
| Fixture generator, pricing and JSON evidence | User decisions, Operations requests/reservations/allocations/sessions, Payment quotes/orders/transactions/invoices, Facility occupied bays | Existing implementation preserved, assembly preflight moved earlier | HIGH: financial/identity/capacity evidence drift | Entire baseline manifest/ledger equal; 165 source columns and independent fingerprints/UUIDs/money PASS; installed constraints NOT RUN |
| SQL application/replay/reset | Isolated local Compose project and service-owned databases | SQL files, target checks, commit ordering and recovery guards unchanged | HIGH: partial commits or progressed data | Source/diff review PASS; real first apply/replay/reset/partial recovery NOT RUN |

## 6. Issues and Blockers
- Live PostgreSQL first apply/replay/reset and API/provider calls are not authorized against an identified isolated target: NOT RUN.
- Existing fixture exceptions (synthetic provider history, no scheduled pending expiry, physical mismatch/unlocated visit, incomplete linked checkout reconciliation) require explicit review reporting.
- Confirmed limits: 109 positive payOS collections are synthetic; no provider writes/queries were executed. The single pending hold loses its availability claim at its deadline but has no scheduled durable expiry transition. The 42 uncovered linked completed visits retain prepayment without complete checkout reconciliation; current CheckoutPaymentClient still omits deposit deduction. Those records must not be used for a live checkout/payment demonstration. B monthly revenue remains 2,250,000 VND; C successful collections total 2,702,000 VND.
- MVP-05's unknown current availability and MVP-04's independent unlocated CAR are intentional. At T current counts are 43/56/39/42/unknown; T+5h interval counts are 45/4/2/0/4. No business-state correction was silently applied.
- Schema checks validate supplied column names and the production readers/evaluator in memory. PostgreSQL FK/CHECK/exclusion/trigger enforcement, installed policy history and login/browser/API acceptance remain OPEN for the environment owner.

## 7. Validation Results
- Original PowerShell 7 preview: PASS (131 reservations, 113 sessions, 162 transactions).
- Original Windows PowerShell 5.1 parser: FAIL (27 errors).
- Baseline `dotnet build SmartParking.slnx --nologo --no-restore`: exit 1, 0 reported errors; investigate build execution. Two existing NU1903 warnings from architecture test dependencies.
- `dotnet build SmartParking.slnx --nologo --no-restore -m:1 -v:minimal`: PASS, 0 errors, 35 existing warnings (no dependency changes). Serial build succeeded after the initial parallel build's unexplained exit.
- `python -m unittest discover -s tests/scripts -p test_mvp_seed.py -v`: PASS, 12 tests, 38.045 seconds. Tests use temporary scratch workers under ignored `.cache`, not the real DB write path.
- Direct `powershell.exe -NoProfile -File scripts/seed-mvp-data.ps1 -Preview -ReferenceTime '2026-11-28T10:00:00Z'`: PASS outside sandbox; sandbox initially denied ExecutionPolicy registry access. No machine policy was changed.
- Sandbox .NET test attempt: ABORTED after testhost connection timeout; stopped the owned test run and retried outside sandbox.
- `dotnet test SmartParking.slnx --nologo --no-build --no-restore -m:1` outside sandbox: PASS across seven projects; 3,774 passed, 0 failed, 218 skipped (3,992 total). Skipped integration tests are not evidence of installed PostgreSQL/broker acceptance.
- Final diff review: worker differs from original only in the syntax/runtime guard and moving assembly validation earlier. No SQL file, business model, dependency, schema or runtime configuration was changed. `git diff --check`: PASS.
- Development harness corrections: disabled first-use progress serialization in encoded test commands, generated the large payload inside the test host (Windows command-line length limit), constructed a native SecureString without requiring the locally unavailable 5.1 Security module, and corrected the independent timestamp/DECIMAL parser. These were harness issues; all regression assertions remain enabled.
- No Docker services/apps started or stopped; no DB writes.

### User-requested smoke recheck — 2026-12-02
- Reconciled the same branch/HEAD and five existing changed/untracked task files; no new production code changes.
- Re-ran `python -m unittest discover -s tests/scripts -p test_mvp_seed.py -v`: PASS, 12/12, 34.054 seconds, exit 0. Missing runtime/worker/assemblies, bad parameters, SecureString/large-payload forwarding, child errors without retry, fingerprints, source columns and history-boundary guards all passed.
- Ran the public `-Preview` with the current time from both Windows PowerShell 5.1 and PowerShell 7: PASS, exit 0 for each; both generated 131 bookings, 113 visits, 51 allocations, 183 orders, 162 transactions (161 successful/one pending) and 53 invoices.
- `git diff --check`: PASS. No additional code fix was needed. These were offline smoke checks; database apply/replay/reset and live API/browser acceptance remain unexecuted.

## 8. Git Status
- Implementation/smoke checkpoint: no staging, commits, branch switches or dependency edits. The user subsequently explicitly requested commit and push of the completed seed work on `cleanup-ai-chatbot`.
- Publication checkpoint: `dbd55f51` contains the compatible launcher/worker; `da47bc98` contains the offline regression suite. The operator guide and this evidence record form the documentation commit. All use the existing seed task key `SPARK-272`.
- Target: normal push to `origin/cleanup-ai-chatbot`; no force push or unrelated history changes are authorized or needed. Remote completion is verified separately after the push.

## 9. Handoff / Next Steps
- Compatibility/offline review is complete under the approved plan with no material implementation deviation. Subsequent commits/push are explicitly user-authorized; see the publication checkpoint above.
- Environment owner: identify and explicitly authorize an isolated, quiescent target for first persistence/replay/reset and subsequent API/browser rehearsal. Do not claim those have passed from this offline evidence.

## 10. Context for Next Session
- Router: `ai/AGENTS.md`; coding convention loaded and exact plan approved.
- Original implementation/session: `scripts/seed-mvp-data.ps1`, `ai/tasks/active/SESSION-20261128-mvp-seed.md`.
- Do not infer real DB acceptance from offline previews/tests.
