# SmartParking user manual

[Illustrated English walkthrough — Word](smartparking-software-user-manual-v1.1-en.docx) · [PDF](smartparking-software-user-manual-v1.1-en.pdf) · [Scope and validation](illustrated-walkthrough.md). The walkthrough contains 56 embedded original screenshots and ends at pending VietQR payment.

SmartParking helps Drivers find parking, reserve a space and review payments. Owners configure and operate parking sites, Operators record visits, and Administrators review applications and govern platform policy. Guests can explore the public map before signing in.

Open the address supplied by the demo controller in a browser. The local default is `http://localhost:5173`. Obtain a demo account for your role privately. Each task starts from the role’s dashboard unless it says otherwise. The instructions follow the interface at release `2b6331cd9b7965bd081f1328eda371247884b31d`. Current screenshots and a first-time-user walkthrough still require a teammate. [Capture inventory](screenshots/Capture-Inventory.md) · [Demo accounts and sites](../05-demonstration/SmartParking-Demo-Data-Guide.md)

## Guest and Driver

### Register and sign in

**Before you start.** Use an accessible mailbox and a fresh demo identity for registration. Returning users can go directly to sign-in.

1. On the home page, open **Sign up**, choose the Driver tab and enter your name, email and matching password entries. Complete the displayed verification challenge.
2. Submit the form. Enter the code received at the registered contact and confirm verification.
3. Open **Sign in**. Enter the same credentials, complete any required challenge or second factor, and open the Driver dashboard.
4. From the account menu, open your profile to inspect or update supported contact fields and save the change.

**Expected result.** Your account opens its own dashboard. **Recovery.** If verification is pending, resume the displayed verification step. Check the mailbox and use resend after its countdown. If the account is restricted, follow the stated account status. The archived sign-up image shows an earlier password requirement. Use the requirements displayed by the current form. [Historical sign-up illustration](../../../FE/docs/responsive-evidence/Sign-Up-light-1440.png) · [Historical sign-in illustration](../../../FE/docs/responsive-evidence/Sign-In-light-1440.png)

### Register or remove a vehicle

**Before you start.** Sign in as a Driver. Have the vehicle’s category, Vietnamese five-digit plate and a demo-safe vehicle photo ready.

1. Open the account menu and choose **My Vehicles**. Under **Register a Vehicle**, choose Car or Motorcycle.
2. Enter the plate, check its formatted preview, upload the photo and wait for the upload to finish.
3. Choose **Register Vehicle**. Check **Active vehicles** and any **Pending registrations**. For advance booking, choose an active CAR.
4. To remove an eligible vehicle, select its remove control and confirm after checking the displayed plate.

**Expected result.** The registered or pending status appears in your list. **Recovery.** Use **Refresh** after an uncertain submission. Correct invalid plate format or upload errors. A duplicate or pending ownership claim must be resolved before that plate can be used.

### Find parking now or for a future stay

**Before you start.** Open **Find parking** from the public home page or the Driver dashboard. Have an approximate destination and vehicle category.

1. Choose **My location** and allow access, or move the map and choose **Search this area**. Check the displayed search center.
2. Select **Vehicle type**, radius and any parking type or keyword. Compare **Current availability** first.
3. For a future visit choose **Availability → Choose a stay**. Enter an arrival and a later departure, up to 24 hours apart. Apply price limits or availability-only filters as needed.
4. Open a result. Compare distance, freshness and price units. Current prices may be hourly, whereas a stay estimate covers the selection. Open the site details and proceed to booking for a supported CAR.

**Expected result.** The map and list describe sites matching your selection. A plain count is exact for the reported observation. **At least** gives a proven minimum. **Availability unconfirmed**, **unknown** and **out of date** do not establish an exact count. **Recovery.** Widen the radius, clear restrictive filters or choose a map center if device permission is denied. Select both times again if they are invalid. A motorcycle catalogue result can have unknown availability. Advance booking on this release uses CAR.

### Reserve a space and pay the reviewed deposit

**Before you start.** Sign in as the Driver who owns the active CAR. Use a published site, a compatible real slot and a policy-valid future interval. Use only the demo payment method designated by the controller.

1. From the selected site, start booking and choose the real slot, your vehicle and the arrival/departure times. Continue to **Reservation price and terms**.
2. Check the site, slot, plate, interval, quote expiry, booked amount, coverage and deposit in VND. Select **I accept this price and the reservation terms**, then **Accept terms and reserve** once.
3. In **Reservation progress**, wait for the checks. For a positive deposit, check the payment deadline and the amount on the payable order. Use the in-app QR or the enabled checkout instructions before the hold expires.
4. Read the separate payment and reservation statuses. Wait for **Reservation confirmed**, or record the unsuccessful outcome shown. A confirmed zero-deposit case skips payable checkout and its zero-value receipt can appear later in history.

**Expected result.** **Current booking** or **Booking history** shows the accepted outcome. A confirmed reservation entitles you to the booked stay. Actual parking begins with a gate visit. **Recovery.** Choose **Refresh price and terms** for an expired quote. If the response is missing, use **Retry same request** or **Reconnect**. If payment is received but confirmation is pending, keep that transaction and recheck the original request before starting any other payment.

### Find a booking, parking session or invoice

**Before you start.** Sign in to the Driver account that made the booking or is linked to the visit.

1. Open **Current booking** for pending or upcoming activity. For past activity, open **Booking history → Reservation history** and select a record. Inspect the reservation interval, status, selected slot and price/payment details.
2. In **Parking session history** on the same screen, find the plate and visit. Read recorded entry, exit, status and visit classification. An open visit has no completed departure.
3. Open **Payment history**, choose a date range or status, then open the relevant invoice. **Download PDF** appears for a settled paid invoice that provides a receipt.

**Expected result.** Reservation and visit details describe separate events. A reservation deposit and a departure order may have different identifiers. **Recovery.** Clear filters and confirm account and dates. A plate-only walk-in may be visible only in the assigned Operator’s session list. If an invoice or refund is pending, keep the transaction reference for support.

### Purchase and manage a monthly pass

**Before you start.** Use a registered vehicle of a supported type and a site with an available, priced monthly offer. For a covered advance booking use an active CAR.

1. Open **Passes → Pass Marketplace**, choose a site and view its packages. Select your registered vehicle and read the price, dates, zone limits and daytime/overnight coverage.
2. Choose the monthly purchase control, then open **Monthly pass progress**. Some offer controls are displayed in Vietnamese. Complete the payment for the reviewed order through the approved channel.
3. Check **My Passes** for active status and validity, and **Order History** for purchase progress. If a purchase is still pending, continue that request.
4. To use coverage for advance booking, select the same site and CAR, with the entire proposed stay inside the active entitlement. The supported automatic coverage check requires a whole-site monthly plan with both day and night coverage and no excluded zones. Inspect the actual quote before accepting.

**Expected result.** An active eligible pass can cover a reviewed stay when space is available. **Recovery.** If the offer is absent check the site, vehicle and sales state. If a coverage review is required, select an eligible site and interval or contact support. Yearly purchase is unavailable.

### Get help, read notifications or ask the assistant

**Before you start.** A support ticket needs a booking on your account. Private assistant questions require an authenticated account and enabled reads.

1. Open **Help → Support → Support tickets**. Select a related booking, enter a subject and description, and submit. Under **Your tickets**, open the thread for the decision or to reply.
2. For an eligible financial item, use **Financial appeals**. Choose the specific charge or fine shown, give the requested information, submit, and follow the resulting decision or adjustment state.
3. Open the bell in the navigation bar. Read the item, then refresh if the read status is uncertain. Open the original booking or invoice to confirm its actual status.
4. Open the assistant and ask a parking-rule question. If search is enabled, choose or allow a location, ask for nearby CAR parking and open a returned site. For personal data, ask about your own reservations as Driver. Confirm a booking through the normal booking screen.

**Expected result.** Each screen shows its own ticket, appeal, notification or answer state. A financial appeal decision can precede actual refund settlement. **Recovery.** Verify the selected booking and account, refresh the thread, or return to public search if assistant/provider data is unavailable. Avoid sending payment details or verification codes in a ticket or chat.

![Earlier QA capture showing the Guest assistant on the SmartParking landing page, with its public FAQ answer above the question field](screenshots/guest-assistant-qa-2026-12-02.png)

**Guest FAQ example, 2 December QA run.** The Guest asked “What is SmartPark?” in Vietnamese. The answer describes finding parking, reserving and following visits and transactions. Use **Ask a question…** at the foot of the panel to continue. The sign-in prompt above the messages tells Guests how to reach their own vehicle or reservation data. This image is the original R-PW01 capture from the team’s earlier build. [Historical chatbot QA report](../../04-testing/reports/SPARK273_AI_Chatbot_General_QA_Report_2026-12-02.docx)

## Parking Owner

### Submit the first site for review

**Before you start.** Have a new business contact, mailbox, authorized first-site details and an entrance location ready.

1. Choose **Sign up** and the business/Owner tab. Enter contact and business details, select the appropriate lot type and complete the sign-up challenge.
2. Continue parking lot setup. Choose the matching layout/model, supply the lot’s name and address, and use **Set entrance pin** on the map. Review the requested capacity, operational details and terms.
3. Open **Read and sign draft**, review and acknowledge the draft agreement. Return to setup and save the first-lot application.
4. On **Verify email**, enter the received code. Show the pending application and wait for Admin review. Once approved, sign in and inspect the first site.

**Expected result.** The Admin sees the proposed first lot and verification status. After approval the Owner can inspect the provisioning result. **Recovery.** Resume the saved setup through the registration recovery prompt. Use resend after its countdown. The draft agreement may only be available in the browser where it was created.

### Configure the first site and publish it to the map

**Before you start.** Use the approved Owner account with the provisioned first site.

1. Open **Sites** or **My parking lots**, select the correct site and open its edit/details action. Check its name, address and entrance coordinates. Save only intended changes.
2. Use **Parking Structure** for the selected site. Configure the required floor, zone, slots and model using the next task. Configure the effective site policy and CAR tariff as described below.
3. In **My parking lots**, open the lot actions, choose **Publish to map** and confirm. Read the publication result.
4. Open the public map at the lot’s entrance location. Choose CAR and search the area to check whether the site is discoverable and what availability it reports.

**Expected result.** You can distinguish the saved site, publication state and actual search response. **Recovery.** Check the entrance pin, model, inventory, effective policy and price, publication and Operations readiness. Recheck publication after editing a publication-sensitive field. Raise missing projection/readiness evidence with the environment owner. Additional-site approval is a separate workflow.

### Register slots and inspect the 3D layout

**Before you start.** Have an owned site, model with named bays and a floor/zone ready.

1. Open **Parking Structure** and select the site. Create or select its floor and child zone. Confirm the displayed 3D model matches the site’s indoor, outdoor or basement layout.
2. Expand **Slot registration**. Search unregistered bays, select the model meshes to represent real slots, and check each slot code.
3. Select **Owning unit**, **Slot type**, compatible categories and an explicit **Primary category**. Submit the selected registration and read the per-bay result.
4. Inspect the registered list and locate the same named bay in the 3D view. Reopen the site to verify its saved structure.

**Expected result.** The registered code belongs to a specific site and structural unit. **Recovery.** For a partial batch, correct and retry failed items only. Check the model and current floor if the mesh cannot be found. See the existing walkthroughs for structure and visualization. [Structure guide](../../04-testing/postman/SPARK-238-manual-test-guide.md) · [3D guide](../../04-testing/postman/SPARK-228-manual-test-guide.md)

### Set a site policy and an effective tariff

**Before you start.** Use an owned lot with an applicable platform policy. Know the approved values, vehicle category and activation time.

1. Open **Policies** and choose the **Parking lot** under **Operational policies**. Review effective platform values and allowed site overrides, including the site’s late-arrival setting.
2. Change the permitted fields, choose **Save draft**, select immediate or scheduled effect and **Publish**. Check the resulting revision and effective time.
3. In the rates section for that same site select CAR, then **Create tariff** or **Edit tariff**. Fill the name and applicable time blocks/rates, choose the effective time, save and inspect the active or scheduled revision.

**Expected result.** The operational policy and tariff have identifiable effective revisions. The **Edit preview draft** control holds free-text preview content on the page. **Recovery.** Correct out-of-bound values or incomplete time blocks. For a missing booking price, check site, vehicle type, revision and time window before asking a Driver to retry.

### Invite site Operators

**Before you start.** Use an Owner with roster access, an active site and a fresh demo contact for the Operator.

1. Open **Operators**, select the create/invite action, enter the requested name and email, and choose the work site. Submit once.
2. Refresh the roster and inspect the assigned site and invitation status. The invitee verifies their email and chooses their own password before signing in.
3. If eligible, resend the existing invitation from the roster. Use the Operator’s own session to verify site access.

**Expected result.** The invitation is queued with the fixed Site Operator role. **Recovery.** Check duplicate email, site and roster permissions. Current site reassignment cannot be saved through this screen. [Roster and role guide](../../04-testing/postman/SPARK-237-manual-uat-guide.md)

### Publish monthly offers and read revenue

**Before you start.** Select an owned site with the intended coverage and approved price. Reporting requires collected financial records for the selected time range.

1. Open **Parking passes** and select the site. Enter a monthly plan’s vehicle types, site/zone coverage and daytime/overnight terms. Choose **Save draft**, then **Publish saved draft**.
2. Set the required vehicle prices with **Save prices** and open sales under **Sales availability**. Check the actual offer as a Driver before inviting a purchase.
3. Open **Financial**, select the site, **From date**, **To date**, and **Apply dates**. Read **Monthly pass revenue** separately from **Reservation and walk-in revenue**. Check the currency, reporting period and collected/refunded amounts.

**Expected result.** The Driver sees an eligible offer for sale and the financial view reflects the chosen site/period. **Recovery.** Reload the plan if its revision changes. Use **Clear dates** or **Refresh** if expected rows are missing. A pending order or planned reservation does not establish income.

## Operator

### Check in a reserved CAR or walk-in

**Before you start.** Use an active Operator assigned to the site. Prepare a reserved plate inside its permitted arrival window, or a distinct eligible walk-in without an open visit.

1. Choose your assigned site, then **Gate Check-In**. Enter the plate in the lookup, or use **Upload image** with a permitted sample if recognition is configured. Confirm the plate returned.
2. Inspect the matched reservation, site and arrival window. For a walk-in, check the identified plate, vehicle type and eligibility before continuing.
3. Choose **Confirm Check-In** and review the confirmation. Read back the newly active session.

**Expected result.** The gate observation opens a visit. A reserved visit links to its reservation. **Recovery.** Check the site, plate, arrival time and existing open sessions. If recognition or camera access fails, enter the plate manually. The scripted gate journey uses simulated observations.

### Locate an admitted car on the layout

**Before you start.** Have a site-scoped open, unlocated CAR and eligible registered inventory.

1. Open **Lot Status & 3D Map** for the assigned site and check for an unlocated CAR.
2. Choose **Scan now**. The simulation processes the oldest unlocated CAR. Read the resulting location and actual bay from the refreshed session/layout.
3. Inspect the same bay on the model. If a linked reservation exists, compare its selected slot separately.

**Expected result.** Operations records an observed bay and occupation in the simulation. **Recovery.** If another CAR was located first, inspect that visit before another scan. On a timeout, reread session state first. If the view is stale, reconnect, check the site/model and reload. [Monitoring and recovery guide](../../04-testing/postman/SPARK-244-manual-test-guide.md)

### Check out and record departure

**Before you start.** Find the active session at your assigned site. Have the applicable fee and, for a reserved visit, the reservation deposit record.

1. Open **Gate Check-Out**, identify the plate and review the linked visit, entry time, fee and applicable coverage.
2. For a reserved paid visit, compare the deposit already collected with the displayed amount. On this release the departure calculation omits the reservation prepayment. If the amounts do not reconcile, stop collection on that example and record both references.
3. For a reconciled walk-in or supported covered visit, use the correct payment option. **Confirm Cash** records an actual cash collection in the workflow. Use a designated test option only in the authorized demo environment. Wait for settlement and recorded departure.
4. Inspect the exit time in session history and reread the lot to see which occupied bay was released.

**Expected result.** A closed visit has a recorded exit and its occupied space clears. A payment return page alone is insufficient. **Recovery.** If payment is pending, restore the existing checkout and read its current state. An unknown collection should be reconciled before attempting a different channel.

## Administrator

### Review an initial Owner application

**Before you start.** Sign in as an active Admin. Have the verified application and first-site setup. For the local draft agreement, use the browser retaining the Owner draft.

1. Open **Applications → Pending Review**. Locate the applicant, inspect **Contact**, **Lot setup**, **Terms**, the first-lot summary and the submitted model.
2. Choose **Review contract**. Inspect the Owner acknowledgment and acknowledge the draft where available. Return to the application and enter an optional review note.
3. Choose **Approve** or **Reject** as appropriate and read the decision. For the demo approval, confirm that the Owner can subsequently sign in and see the first site.

**Expected result.** On approval, User Service records the review intent and asks Facility to provision this application’s first site. After provisioning succeeds, User Service finalizes the approved account and tenant and queues the notification. Check account access and delivery independently. **Recovery.** An incomplete contact or setup blocks approval. Resolve missing draft information in the originating browser. If provisioning returns a temporary service error (503), the saved intent can be retried after Facility recovers. Reopen the same application and retry its approval. [Historical approval evidence](../../04-testing/reports/evidence/SP197_Admin_Final_Decisions.png)

### Manage a user or account

**Before you start.** Use an authorized Admin and the correct target identity. For a demo use a dedicated test account independent of the Operators/Drivers on stage.

1. Open **User management**, locate the user, and open their detail panel. Inspect the User status and its individual Accounts.
2. Select the appropriate user-wide lock/disable action or the specific Account disable action. Review the target and requested reason, then confirm only the intended administrative change.
3. Refresh the record and check the status at the same scope. Use the corresponding unlock or re-enable action when the approved restriction ends. Use **Audit log** for available recorded events.

**Expected result.** The selected restriction is visible at its own scope. **Recovery.** Refresh stale details, check authority and sole-Admin protection, and preserve the service error if the action is refused. No assisted password recovery workflow is promised.

### Review and activate a platform policy

**Before you start.** Have an active Admin, an approved policy value and its effective time.

1. Open **System configuration → Operational Policies** and inspect the active revision. In **Effective Policy** review the current policy for the relevant scope.
2. Create or edit a draft for an editable value, save it and review the revision. Select activation, leave the time blank for immediate effect or enter the actual future time for a scheduled change.
3. Confirm **Activate now** or **Schedule activation**, then check the revision state and effective time. Use the site’s own policy screen to verify any permitted override.

**Expected result.** A draft remains distinct from an effective policy. **Recovery.** An activated revision can no longer be edited. Refresh and create a new draft when a correction is approved. Verify the displayed device time zone before scheduling. [Platform policy guide](../../04-testing/postman/SPARK-340-Admin-Platform-Policies-guide.md)

For service setup, screenshots still needed, and the scenario running on presentation day, see the [data guide](../05-demonstration/SmartParking-Demo-Data-Guide.md), [capture inventory](screenshots/Capture-Inventory.md) and [demo scenario](../05-demonstration/SmartParking-Demo-Scenario.md).
