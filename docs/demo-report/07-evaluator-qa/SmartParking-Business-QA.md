# Evaluator Q&A · Business and operations

**What does an Owner agree to?** The registration UI provides a sample partnership agreement between the parking operator and SmartParking, covering the site, operating duties, pricing arrangements, data use and complaints. Its commercial appendix is unfinished. The UI acknowledgement supports an application. The draft itself calls for authorized signatures and completed terms before a binding agreement takes effect. The team has no verified electronic-signature or legal-compliance result to present. [Agreement draft supplied with the product](../../../FE/public/templates/smartparking-partnership-agreement-draft.docx).

**How does a site get onto the map?** The initial Owner and first-lot application is submitted for Admin review after the required verification. Approval, provisioning, site configuration and publication are distinct. An approved Owner still needs entrance coordinates, registered resources and the required commercial configuration before demonstrating a usable discovery and booking journey. The SRS requires a separate review for each additional lot and protects existing sites when a proposal is rejected. The Development path permits an authorized additional site with specific creation evidence to be published. A production additional-lot approval cycle remains incomplete. [Identity rules](../../01-requirements/business-rules/01-identity-access.md) · [additional-site publication contract](../../03-design/api/SPARK-272-parking-search.md).

**Who operates the parking lot and handles problems?** The draft assigns onsite operations, safety arrangements, displayed tariffs and customer assistance to the parking partner. The Owner configures the site and assigns Operators. An assigned Operator checks vehicles and records visits. SmartParking supplies the platform. Both parties would need to reconcile financial evidence and cooperate on incidents. Installation, maintenance, gateway fees, replacement, support hours, downtime and data-processing responsibilities need named parties in a signed agreement. Published role permissions establish software access, not contractual liability. [Partnership draft](../../../FE/public/templates/smartparking-partnership-agreement-draft.docx) · [business rules](../../01-requirements/business-rules/README.md).

**What would a 100-space site need?** Capacity alone cannot determine a purchase order. Survey the layout, controlled access points, vehicle categories, blind spots, lighting, distance, power and network access, service hours and manual fallback. Use the resulting bill of materials to obtain dated installation and maintenance quotes.

| Equipment or service | Quantity depends on |
|---|---|
| Entry/exit cameras and illumination | Controlled lanes, shared lanes, viewing angles, plate readability at night and redundancy |
| Barriers, controllers and safety sensors | Independently controlled access points, safe manual operation and existing reusable equipment |
| Slot/zone cameras or sensors | Required coverage and accuracy, obstructions, overlaps and the chosen observation method |
| Operator terminals and scanners | Simultaneous staffed stations, shift coverage and fallback procedure |
| Network, power, backup and storage | Cable runs, network segments, power draw, retention period, bandwidth and outage tolerance |
| Edge recognition or hosted compute | Concurrent video streams, sampled frame rate, resolution and measured inference throughput |

The demonstration uses simulated gate and placement observations. Hardware counts, unit prices, installation costs and validated recognition performance are open inputs for a real site. [Demo scenario](../05-demonstration/SmartParking-Demo-Scenario.md).

**Does a recognition scan consume AI tokens?** The Python path runs vehicle/plate detection and OCR. Measure frames per event, resolution, detector/OCR invocations, retries, processing time, device power and hosting or ownership cost. The Operations parking simulation can record a placement without invoking that pipeline. Cost per processed scan can be estimated as allocated inference compute, energy and storage divided by completed scans. Cost per visit also depends on scans attempted and repeats. [Recognition implementation](../../../src/Services/IoTService/python-ai/main_live.py).

**How much does a chatbot conversation cost?** First identify the route used. A local rule response, an authorized data read and an external model generation incur different costs. The assistant supports configured OpenAI or Gemini generation. Record provider/model, date, billable input/output units, extra calls for repair or retry, and actual provider rates in the same billing units. Sum each call's billed units times its corresponding rate, then add allocated hosting and tool costs. Divide the total by completed conversations over the same period. Credentials, request bodies and personal records are unnecessary in a cost worksheet. Site-specific usage and invoices are missing. [Model integration](../../../src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/Knowledge/KnowledgeChatGenerator.cs).

**What expenses recur each year?** Separate the site's one-time installation from hosting, database and backup storage, monitoring, connectivity, electricity, maintenance, support staffing, AI, email, map/media usage and payment processing. Record the payer, currency, date, tax treatment, unit, workload and quote or invoice for each line. Gateway fees can depend on payment count, value or both. Record them once. [Payment integration](../../02-architecture/payment-integration/payos.md).

**How might the platform earn revenue?** A fixed per-site software fee, a usage fee, or an agreed share of eligible transactions are proposals for comparison. Evaluate owner economics, platform support cost and the effect of seasonality before negotiating. The sample agreement leaves charges, fee percentages and settlement periods to a commercial appendix. A Driver's monthly parking pass buys parking coverage under its terms and does not establish the Owner's fee to SmartParking. [Partnership terms](../../../FE/public/templates/smartparking-partnership-agreement-draft.docx) · [pass rules](../../01-requirements/business-rules/07-monthly-passes.md).

**How would you calculate an annual cost or percentage?** Use separate low, base and high workload assumptions. State whether “cost” means site cost, platform cost or their combined amount, and define the denominator before quoting a percentage.

| Worksheet line | Inputs and calculation |
|---|---|
| Annual visits | Measured average visits/day × open days/year. For a planning estimate, use occupied space-hours/day ÷ mean dwell hours × open days. Supply measured utilization and opening hours. |
| Annual use | Visits × scans/visit including repeats. For payments use actual online payment count and value. For chat use conversations and model calls per conversation. Capture peak concurrency separately for capacity planning. |
| Upfront cash cost | Sum of surveyed device quantities × quoted unit prices, plus installation, integration and training. |
| Recurring annual cost | Sum of annual fixed services, labor and maintenance, plus each annual usage quantity × its dated unit rate. Avoid counting energy, compute or gateway charges twice. |
| First-year cash requirement | Upfront cash cost + first year's recurring cost. If using depreciation for an annualized view, replace the upfront equipment charge with the applicable annual portion in that view. |
| Cost per visit and revenue share | Annual recurring cost ÷ positive annual visits. For cost as a share of annual gross site revenue, divide relevant annual cost by verified positive gross site revenue and multiply by 100. Use the same site, period and currency. |

No verified site survey, provider bill, signed fee schedule, operating volume, staffing budget or annual revenue was supplied. The worksheet supports a defensible estimate once these inputs exist. No price, token quantity, fee rate or performance measurement is presented as a project result.
