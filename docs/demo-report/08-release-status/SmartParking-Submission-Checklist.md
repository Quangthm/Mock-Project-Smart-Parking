# Submission inventory and completion matrix

**Review date:** 4 December 2026. **Application baseline:** `develop` at `2b6331cd9b7965bd081f1328eda371247884b31d`. The branch tracks `github/develop`. The official remote `origin/develop` returned the same SHA. The previously reviewed `dbf43bbf722cced956f129e516124b0f9651dfc3` included PR #139. Subsequent PR #127 supplied QA evidence and four updated service workbooks. PR #128 supplied the first team report and diagrams. PR #143 was reverted after the team documentation commit da42160d7. The final tree retains the updated report, architecture drawing and SonarQube evidence. No net application, setup or fixture changes remain after b772bec52. Existing test runs retain their own execution revisions. [Release summary](SmartParking-Release-Summary.md) · [Integrated release](https://github.com/Quangthm/Mock-Project-Smart-Parking/tree/2b6331cd9b7965bd081f1328eda371247884b31d)

## Checkpoint A · Inventory before consolidation

The revision column identifies the source consulted. “Pinned” means the integrated application revision above. “External” identifies a team preparation file outside Git. “Working copy” identifies material already present outside the pinned commit when this documentation task began. Historical evidence has its own scope and dates.

| Requested deliverable | Source at inventory | Revision and initial completeness | Consolidation action | Responsible member / missing input |
|---|---|---|---|---|
| Evaluator entry point | [Repository README](../../../README.md), [documentation root](../../) | Pinned. Existing technical navigation was distributed across folders. | Add one entry point for the report, evidence, manual, demonstration, presentation and Q&A. | Documentation compiler unassigned. |
| Report cover, contents and English source | [Team report v2](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b772bec52f0697f8cfe32c94da97bf8eaa38fa38/docs/02-architecture/SmartParking-Mock-Project-Report-v2.docx), external preparation guide and cinema reference | At initial inventory, PR #128 and the external references established the branding, report date and an earlier roster. The supplied slide cover subsequently verified the class/group and corrected names. | Preserve verified cover details and Academy artwork. Assemble six chapters with terminology and scope corrections. | Compiler TBD, coordinate with Phan for class/group and cover sign-off. |
| Printed PDF and physical copy | Team Word report and external Quang print sections | Pinned and external. No complete current English submission PDF or inspected print was established at inventory. | Export the consolidated source. Inspect rendered pages, then obtain a physical proof. | Compiler / team print coordinator TBD. Physical copy and paper legibility require manual inspection. |
| Chapter 1, context | [Team context diagram](../../02-architecture/diagrams/01-context-diagram.drawio) | Pinned PR #128. Reusable team figure. | Retain diagram source and explain the application boundary and external actors. | Văn. |
| Chapter 2, architecture | [Solution architecture](../../02-architecture/solution-architecture/smartpark-solution-architecture-v1.1.md), [working system architecture](../../02-architecture/diagrams/SmartParking-System-Architecture.drawio) | Pinned design plus a pre-existing untracked teammate drawing. | Review actual service ownership and transports. Reuse the local drawing with its provenance. | Khánh. Confirm final drawing selection and preserve or include it when packaging the submission. |
| Chapter 3, conceptual and six database ERDs | [Conceptual ERD](../../02-architecture/diagrams/02-conceptual-erd.drawio), [service ERDs](../../02-architecture/diagrams/03-service-erds.drawio), [schema references](../../02-architecture/database/) | Pinned PR #128. Detailed team pages exist, with schema and scope qualifications needed. | Reuse figures. Compare against service-owned schema and explain cross-database references and post-PR #139 differences. | Phan's ERD assignment awaits confirmation. Service owners verify discrepancies. |
| Chapter 4, workflow and sequence figures | [Team diagram directory](../../02-architecture/diagrams/), approved Flow 6 v3/Flow 7 v6 packages, [Owner approval](../../02-architecture/api/owner-registration-approval.md), external diagram skill | Pinned, working copy and external. Source material exists for configuration, discovery, reservation, gates, pass and assistant. Some groups lacked a reusable final pair. | Retain team diagrams and working edits. Add paired activity/sequence pages for Owner review and platform policy; identify these as review candidates. Annotate gate, pass and finance boundaries. | Flow owners review their diagrams. Final swimlane/sequence owner TBD. |
| Chapter 5 and demo scenario | External approved demonstration flows and checklist, [manual reservation guide](../../04-testing/postman/SPARK-273-manual-test-guide.md) | Pinned and external. Team supplied all 12 flows; latest lead decisions supersede the old Slide 9 wording. | Consolidate in sequence with actors, prerequisites, results, live/seeded transitions and fallbacks. | Flow assignments below. Flow 5 optional. Flow 10 placement and presenter TBD. |
| Chapter 6, release summary and known limitations | [Deferred register](../../05-project-management/decision-log/deferred-and-implementation-register.md), [handoffs](../../05-project-management/handoffs/), pinned service sources | Pinned. Historical gap entries overlap later implementation. | Reconcile scope, unresolved financial correctness and runtime qualification against source. | Service owners verify applicability to the installed build. |
| Software user manual and screenshots | [Frontend](../../../FE/src/roles/), [manual verification guides](../../04-testing/postman/), [frontend screenshots](../../../FE/docs/responsive-evidence/), [Owner review evidence](../../04-testing/reports/evidence/) | Pinned UI plus historical evidence. Individual procedures and images exist; a unified current four-role manual and current screen set were missing. | Consolidate first-time-user tasks, point to existing illustrations and list exact capture states and filenames. | Manual compiler / screen capture coordinator TBD. Independent reader and presentation-build captures required. |
| Detailed design and API index | [SRS v1.1](../../01-requirements/srs/smartpark-srs-v1.1.md), [rules](../../01-requirements/business-rules/), [ADRs](../../02-architecture/architecture-decisions/), [API design](../../03-design/api/), [availability guide](../../06-research-and-reference/SmartParking-Availability-Calculation-Guide.md) | Pinned. Authoritative materials existed across the repository. | Build a task-oriented index to the canonical documents and implementation boundaries. | Service owners. Compilation owner TBD. |
| Unit and integration testing, CI evidence | [Test projects](../../../tests/), [workflows](../../../.github/workflows/), [historical reservation integration](../../04-testing/reports/SPARK-273-reviewed-admission-integration.md) | Pinned inventory; individual runs historical. Reservation evidence explicitly identifies `41dd3e7522c6658d48d3617fcb0578bf39bb09c9`. | Reuse accepted documentation and identify result, revision and scope where established. | Service owners. Evidence compilation owner TBD. |
| Test cases, Postman and final testing / UAT | [Six service workbooks](../../04-testing/test-cases/), [Postman materials](../../04-testing/postman/), [QA reports](../../04-testing/reports/), [PR9 report](../../04-testing/PR9_QA_Final_Report_05e2976d_2026-10-22.docx) | Pinned inventory. PR #127 added dated chatbot QA and updated existing cases. UAT reports address individual releases/features. | Link accepted cases, actual executions and test guides separately. | QA coordination TBD. Submission documentation accepted by the Technical Lead. |
| SonarQube and quality | [Historical coverage scan](../../04-testing/reports/sonarqube-coverage-scan-report.md) | Pinned inventory, historical analysis with its documented coverage scope. | Index existing evidence and disclose the limits of the quality-gate claim. | Owner TBD. The later team handoff supplied a backend-only screenshot for b772bec52. No exact-final-SHA Sonar run was established. |
| Demo dataset and reporting data | [MVP seed guide](../../04-testing/SmartParking-MVP-Seed-Demo-Guide.md), [local setup](../../../LOCAL-SETUP.md), [seed entry point](../../../scripts/seed-mvp-data.ps1) | Pinned files. Fixture compatibility evidence cites `fb322e82d0ebcbc84c9cb6276d255d682a3bab4e`. Includes five sites, scenario actors and clock anchor. | Index the existing run/reset procedure, prerequisites, positive and zero/covered examples, scoped reporting and read-only fallbacks. | Dataset owner TBD. Current isolated environment, applied T and live scenario availability require confirmation. |
| Rehearsal and fallback plan | External checklist v2, [MVP seed scenarios](../../04-testing/SmartParking-MVP-Seed-Demo-Guide.md), [monitoring recovery guide](../../04-testing/postman/SPARK-244-manual-test-guide.md) | External plus pinned. Proposed 30-minute run, no completed presentation-machine rehearsal evidenced. | Add timed planning windows and per-presenter observations/fallbacks. | Primary and backup controllers TBD. Record actual timings and fallback captures. |
| Presentation deck and speaker script | External final meeting notes, checklist, technical presentation draft, team diagrams and report | External checklist dated 1 December; draft describes `1ac464f6`. Master deck filename/link unknown. | Preserve Slides 0–15 in an index and separate speaking script. Correct Slides 9 and 14. | Phan consolidates the deck. Closing speaker TBD. Drive/Gmail access requires reconnection or a direct team handoff. |
| Technical evaluator Q&A | [Service ownership](../../02-architecture/service-boundaries/ownership-and-events.md), [architecture decisions](../../02-architecture/architecture-decisions/), [availability guide](../../06-research-and-reference/SmartParking-Availability-Calculation-Guide.md), external checklist | Pinned and external. Explanations were distributed across contracts and implementation handoffs. | Consolidate short answers, failure boundaries and a measurement method. | All members, with service owners for specifics. Release-specific latency samples are unavailable. |
| Business evaluator Q&A | [Business rules](../../01-requirements/business-rules/), external checklist and meeting questions | Pinned and external. Requirements exist; dated supplier quotes, actual volumes, cost denominator and commercial commitments are missing. | Explain onboarding, operations and sizing for 100 spaces. Provide cost arithmetic and name missing inputs. | All members. Commercial assumptions and supplier inputs need team confirmation for numerical answers. |

### External preparation files inspected

The following filenames identify the local team handoff in `C:\Users\qtang\Downloads`. These are provenance records. The evaluator can navigate the submission through the repository links above.

| File or group | Contribution |
|---|---|
| `SmartParking-Final-Demo-Preparation-Checklist-v2.md`, `SmartParking-Technical-Report-Preparation-Guide.md` | Required deliverables, chapter sequence, role-based manual, original slide and flow assignments, proposed timing. |
| `Reference-Report-Analysis.md`, `Cinema-Reference-Report-24-Photographed-Pages.pdf` | Printed structure and diagram treatment. The assembled 24 unique photographs do not establish original page completeness. |
| `SmartParking-Architecture-Reviewer-Skill-v1.0.md`, `SmartParking-Workflow-Diagram-Skill-v1.3.md` | Architecture classification, workflow grouping and diagram review. The [architecture reviewer skill](../../07-skills/SmartParking-Architecture-Reviewer-Skill-v1.0.md) also exists in Git. |
| `SmartParking-Demonstration-Flows-Approved.docx`, `SmartParking-Demonstration-Flows.md` | Observable steps for the twelve flows. The approved Word version specifies the payment QR inside SmartParking. |
| `SmartParking-Final-Presentation-Meeting-Notes.md`, `smartparking-mvp-presentation-technical-draft.md` | Slide handoffs, unresolved assignments and early technical explanations. |
| `SmartParking-Quang-Print-Sections.pdf`, `SmartParking-Quang-Print-Diagrams.drawio` | Existing report contributions for comparison with the integrated release. |
| `SmartParking-Discovery-Availability-v2.drawio`, `SmartParking-Reservation-UML-v5.drawio`, `SmartParking-Reservation-UML-v5 (1).drawio` | Earlier versions used to check the v3 activity simplification and v6 inheritance. At the selected release the working copies remove one first-page subtitle apiece. Retained cells preserve their labels, connections and geometry. |

## Checkpoints B and C · Delivery and sign-off

| Deliverable | Status | What the evaluator can use / what remains |
|---|---|---|
| [Evaluator entry point](../README.md) | COMPLETE | Links the roles, scope and all eight package sections. |
| [Editable technical report](../01-technical-report/SmartParking-Technical-Report.md) | DRAFT — REVIEW REQUIRED | Six-chapter English consolidation. CPL_NET06, Group 4 and the date are verified against the team slide cover. Confirm the new diagram pairs and figure qualifications. |
| [Digital report PDF](../01-technical-report/SmartParking-Technical-Report.pdf) | DRAFT — REVIEW REQUIRED | The export has 40 numbered pages, 30 captioned figures, six chapters and PDF bookmarks. Print 22 A4 sheets, eight A3 sheets and ten A2 detailed ERD sheets at actual size for a single-sided proof. Team and physical print acceptance remain open. |
| Required physical report copy | MANUAL ACTION REQUIRED | Print at the intended page size. Check smallest labels, landscape pages, page order, margins and numbering on paper. |
| Team diagrams and ERDs | REUSED — EXISTING DOCUMENTATION | See report captions for local provenance, contract qualifications and schema differences. Original drawing files remain editable. The system architecture drawing is committed in the final baseline. |
| Owner review and Admin policy diagram pairs | DRAFT — REVIEW REQUIRED | Review the new [Owner review](../01-technical-report/figures/owner-review.drawio) and [platform policy](../01-technical-report/figures/platform-policy.drawio) figures with the flow owners. |
| [Software user manual](../02-software-user-manual/SmartParking-User-Manual.md) | DRAFT — REVIEW REQUIRED | English task instructions cover all four roles plus Guest. A first-time reader should follow them on the presentation build. |
| Current manual screenshots | MANUAL ACTION REQUIRED | Use the [capture inventory](../02-software-user-manual/screenshots/Capture-Inventory.md), including role, state and exact intended filename. Historical illustrations are labeled. |
| [Technical design index](../03-technical-design/SmartParking-Technical-Design-Index.md) | COMPLETE | Digital entry points to authoritative requirements, APIs, schemas, service design and decisions. |
| [Testing and quality evidence index](../04-testing-and-quality/SmartParking-Quality-Evidence-Index.md) | COMPLETE | Technical Lead accepted the existing GitHub testing documentation for submission. |
| Unit/integration evidence, cases, Postman and UAT reports | REUSED — EXISTING DOCUMENTATION | Use the evidence index for actual runs, dates and limitations. Historical testing and authored scenarios retain their original scope. |
| SonarQube submission evidence | REUSED — EXISTING DOCUMENTATION | The [team screenshot](../SonarQubeReport.docx) shows a passed backend-only gate for b772bec52 with warnings and 61.8% overall coverage. Full-stack analysis and a clean security result are unverified. |
| [Demo scenario](../05-demonstration/SmartParking-Demo-Scenario.md) and [dataset guide](../05-demonstration/SmartParking-Demo-Data-Guide.md) | COMPLETE | Flows 1–12 and handoffs, scoped setup and reset instructions, fixture clock, reporting and live/seeded boundaries. |
| [Readiness and fallback plan](../05-demonstration/SmartParking-Demo-Readiness.md) | MANUAL ACTION REQUIRED | The plan is available. Confirm controllers, run the timed rehearsal and record the outcome on the presentation machine. |
| [Presentation index](../06-presentation/SmartParking-Presentation-Index.md) and [speaking script](../06-presentation/SmartParking-Presentation-Script.md) | DRAFT — REVIEW REQUIRED | Approved slide order and speaking assignments retained with the required Slide 9 and 14 corrections. Presenter review and closing speaker pending. |
| Master slide deck | BLOCKED — MISSING ARTIFACT | The [18 exported slide images](../Slide/) are available. The editable master filename/share link is unknown. Phan supplies it, reconciles the extra pages and missing platform-policy page, removes the allocation wording, updates summary content and confirms access. |
| [Technical Q&A](../07-evaluator-qa/SmartParking-Technical-QA.md) and [business Q&A](../07-evaluator-qa/SmartParking-Business-QA.md) | COMPLETE | Answers use current source and calculation frameworks. Measured timings, commercial terms, bills and site-specific quantities remain unavailable. |
| [Release summary](SmartParking-Release-Summary.md), [known limitations](SmartParking-Known-Limitations.md) and submission checklist | COMPLETE | Integrated revision, evidence classes, unresolved correctness concerns and team actions are identified. |
| Standalone authentication / token refresh / RBAC demonstration | NOT APPLICABLE | Covered digitally. Initial Owner registration and Admin approval remain core live flows. |
| Automatic reservation allocation and reallocation demonstration | DEFERRED | Outside final demonstration scope. Flow 7 ends at reservation confirmation or an unsuccessful result. |

**Outstanding assignments.** Khánh presents Flows 1–2, Long 3–4, Minh 6, Quang 7, Tiến 8–9, Văn 11 and Kiệt 12. Optional Flow 5 has no confirmed presenter. Flow 10 has neither a confirmed presenter nor slide placement. Phan owns deck consolidation. The [slide cover](../Slide/1.png) confirms CPL_NET06, Group 4, OJT Fall 2026 and the corrected roster. Student identifiers were not evidenced. The technical report compiler, manual compiler, QA coordinator, dataset owner, controllers and closing speaker have no confirmed individual assignment.

**Financial correctness.** The departure path omits the reservation prepayment input. Demonstrators should show the separate order evidence and stop collection on an unreconciled reserved visit. Pass validity, refund request, actual payout and observed departure have separate evidence. Exact search counts, lower bounds and unknown data have distinct meanings. Use the [known limitations](SmartParking-Known-Limitations.md) for the rest of the release assessment.

**Publication.** All new submission work belongs under `docs/demo-report/`. The initial working copy already contained modified Flow 6 and Flow 7 diagram sources and an untracked system architecture diagram. Preserve these teammate changes when selecting the submission files. This consolidation executed no test suites, seed/reset or service startup. Commit, push and publication remain with the Technical Lead.

**Materials received during consolidation.** The [newer team Word report](../01-technical-report/SmartParking-Mock-Project-Report-v2.docx) contains the filled contents, architecture illustration and four corrected roster entries relative to the earlier PR #128 report. This supplied file was preserved. Its roster was used on the print cover. The working-copy SPARK-402 v1.1 decision record also appeared during the session. Its approved design and historical baseline do not establish runtime delivery or change the final demonstration scope.

The [team slide export](../Slide/) supplies 18 raster pages, including class and group. The [team SonarQube screenshot](../SonarQubeReport.docx) provides revision-labeled backend results. The [package-root Word file](../SmartParking-Mock-Project-Report-v2.docx) and [chapter copy](../01-technical-report/SmartParking-Mock-Project-Report-v2.docx) have identical SHA-256 hashes. These supplied assets were left in place.


## Validation and Git handoff

The assessment began on `develop` at `b772bec52` and ended on the same branch at `2b6331cd9b7965bd081f1328eda371247884b31d`. HEAD, the tracking ref `github/develop`, the local `origin/develop` ref and a fresh query of the official remote agreed on the final revision. The earlier seed merge was reverted. No application, configuration, schema or fixture changes were made by this consolidation.

- All 40 PDF pages rendered. The chapter starts, contents, 30 figure captions, page numbers, bookmarks, corrected eight-person roster and group/date were checked. Each wide figure has its own sheet. The 12 PDF links to package files resolve locally. The PDF also carries eight GitHub references. Physical printing and projector readability still require team review.
- The English package's relative Markdown links and image references resolve. The 37 filenames in the capture inventory are requested captures. One separately labeled historical Guest screenshot is included. The 18 existing slide images and the two new editable diagram sources open successfully. The original wording and language on supplied slide images and historical screenshots are preserved.
- The twelve Flow rows and sixteen approved slide positions were checked in order. Flow 7 ends at a reservation outcome. The earlier deck overview's allocation wording is explicitly identified in the presentation index. The written package and PDF were checked for conflict markers and recognizable credential/private-key patterns.
- The Flow 6 and Flow 7 drawing content was preserved. Their SHA-256 values using LF line endings are `752b5fc775c318e074b1d037aebc6297a4769b97a9ef1419812fe97672f17dbd` and `00de9fe5a009f4270c69f020867059436b26242910d2e3271ac6d32be1eef358`. Windows checkout line endings can change raw byte hashes without changing the diagrams.
- During consolidation another Git operation staged files, including the temporary `.smartparking-print-review/` working folder and older snapshots of package files. That folder contains exporters, intermediate renders and visual proofs outside the submission. The index also reported an add/add conflict for `docs/demo-report/SonarQubeReport.docx`. The working document matches the official release copy. Both index versions show the same backend version, quality gate and metrics. The Technical Lead owns index reconciliation and publication. No commit, push, branch switch, merge or reset was performed by this consolidation.

## File manifest

The working submission has 42 files. This consolidation authored or extracted 21: sixteen Markdown documents, one report PDF, two editable figures, the reused Academy artwork and one historical screenshot. The team supplied the remaining 21: three Word documents (including two byte-identical copies of the updated report) and eighteen slide images. No original team asset was overwritten. The tree lists the presentation image sequence as a range.

```text
docs/demo-report/
├── README.md
├── SmartParking-Mock-Project-Report-v2.docx                 [team]
├── SonarQubeReport.docx                                     [team]
├── Slide/1.png … 18.png                                     [team]
├── 01-technical-report/
│   ├── SmartParking-Mock-Project-Report-v2.docx             [team]
│   ├── SmartParking-Technical-Report.md
│   ├── SmartParking-Technical-Report.pdf
│   └── figures/
│       ├── fpt-software-academy.png
│       ├── owner-review.drawio
│       └── platform-policy.drawio
├── 02-software-user-manual/
│   ├── SmartParking-User-Manual.md
│   └── screenshots/
│       ├── Capture-Inventory.md
│       └── guest-assistant-qa-2026-12-02.png
├── 03-technical-design/SmartParking-Technical-Design-Index.md
├── 04-testing-and-quality/SmartParking-Quality-Evidence-Index.md
├── 05-demonstration/
│   ├── SmartParking-Demo-Scenario.md
│   ├── SmartParking-Demo-Data-Guide.md
│   └── SmartParking-Demo-Readiness.md
├── 06-presentation/
│   ├── SmartParking-Presentation-Index.md
│   └── SmartParking-Presentation-Script.md
├── 07-evaluator-qa/
│   ├── SmartParking-Technical-QA.md
│   └── SmartParking-Business-QA.md
└── 08-release-status/
    ├── SmartParking-Release-Summary.md
    ├── SmartParking-Known-Limitations.md
    └── SmartParking-Submission-Checklist.md
```
