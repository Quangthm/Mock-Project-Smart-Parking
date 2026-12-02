# SmartParking Availability Calculation Guide — From Empty Bays to Bookable Capacity

“How many additional drivers can we safely accommodate according to the available evidence?”

Picture five ordinary car bays, S1–S5. Driver A is parked in S1. S2 is empty but protected for Driver B. Driver C has been admitted and is still driving through the lot. The Operator expects C to use S3, but that expectation carries no effective claim in this example. A verified observation of C in S4 would establish where C actually parked. With complete evidence and no other restrictions or demands, S3–S5 are generally available before C parks. One of those bays is needed for C, leaving room for two more ordinary walk-ins. Counting empty bays or green model rows misses promises and vehicles that are already inside.

This explanatory reference derives from the approved availability architecture. The architecture remains normative, the SRS and business rules govern requirements, and the API specifications govern wire behavior. The worked examples are static illustrations with stated assumptions. [Canonical SPARK-272 architecture][architecture] · [SRS][srs] · [Capacity rules][capacity] · [Public API][public] · [Private CAR API][private]

## 1. Start with the facts

| Fact | What it tells you |
|---|---|
| Registered infrastructure | Facility has a genuine bay identity and a compatible vehicle category. Each registered MVP bay belongs to one category. |
| Ordinary stock | The registered supply ordinarily usable for that category. A designated fixed backup is outside that stock. |
| Structural eligibility | Facility's evidence that the bay is usable at a point or throughout the requested original stay. Maintenance can make it ineligible. |
| Actual occupation | Operations' recorded observation of a vehicle at a bay. Verified departure clears physical consumption. |
| Projected occupation | A time-limited projection from recorded Operations facts. It is evaluated independently from actual occupation. |
| Reservation and commercial commitment | An accepted claim for a named bay, with its effective commercial interval. |
| Unpaid payment hold | A live positive-payment commitment with accepted cutoff H. |
| Advance protection | An applicable confirmed reservation can exclude its effective bay before the stay begins. |
| Effective allocation | The authoritative assignment for its applicable interval. A genuine reassignment can change which bay carries the claim. |
| Fulfillment | Authoritative linkage shows that an observed occupant is using the entitlement. |
| Independent admitted demand | A compatible vehicle already admitted whose demand may still need to be counted, even while its location is unknown. |

Consider one bay with several facts at once.

| Question about S1 | Recorded answer |
|---|---|
| Is it registered ordinary CAR stock and structurally eligible? | Yes. |
| Is it actually occupied? | Yes, by Driver A. |
| Is another driver's advance protection applicable? | Yes, Driver B has effective protection on S1. |
| Does A's occupation fulfill B's reservation? | No. The recorded occupant and reservation holder are independent. |
| What must Operations account for? | S1 is blocked once. B's unfulfilled protection creates an additional ordinary accommodation obligation. |

### Assumptions for the numbered examples

Unless an example says otherwise, the site has five genuine registered ordinary CAR bays S1–S5, all structurally eligible for the applicable selection. Site-scoped evidence is complete and trustworthy. There are no unmentioned occupants, claims, holds, protections, effective allocations, independent admissions or quota caps. Fixed backup is outside the five. Commercial terms are compatible. Each exact future value is conditional on the authoritative facts and projection at the stated evaluation instant. B is inapplicable in point modes. W is inapplicable in interval mode, where G is the point result at the original start.

## 2. General availability G

Start with distinct eligible ordinary bays of the selected category. Remove every bay with an applicable occupation, commitment, protection or allocation. If several facts block one bay, remove it once.

### Example 1 — Five empty ordinary bays

S1–S5 are all empty and unconstrained. G = 5. With no other demand to account for, R = U = 0 and W = 5. Physical vacancy, general availability and walk-in headroom coincide under these assumptions.

### Example 2 — An empty bay becomes protected

B's confirmed reservation on S1 starts at 14:00 with an accepted four-hour protection window. No earlier allocation independently blocks it. Protection starts at 10:00, inclusive.

| Current time | S1 | G | R | U | W |
|---|---|---:|---:|---:|---:|
| 09:59 | Empty and generally available | 5 | 0 | 0 | 5 |
| 10:00 | Empty and protected | 4 | 0 | 0 | 4 |

S1's physical state stays the same. Its availability changes because protection is now applicable.

## 3. Walk-in headroom W

**W = G − R − U.**

- **G** counts the generally available bays.
- **R** counts one additional ordinary accommodation obligation per independently occupied effective bay with applicable unfulfilled protection. Several successive protected claims can contribute one R on that same bay.
- **U** counts independent compatible admissions whose demand is represented by neither actual ordinary occupation nor an applicable effective entitlement.

Correlate visits, reservations, allocations and placement by authoritative identity. A location observation can transfer demand from U to occupation. An independently effective claim can represent demand before the linked driver parks. R and U affect site headroom without assigning a spare bay. Fixed backup cannot offset R.

### Example 3 — Occupied bay protected for another driver

A occupies S1 and B has applicable unfulfilled protection there. S1 contributes one block to G despite the two facts. G = 4, R = 1, U = 0 and W = 4 − 1 = 3. S2–S5 each remain generally available. B's obligation has no particular spare bay assigned to it.

### Example 4 — Successive protections overlap on one occupied bay

At 10:30, B occupies S1 and fulfills the accepted stay [10:00,11:00). C and D have effective claims on S1 for [13:00,14:00) and [14:00,15:00). The accepted commercial buffer is zero, so the three claims are compatible. C and D both have four-hour advance protection, beginning at 09:00 and 10:00 respectively, and both protections still apply to S1. G = 4, R = 1, U = 0 and W = 3. There is one independently occupied effective bay to account for, even with two unfulfilled protections.

### Example 5 — An admitted driver has yet to park

| Current observation | G | R | U | W |
|---|---:|---:|---:|---:|
| All five bays empty, no admission | 5 | 0 | 0 | 5 |
| A admitted, location unknown | 5 | 0 | 1 | 4 |
| A authoritatively observed in S2 | 4 | 0 | 0 | 4 |
| A's departure verified | 5 | 0 | 0 | 5 |

W follows **5 → 4 → 4 → 5**. Placement accounts for the same vehicle through G instead of U.

### Example 6 — An entrant already has an effective entitlement

B is admitted and their visit is authoritatively linked to applicable protection excluding empty S1. Before placement, G = 4, R = U = 0 and W = 4. When B is authoritatively observed fulfilling S1, G = 4, R = U = 0 and W = 4 again. Time, color, a plate display or an expected assignment alone cannot establish fulfillment.

### Example 7 — Genuine reassignment

Start from Example 3. B's claim genuinely moves to empty S2 for the applicable interval, with no applicable B protection left on S1. A remains parked in S1. S1 and S2 are now both blocked, giving G = 3, R = U = 0 and W = 3. S2 directly represents B's demand, and the original booking identity remains in history.

### Example 8 — Occupied fixed backup

Add a sixth registered CAR bay, S6, designated fixed backup. An exceptionally authorized vehicle occupies S6 with no independent ordinary entitlement or unrepresented ordinary demand. The ordinary stock still contains five free bays. G = 5, R = U = 0 and W = 5. Backup contributes zero ordinary supply and offsets zero of any separate recovery obligation.

### Example 9 — Maintenance begins while a vehicle is parked

| Current fact | Eligible ordinary bays | G | R | U | W |
|---|---:|---:|---:|---:|---:|
| A parked in S1, no entitlement or restriction | 5 | 4 | 0 | 0 | 4 |
| Maintenance starts, A remains in S1 | 4 | 4 | 0 | 0 | 4 |
| A departs, maintenance continues | 4 | 4 | 0 | 0 | 4 |
| Maintenance ends, S1 remains empty | 5 | 5 | 0 | 0 | 5 |

Maintenance and occupation coexist and end independently. Only verified departure changes the actual occupation in this example.

### Example 10 — Putting G, R and U together

A occupies S1, B has independent applicable protection there and C is admitted but unlocated.

```text
S1 [A occupies + B protected]  S2 [available]  S3 [available]
S4 [available]                S5 [available]
C  [admitted, no bay observed]
```

G = 4 because only S1 is blocked. R = 1 for the unfulfilled protection on occupied S1. U = 1 for C. W = 4 − 1 − 1 = 2. The four available bay rows support two additional ordinary walk-ins according to these facts.

### Example 11 — Negative signed headroom

Keep S1 occupied and independently protected, and assume four independent CARs are already admitted and unlocated. G = 4, R = 1, U = 4 and W = −1. The authorized Operator sees the signed deficit. Known public current CAR headroom projects to zero.

In the approved target flow, zero, negative or unknown ordinary CAR headroom triggers an advisory warning and explicit acknowledgement or authorized override before applicable entry authorization. Identity, rights, physical feasibility and exclusivity, authorization, lifecycle and financial guards still apply. This arithmetic describes an existing deficit. [Gate use case][gate]

## 4. Future-point headroom Wp

Operations uses its authoritative database evaluation instant. In an explicit future-point read, the target is a separate input, even if it equals that evaluation instant. An elapsed target degrades. For an applicable resolved occupancy validity duration, the projection cutoff is the evaluation instant plus that duration, exclusive.

**Wp(t) = G(t) − Rp(t) − Up(t).** At target t, Rp requires independently projected occupation and unfulfilled target-effective protection on the effective resource. Up projects already-admitted independent demand while applicable and still unrepresented. Protection, restrictions and genuine finite allocation tails retain their own effective times. For example, a proven allocation can still block a bay after the ordinary occupation forecast ends. Future arrivals are outside this projection.

### Example 12 — Forecast expiry leaves actual occupation intact

At 10:00 Operations records A still parked in S1. The resolved validity is four hours, with no other tail.

```text
                         13:59           14:00
Actual record at read    A parked        A parked
Target projection        S1 blocked      cutoff reached
```

At 13:59, G = 4, Rp = Up = 0 and Wp = 4. At 14:00, G = 5, Rp = Up = 0 and Wp = 5. These are exact under the selected projection and recorded facts. Operations still records actual occupation, and neither target establishes departure.

### Example 13 — Rolling reevaluation and unlocated demand

At a fresh 11:00 read, A is still parked and the four-hour policy still resolves. The cutoff rolls from 14:00 to 15:00. At target 14:00, G = Wp = 4. At 15:00, G = Wp = 5. Rp = Up = 0 at both targets.

In a separate 11:00 read, replace A with a single independent admitted but unlocated entrant. G = 5 and Rp = 0 throughout. At 14:59, Up = 1 and Wp = 4. At 15:00, Up = 0 and Wp = 5. In both scenarios assume no independently surviving effective allocation, protection or other tail.

## 5. Whole-stay bookability B

A bay that's free at the start might be unavailable later. B counts compatible **named** bays that qualify for the full requested stay, limited by any applicable remaining commercial quota. Facility checks structure over the original **[S,E)**, including the start and excluding the end. Operations checks commercial conflict over **[S,E+buffer)**, including applicable named claims and same-site canonical plate guards. An existing accepted claim end already accounts for its accepted buffer. Apply the buffer once per commitment. It buys no additional parking time, promises no exit window and grants no maintenance exemption.

Advance protection can exclude a bay from point G before the reservation's commercial interval begins. An earlier stay can still qualify for B if its buffered claim does not overlap and the other whole-stay conditions hold.

### Example 14 — Original stay, commercial buffer and maintenance

One ordinary bay, proposed stay [09:00,11:00), a 15-minute commercial buffer, and maintenance [11:05,12:00). Assume the stay is otherwise compatible and no quota caps it.

```text
Original stay     [09:00 ---------------- 11:00)
Commercial buffer                        [11:00 -- 11:15)
Maintenance                                   [11:05 --------- 12:00)
```

Evaluate each request before its original start and assume no other applicable protection, allocation or occupation at the selected points. Before acceptance, G at 09:00 is 1 and B = 1. Maintenance lies outside the original stay. After A accepts, A's commercial claim ends at 11:15. For subsequent requests assume the same 15-minute prospective buffer, no recorded overstay or other block, and all other facts compatible.

| Complete requested stay | Proposed commercial interval | G at start | Structural and commercial result | B |
|---|---|---:|---|---:|
| [11:14,11:45) | [11:14,12:00) | 0 | Overlaps maintenance and A's commercial claim | 0 |
| [11:15,11:45) | [11:15,12:00) | 0 | Clears A's claim at the boundary, overlaps maintenance | 0 |
| [12:00,12:30) | [12:00,12:45) | 1 | Both earlier restrictions have ended | 1 |

If maintenance began at 10:59 instead, it would overlap the original stay and B would be 0. If it began at 11:00, it would leave the original stay eligible and B would be 1 under the same pre-acceptance assumptions. The original start G remains 1 in both cases.

### Example 15 — One bay throughout, then quota

**A.** For [09:00,11:00), two named ordinary bays alternate eligibility at 10:00. S1 is eligible only during [09:00,10:00) and S2 only during [10:00,11:00). G at 09:00 is 1. Neither bay qualifies throughout, so B = 0.

**B.** Three ordinary bays are generally available at the start and are proven compatible throughout the request. One unit of applicable quota remains. G = 3 and B = min(3,1) = 1. Quota caps B. A missing or inactive quota row means no cap where the approved policy allows that reading. Invalid or unavailable quota evidence can leave B uncertain.

Search is advisory. A driver must obtain the required quote and pass the guarded SPARK-273 workflow for the genuine slot and accepted terms. [Reservation architecture][reservation] · [Reservation amendment][amendment]

## 6. Which policy applies?

Use the applicable persisted platform revision and any permitted site override. The policy catalogue documents configuration and valid values. Resolve the purpose before choosing the revision.

| Purpose | Illustrative input | Which evidence governs |
|---|---|---|
| Occupation and admitted-demand projection | Four hours | Effective resolved occupancy validity at Operations evaluation. |
| Prospective booking | 15-minute buffer | Applicable prospective booking policy. |
| Existing protection and commercial terms | Four-hour accepted protection, zero accepted buffer | Immutable accepted terms or authoritative recovery of the accepted historical revision. |
| Allocation timing where relevant | One-hour lead time | Applicable approved allocation policy and independently proven effective allocation interval. A 14:00 reservation has a 13:00 allocation point under this assumption. |

Zero buffer can be valid. A missing, invalid or unavailable material value requires evidence handling. Catalogue defaults provide configuration guidance and do not supply runtime fallback constants. [Policy catalogue][policy] · [Owner policy handoff][owner]

## 7. How much does the evidence prove?

| Quality | Meaning |
|---|---|
| Exact | Every admissible completion of the trustworthy evidence gives the same value. |
| Certified minimum (`lowerBound`) | Each admissible completion yields at least the certified value. |
| Unknown | The affected measure has insufficient evidence for a defensible result or bound. |
| Inapplicable | The measure has no meaning for this selection, such as B in current mode. |

Quality belongs to each measure. Freshness says whether the evidence is timely enough to use. A currently exact count can later become stale.

### Example 16 — Exact versus certified minimum

Complete membership identifies five ordinary bays. Four are proven generally available and S5's localized eligibility is uncertain. Other blocking families are complete and R = U = 0 across every admissible completion. If S5 is excluded, G = W = 4. If S5 is eligible, G = W = 5. These exhaust the admissible values **{4,5}**. Both measures have certified minimum 4 and no exact count. If independent evidence then proves S5 blocked, both become exact 4.

At a larger site, membership contains 100 named ordinary candidates. Of those, 80 are proven generally available, 19 are blocked and one is uncertain. G is at least 80. With proven R = U = 0, W is at least 80. If every admissible completion instead proves R ≤ 2 and U ≤ 3, the conservative minimum follows for every completion: **W ≥ 80 − 2 − 3 = 75**. The deduction limits cover every material recovery and admission obligation. This argument does not establish attainability or exactness.

### Example 17 — Minimum zero, exact zero and unknown

One bounded uncertain ordinary bay, with R = U = 0, yields possible G and W values {0,1}. Both have certified minimum 0 with exact counts absent. If the bay is proven blocked, both become exact 0. If material population evidence is then unavailable and no defensible bound exists, both are unknown. With complete point evidence and unbounded admitted demand, G can remain exact while W is unknown.

Minimum zero leaves positive capacity possible. Exact zero establishes zero for the selected measure. In the published public feature contract, `availableOnly=true` accepts only fresh positive exact or certified-minimum evidence. Both zero cases and unknown fail the filter. Stale evidence withdraws both public counts.

## 8. Registered supply and the authorized view

### Example 18 — The visible rows change, site totals stay the same

Use the registered CAR population and complete facts from Example 10. Assume a genuine visible-only motorcycle observation M1 is also authorized where shown.

| Authorized view | Example visible rows | Site CAR G | R | U | Site CAR W |
|---|---|---:|---:|---:|---:|
| Complete site | S1–S5, M1 | 4 | 1 | 1 | 2 |
| Selected floor or zone | S1, S2 | 4 | 1 | 1 | 2 |
| Filtered empty | None | 4 | 1 | 1 | 2 |
| Motorcycle observation only | M1 | 4 | 1 | 1 | 2 |

M1 can carry actual or target occupation with `calculation:null`. That row gives neither named motorcycle capacity nor booking entitlement. Facility joins genuine SlotId values with compatible immutable publication/configuration, model and mapping revisions. Revision mismatch leaves the geometry neutral. Consumers render authorized rows and published aggregates without manufacturing bays from counts.

## 9. Additional situations

### A. A live unpaid hold

Assume S1 is empty. A quote alone leaves G = W = 5. An applicable live positive unpaid commitment on S1 gives G = W = 4, R = U = 0, up to its accepted cutoff H. At H the unpaid hold ceases to apply, even if the expiry write comes later. With no other fact, G = W = 5. If S1 is genuinely occupied by then and remains so, ending or cancelling the hold leaves G = W = 4 under the same no-other-obligation assumptions. The hold is a distinct commitment from confirmed advance protection.

### B. A driver parks in a different bay

Suppose B was expected in protected S1 but Operations actually observes B in S2. If S1's effective exclusion remains and other evidence proves R = U = 0, S1 and S2 are blocked and G = W = 3. If authoritative evidence establishes that S1's exclusion has ended and there is no other effective block or deduction, S2 alone is occupied and G = W = 4. An expected assignment or mere location mismatch establishes neither branch. Unresolved applicable claim or linkage evidence can leave a measure bounded or unknown. Actual S2 stays occupied, and independent rights and financial effects follow their approved workflows.

### C. Removal or restriction while occupied

A Facility change can remove occupied S1 from ordinary eligible stock. With four other available ordinary bays and no other obligations, G = W = 4. Actual S1 occupation persists in Operations even if S1 is logically removed. Preserve any outstanding entitlement and its recovery. For example, a material unresolved claim on an excluded bay can leave W unknown while G remains 4. Keep the actual vehicle, structural change and recovery separate.

### D. Uncertainty can affect different measures

If five ordinary bays are independently proven available at a point but the admission family is incomplete with no defensible upper bound, G = 5 exact and W is unknown. One known-free bay alone cannot prove positive ordinary headroom. Likewise a proven interval-start G does not prove B if stay eligibility or quota is unavailable. A valid bounded read that exhausts a fact-family sentinel can degrade affected measures while preserving independently proven results and healthy sites. A truncated prefix cannot certify completeness. Invalid request scope or binding fails the request, and transport failure provides no successful scoped calculation.

### E. A change to today's policy

Assume B accepted S1 for 14:00 with a four-hour protection window under a valid earlier revision. The current site policy later changes to two hours. At 10:00 the existing accepted protection applies, so empty S1 is excluded and G = W = 4, R = U = 0. Using two hours would incorrectly defer protection until 12:00. Use valid immutable terms or the authoritative recovered accepted revision. If neither can establish the material term, handle the affected measure as uncertain.

## 10. What each consumer reads

| Context | Supported evaluation | Presentation |
|---|---|---|
| December 4 demo public API, PR #122 at `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` | Current or paired start/end interval | Four-field exact-only availability, v2 cursor. Minimum-only evidence has no exact count and fails the positive filter. |
| Published feature public API | Current or paired start/end interval | Six-field exact/minimum/unknown availability, v3 cursor. Positive-confirmed filtering uses fresh positive exact or certified minimum. |
| Authorized private CAR API | Current, explicit future point or interval | Applicable G/W/Wp/B, signed headroom and applicable signed certified minimum, with independent authorized occupation observations. Default-disabled pending actual joint integration. |

Public Driver search floors each available current CAR W value at zero, including a certified minimum in the feature release. For a selected interval, it presents B. Public explicit future-point selection remains a separate contract review. Treat “at least N” as a minimum and preserve stale, unknown, closed and filtered-empty distinctions. Private Operator displays can retain signed W or Wp and distinguish actual occupation from target occupation and calculation.

Facility checks the original Operator's assigned-site scope, binds revisions and composes the authorized rows from one scoped Operations read. Frontend renders the supplied results and rereads its selected time and view on supported refresh. Chatbot uses permitted public aggregates, keeps private observations out of external payloads and refreshes on a new request. Opening the booking flow still requires a genuine site and a fresh quote.

Release pins establish source baselines. Joint cutover, installed-service acceptance and activation require separate evidence. [Public API][public] · [Private CAR API][private]

## 11. Structural changes and realtime

```mermaid
flowchart LR
    A["Facility authorized change and durable fact"] --> B["Operations reconciliation"]
    B --> C["Bounded affected current evaluation"]
    C --> D["Supported scoped invalidation"]
    D --> E["Consumer rereads its selected view"]
```

This is the approved target. For maintenance, Facility owns the authorized structural change and durable fact, captured atomically. D20 calls for genuine maintenance activation events. Operations reconciles committed scoped facts idempotently, preserving actual occupation and applicable outstanding rights. Under AV-30.1, after committed reconciliation or a proven successful no-op, evaluate the affected current site/category once, including material changes with no bookings. Use supported scoped SignalR invalidation paths. The consumer rereads its authorized selection, even if that is a future point or stay. A failed advisory refresh cannot undo a committed fact or replay recovery.

The Operations bounded CAR read is implemented and qualified at the levels recorded in the canonical architecture. The genuine Facility producer, recovery and complete refresh/consumer chain require their own implementation and integration evidence. The target uses supported events and explicit rereads. It authorizes no polling worker or scheduler. [Canonical architecture][architecture] · [Owner handoffs][handoffs]

## 12. Practice

1. Start with five empty ordinary bays. A confirmed 14:00 reservation on S1 starts its accepted four-hour protection. What changes between 09:59 and 10:00?
2. S1 is occupied by A and protected for B, with four other free bays. What happens to R and W if A's departure is verified while protection continues?
3. A new independent entrant is admitted into a five-bay empty site and later observed in S2. How do G, U and W change?
4. At 10:00 a current occupation is recorded, validity resolves to four hours and no other tail survives. What changes between explicit targets 13:59 and 14:00?
5. There is one bay. Given Example 14's accepted claim ending at 11:15 and maintenance beginning at 11:05, can a new stay [11:15,11:45) proceed? Assume the same 15-minute prospective buffer.
6. One ordinary bay may be eligible or blocked, and R = U = 0. What does minimum zero say? What changes when the bay is proven blocked?
7. For Example 10, does narrowing to one floor or showing only a motorcycle observation change the CAR totals?

### Answers

1. Protection begins inclusively at 10:00. G drops from 5 to 4, R and U stay zero and W drops from 5 to 4. S1 stays physically empty.
2. Before departure G = 4, R = 1, U = 0 and W = 3. After departure G stays 4 because protection persists, R = U = 0 and W = 4. The independent recovery obligation no longer applies.
3. On admission G = 5, R = 0, U = 1 and W = 4. After placement G = 4, R = U = 0 and W = 4. The same vehicle is now represented through occupation.
4. At 13:59 G = Wp = 4. At 14:00 the exclusive cutoff makes G = Wp = 5. Rp and Up stay zero and the actual occupied record persists.
5. The new commercial interval [11:15,12:00) clears the previous commercial claim at equality. Maintenance overlaps the original [11:15,11:45), so G at the new start is 0 and B = 0 even though the commercial boundary clears. W is inapplicable.
6. With bounded uncertainty G and W can each be 0 or 1, so the minimum 0 leaves the exact count open. Proven blocking leaves exact G = W = 0. Both results fail the fresh-positive filter.
7. Only view membership changes. All selections use site CAR G = 4, R = 1, U = 1 and W = 2. A visible-only motorcycle observation has `calculation:null`.

## Glossary

| Term | Meaning |
|---|---|
| G | Generally available distinct ordinary resources at a point. |
| W / Wp | Signed ordinary CAR headroom now / at an explicitly selected future point. |
| R / Rp | Additional ordinary accommodation obligations per independently occupied / projected-occupied effective bay with unfulfilled applicable protection. |
| U / Up | Independent compatible admissions still unrepresented now / under the target projection. |
| B | Whole-stay bookability after named-resource compatibility and applicable quota. |
| Effective claim | The authoritative resource commitment for the applicable time, including a genuine bounded reassignment. |
| H | Accepted cutoff for a live positive unpaid hold. |
| Half-open interval | A period including its first instant and excluding its end. |
| Certified minimum | A value every admissible result meets or exceeds. |

[architecture]: ../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md
[srs]: ../01-requirements/srs/smartpark-srs-v1.1.md
[capacity]: ../01-requirements/business-rules/02-facility-capacity.md
[public]: ../03-design/api/SPARK-272-parking-search.md
[private]: ../03-design/api/SPARK-272-resource-availability.md
[gate]: ../01-requirements/use-cases/uc-gate-01.md
[reservation]: ../05-project-management/decision-log/SPARK-273-Architecture-Decisions-v0.8.md
[amendment]: ../05-project-management/decision-log/2026-11-18-SPARK-273-reservation-contract-amendment.md
[policy]: ../01-requirements/business-rules/policy-catalogue.md
[owner]: ../05-project-management/handoffs/SPARK-272-owner-policy-consistency-handoff.md
[handoffs]: ../05-project-management/handoffs/README.md
