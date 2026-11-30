# Manual UI reconciliation - SPARK-340 / PR119

Candidate: 051dd30b9ac9bc34790d1e79739a6455cb5ecf1c. User-operated FE http://127.0.0.1:59573/. Observations through 30 November 2026 22:04 UTC+7.

This is a checkpoint and coverage review, not final QA sign-off. Screenshots were supplied by the user in conversation; originals have not yet been copied into repository or mapped to a final evidence manifest. Runtime results are not inferred from source inspection. PARTIAL means some substeps remain unverified; OPEN means a requirement/contract discrepancy needs disposition.

| Case | Disposition | Actual evidence and limits |
|---|---|---|
| UI01 catalogue | PARTIAL | Catalogue v2/defaults/timezone and full 14-value effective table observed. Detailed complete catalogue metadata/bounds per key not fully captured. Source has10 overridable keys, guide says11. |
| UI02 create draft | PASS for observed scenario | v5 created in UI; subsequent fresh v6/v7/v8 created. |
| UI03 save draft | PASS for observed scenario | v5 hold5->6 persisted on refresh. Two-tab test later saved7. |
| UI04 bounds vs default | OPEN, deviates from guide | Reversed25..20 rejected. Bounds25..60 saved/persisted with default20, despite guide requiring default within bounds. Detailed contract and validators need requirements reconciliation; do not silently PASS. |
| UI05 duration relation | PASS for observed scenario | User confirmed Save with min1500min/max24h; inline error, modal remained. |
| UI06 tolerance range | PASS for observed scenario | Admin10/45 rejected; prior persisted15 preserved. |
| UI07 negative/fraction | PASS for observed scenario | User submitted buffer-1 and0.5; error messages, no successful save. Reopen0. |
| UI08 stale concurrent edit | PASS UI conflict/reload | Two tabs at hold6: A saved7, B attempted8 and warned changed-by-another-administrator. Reload showed7. HTTP409 not captured in manual phase. |
| UI09 published revision details | PARTIAL / guide mismatch | Published rows show no Edit/Activate action. No clickable read-only detail view demonstrated; guide asks to open details. Owner v1/v2 history values separately observed. |
| UI10 scheduled history | PASS listing only | Initialv3 and newv7 listed with scheduled effective intervals, no edit action. Read-only detail form not demonstrated. |
| UI11 activate/schedule | PASS observed UI outcomes | v6 immediate CURRENT, priorPlatformv2 SUPERSEDED. v7 scheduled04Dec20:00, v3 interval shortened to04Dec20:00. v8 same-time activation rejected with overlap banner, remained DRAFT. Confirmation dialog and manual HTTP status not captured. |
| UI12 filters/pagination | PARTIAL | DRAFT/ALL2rows, ALL/PLATFORM5rows at earlier state, SCHEDULED/PLATFORM1v3 verified then. Multiple-page navigation not exercised. UI scope options onlyALL/PLATFORM vs guidePlatform/Site. Counts predate added revisions. |
| UI13 effective platform | PASS observed scenario | Full14 values Platform default; initiallyv2, currentlyv6. Zero buffer visibly not disabled. |
| UI14 named directory | PASS observed fixtures | Tenant/site names+codes shown, no raw UUID labels; additional synthetic directory fixtures verified by real Admin API. Inactive fixture not exercised. |
| UI15 cross filtering/reset | PASS observed fixtures | Site-first autofillsTenant; Tenant-first site selection required; switching DemoTenant/DemoSite toOtherTenant clearsSite and showsOnlyOtherSite. Reset clears both and returnsPlatform. |
| UI16 empty tenant | PARTIAL, wording discrepancy | QA340 Empty Tenant has noSite, Evaluate disabled. Generic select-site message shown, not guide's explicit no-sites-available message. |
| UI17 site inheritance | PASS observed scenario | InitiallyPlatformv2/Sitev1 enabled20. Owner publishedSitev2 enabled25; Admin resolvedSitev2/25/Site override,13other values Platform default. After new activationPlatformv6/Sitev2/25. |
| UI18 no policy / CLAMPED | PARTIAL / OPEN | FreshQA340 Other Site with no policy at current time: expected banner+Retry/no result table. DemoSite at18:55 before initial policy also errors. CLAMPED conflicts with detailed contract: resolver throws503 for out-of-bound overrides, DTO/UI has no clamp state. No invalid policy was injected. Retry execution not independently confirmed. |
| UI19 temporal | PASS observed scenarios | 03Dec20:00v3 before new schedule; 05Dec20:00v7 after scheduling; 30Nov20:00 historicalv2 after activationv6. Entering time leaves old result untilEvaluate, user explicitly confirmed. Not booking snapshot proof. |
| UI20 Payment deferred | PASS visible UI/network scenario | Static deferred/no credentials or Save; after reload/tab changes filter/admin/integrations/payment0of324recorded requests. Separate GET/PUT actual API contract FAIL remains. |
| UI21 Notification | PARTIAL / guide mismatch |4ordered channels/provider/ACTIVE/Ready/Never match API isReadytrue/lastTestedAtnull. NoRefresh on successful UI; source confirmsRetry only on error. Not real-provider delivery proof. |
| UI22 Owner regression | PASS observed scenarios | OwnerPolicies shows bounds15..30,45Save rejected,25 savedDraftv2 while currentv1/20. Reload retaineddraft. PublishedSitev2/25, v1Archived20, reload and freshAdmin effective confirmed. Exact31 negative not manually used(45representative). Publish confirmation UI not captured. |
| UI23 Driver/Operator Demo checkout | BLOCKED | NormalFE targetsPayment59565/demo disabled, admission workflow incomplete. Synthetic parking-fee API demo on59566 is separate proof, not accepted booking/checkout UI proof. |
| UI24 nonadmin access | PARTIAL | Owner/Driver visible menus lackSystemConfiguration. Direct client navigation denial not tested; real API401/403 evidence separate. |

## Current QA state to preserve

- Platform v6 CURRENT until02Dec2026~19:00; v3 SCHEDULED02Dec~19:00 through04Dec20:00; v7 SCHEDULED04Dec20:00 onward.
- v5 diagnostic DRAFT hold7/defaultmin20/bounds25..60; v4/v8 DRAFT. Do not activate diagnosticv5.
- DemoSite v2 active arrival25/Enabled; v1Archived20.
- Extra directory-only synthetic tenants QA340-OTHER and QA340-EMPTY and OtherSite: seeded intoqa340_facility by user-run guarded script. These are not real new Owner accounts and do not prove UserService ownership provisioning.
- Reset screenshot22:04 shows PLATFORMv6/tolerance15 and no error. Reset changes simulation only, not published Site25.

## Outstanding findings and dependencies

1. Two actualPaymentDeferred API requests violate empty404/noContent-Type expectation (one shared middleware finding; retain FAIL).
2. Bounds default membership, CLAMPED, scope options, published detail view, NotificationRefresh, emptyTenant message and overridable-count discrepancies need explicit guide/contract disposition. A source discrepancy is not automatically a reproduced runtime product bug.
3. Immutable booking snapshot and real UI Demo workflow remain BLOCKED; per-case automated SKIP reasons require TRX review before explaining them collectively.
4. Formal report/master spreadsheet updates, original screenshot mapping, Jira and Git publication have not been performed. Do not mark taskDone or all24 UI casesPASS.
