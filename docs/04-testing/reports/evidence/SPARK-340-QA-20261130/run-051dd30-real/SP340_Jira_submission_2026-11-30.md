## QA submission 30/11/2026 — SPARK-340 / SPARK-370
**Run marker:** QA-20261130-051dd30. **Tester:** Tạ Ngọc Hoàng Phan. **PR:** https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/119

**Tested candidate:** `051dd30b9ac9bc34790d1e79739a6455cb5ecf1c` in an isolated local QA worktree (parent feature commit `bc12104763804be30235d4de960265728222f623`).

**Conclusion: QA not accepted yet.** Keep SPARK-370 In Progress. This submission records actual results and open dependencies; it is not release sign-off.

### Results
| Backend suite | Final unique PASS | NotExecuted | Final FAIL |
|---|---:|---:|---:|
| Payment | 524 | 14 | 0 |
| Operation | 139 | 39 | 0 |
| Facility | 252 | 32 | 0 |
| NotificationAudit | 271 | 0 | 0 |
| Total | 1186 | 85 | 0 |

1271 unique test identities. The 9 Payment and 3 Operation PostgreSQL retests replace their matching baseline entries; they are not added as duplicate tests. The 85 remaining tests require disposable DB/broker/structure fixtures (11 Payment DB, 36 Operations DB, 2 Operations schema+vhost, 1 paired DB+vhost, 3 live RabbitMQ, 32 structure DB). These are missing prerequisites, not confirmed product defects.

Solution build, FE build, 56 Node tests and 8 Vitest tests passed in the recorded runs. Reporting did not rerun the product tests.

**Newman:** original inventory 50 requests = **37 PASS, 2 FAIL, 10 BLOCKED, 1 NOT RUN**; 40 requests physically executed with real UserService QA identities/JWKS. The initial SCHEDULED-list assertion skipped before fixture creation remains NOT RUN; the later, separately named scheduling request passed.

**UI:** 24 cases reconciled with explicit scenario/substep limitations. Observed: draft create/save, invalid numeric inputs, stale two-tab edit/reload, immediate activation v6, scheduling v7, overlap rejection v8, current/future/historical effective values, named directory and cross-tenant filtering/reset, empty tenant gating, fresh site without policy, Owner draft/publish and Site override 25 minutes. Published read-only details, multi-page pagination, direct nonadmin client navigation, some catalogue metadata/loading/error/retry substeps remain partial or unverified. No blanket 24/24 PASS.

### Confirmed finding SP340 F01 — Payment Deferred response contract
GET and PUT `/api/v1/admin/integrations/payment` on the real Payment QA runtime both return HTTP 404 with JSON `NOT_FOUND` and `application/json; charset=utf-8`. Expected MVP lock: empty 404 body, no Content-Type. Both assertions fail on the non-empty response: **two failed requests, one shared finding**.

Reproduce with the two existing GET/PUT collection requests and a valid QA Admin token; inspect body and Content-Type. No real provider credential/payment needed. Runtime status-code/error middleware writes the envelope; the passing Deferred TestServer host omits that pipeline. Dev should align runtime and host with the approved contract; retest GET/PUT and Deferred UI. Severity/priority and a dedicated Jira bug key have not been assigned.

### Requirements disposition requested from Long
- **D01:** default minimum 20 persists with bounds 25–60 although the branch guide expects rejection.
- **D02:** guide expects CLAMPED; detailed contract/resolver reject unequal out-of-bounds overrides with 503, and DTO/UI expose no clamp state.
- **D03:** successful Notification UI lacks guide's Refresh control; Retry exists on errors.
- **D04:** UI scope choices ALL/PLATFORM, no SITE choice; published rows lack the guide's clickable read-only detail form.
- **D05:** Empty Tenant correctly disables Evaluate, but only generic select-site guidance appears instead of explicit no-sites wording.
- **D06:** guide says 11 overridable keys versus 10 in source; draft route and table names also need guide/implementation reconciliation.

These are requirement/guide discrepancies pending disposition, not automatically six approved runtime bugs.

### Blockers
- **B01 booking snapshot:** 10 collection requests blocked. Obsolete `/api/reservation-terms` route returns 404; current `/api/reservation-quotes` returns 503 `RESERVATION_ADMISSION_DISABLED`. Admission/Saga/scheduler/outbox/settlement prerequisites are incomplete. Policy history/effective simulation does not prove immutable booking snapshots.
- **B02 Demo checkout UI:** normal FE targets Payment 59565 with Demo off/incomplete workflow. Separate synthetic parking-fee API Demo on 59566 produced two PAID/SUCCESS orders; this does not prove Driver/Operator booking checkout UI. No real-money/provider test performed.
- Driver map lacks the QA MapTiler key; configuration blocker, not established SPARK-340 regression.

### Report files prepared for attachment
1. `SPARK340_PR119_QA_Report_2026-11-30.docx`
2. `SmartParking_Operation_Master_TestCases.xlsx`
3. `SmartParking_Payment_Master_TestCases.xlsx`
4. `SmartParking_Facility_Master_TestCases.xlsx`
5. `SmartParking_Notification_Master_TestCases.xlsx`
6. Optional evidence archive `SPARK340_QA_Package_2026-11-30.zip` (PDF, editable Word, four masters, per-test/request CSVs, six selected TRX sources, Newman response/assertion evidence, finding draft and image source index).

Excel tabs: `SP340_QA_20261130` and `SP340_Backend_20261130`. Prior master worksheets preserved and checked. PDF six pages visually checked; editable DOCX structure checked, full automatic Word layout rendering blocked.

**Attachment state at submission:** files exist locally and the tester has downloaded Word/Excel. Automated attachment byte upload failed DNS before returning a fileId; therefore **no files are claimed attached yet**. Browser fallback is at Atlassian login. The 40 selected screenshot originals are linked in the image index, not embedded/offline; some early catalogue/create/bounds images remain unmapped.

### Next actions
Long/Dev review F01 and decide D01–D06; provide B01/B02 and disposable-test prerequisites; QA retests affected cases after fixes. Attach the prepared Word/Excel/evidence files to this issue. No Done transition or acceptance waiver requested.
