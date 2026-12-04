# Screens to capture for the manual

**MANUAL ACTION REQUIRED.** These are intended filenames for screenshots from the presentation build. Each row identifies the required screen and visible result. Save real captures in this directory after recording release SHA and capture time, then link them at the corresponding manual task. Use synthetic data, hide email addresses and redact codes, payment QR content, live provider references and private locations. Keep field labels, units, status badges and navigation visible.

| Role | Screen and required state | Intended filename |
|---|---|---|
| Guest | Home → Find parking, public map center, CAR and current results visible | `guest-public-map.png` |
| Driver | Sign-up and verification screen after submission, code field empty | `driver-registration-verification.png` |
| Driver | Sign-in form with empty credential fields and sign-in control | `driver-sign-in.png` |
| Driver | Profile → My Vehicles showing a demo CAR as active | `driver-vehicles.png` |
| Driver | Search with a paired future interval, selected filters, price unit and availability state | `driver-search-interval.png` |
| Driver | Site layout with an eligible named bay and the intended interval | `driver-slot-selection.png` |
| Driver | Reservation review before acceptance, showing slot, vehicle, price, deposit and expiry | `driver-reservation-quote.png` |
| Driver | Pending positive hold and deadline with QR payload fully covered | `driver-hold-and-payment.png` |
| Driver | Reservation progress with the service-confirmed terminal outcome | `driver-reservation-result.png` |
| Driver | Booking history with a linked reservation and distinct completed session | `driver-reservation-session-history.png` |
| Driver | Payment history with period, settled amount and available download | `driver-payment-history.png` |
| Driver | Pass Marketplace with selected vehicle, current price and coverage conditions | `driver-monthly-offer.png` |
| Driver | My Passes showing active site, vehicle and validity dates | `driver-active-monthly-pass.png` |
| Driver | Full-coverage reservation review showing original charge, coverage and amount due | `driver-covered-reservation.png` |
| Driver | Support ticket with a safe subject and current thread/decision | `driver-support-ticket.png` |
| Driver | Financial appeals tab with an eligible item or recorded decision | `driver-financial-appeal.png` |
| Driver | Notification bell showing a safe notification or a verified empty inbox | `driver-notifications.png` |
| Driver | Assistant giving a permitted answer or search card, no private chat history | `driver-assistant.png` |
| Owner applicant | First-site setup with demo model and entrance pin selected | `owner-first-site.png` |
| Owner applicant | Submitted application awaiting review, personal fields obscured | `owner-pending-review.png` |
| Owner | My parking lots showing the first site’s publication result | `owner-map-publication.png` |
| Owner | Parking Structure with floor, child zone, selected model bay and registration controls | `owner-slot-registration.png` |
| Owner | Matching 3D model with the corresponding registered bay identifiable | `owner-registered-3d-bay.png` |
| Owner | Operational policies with site, applied revision and effective time | `owner-site-policy.png` |
| Owner | Rates showing site, CAR, active hourly rate and effective revision | `owner-car-tariff.png` |
| Owner | Operator roster showing site assignment and invitation status | `owner-operator-invitation.png` |
| Owner | Monthly plan with published terms, saved price and open sales | `owner-pass-sales.png` |
| Owner | Financial view with site, reporting period, monthly collections and parking revenue in VND | `owner-revenue-period.png` |
| Operator | Gate Check-In with matching site, plate and reservation or reviewed walk-in | `operator-check-in.png` |
| Operator | Lot Status & 3D Map after Scan now, with the car’s actual bay visible | `operator-simulated-scan.png` |
| Operator | Checkout with prepared fee and selected collection method, all real payment details removed | `operator-checkout-fee.png` |
| Operator | Completed visit with exit time and released bay view for the same session | `operator-recorded-departure.png` |
| Admin | Applications with verified first-site details and review controls | `admin-application-review.png` |
| Admin | Applications with saved approval decision and provisioning status | `admin-owner-decision.png` |
| Admin | User management showing the User and Account states separately | `admin-user-and-account.png` |
| Admin | Platform policy console showing revision, status and effective time | `admin-platform-policy.png` |
| Admin | Audit log filtered to a safe demo event with its time and action visible | `admin-audit-event.png` |

The existing [sign-in](../../../../FE/docs/responsive-evidence/Sign-In-light-1440.png), [sign-up](../../../../FE/docs/responsive-evidence/Sign-Up-light-1440.png) and [Owner approval](../../../04-testing/reports/evidence/SP197_Admin_Final_Decisions.png) images are historical interface illustrations. Their associated [responsive report](../../../../FE/docs/RESPONSIVE-ADAPTIVE-UI-REPORT.md) and [Owner QA report](../../../04-testing/reports/SPARK-197_QA_Test_Report_2026-10-29.docx) describe the original evidence. A teammate should compare the live screens with these references and walk through the manual without coaching before release sign-off. The manual compiler and capture coordinator are unassigned.

The [Guest assistant example](guest-assistant-qa-2026-12-02.png) preserves the original PNG from R-PW01 in the [2 December chatbot QA report](../../../04-testing/reports/SPARK273_AI_Chatbot_General_QA_Report_2026-12-02.docx). Its public FAQ panel illustrates the question field and sign-in prompt. The Driver assistant capture listed above still requires a presentation-build session with safe sample data.
