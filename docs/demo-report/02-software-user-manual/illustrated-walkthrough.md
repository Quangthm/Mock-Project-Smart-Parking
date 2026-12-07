# SmartParking illustrated software user manual

[Download the English Word manual](smartparking-software-user-manual-v1.1-en.docx) · [Read the English PDF](smartparking-software-user-manual-v1.1-en.pdf).

Version 1.1, prepared on 7 December 2026, replaces the Vietnamese placeholder draft. It contains English instructions and captions alongside **56 embedded original application screenshots** from the guided walkthrough on 4 December 2026. The PDF has 60 landscape A4 pages, including preparation, contents and troubleshooting. Screenshots retain their captured application language and example data.

## Scope

The illustrated tasks cover platform policy activation, Driver registration and vehicles, Business onboarding and draft acknowledgement, Admin approval, slot registration, site policy publication, effective Car tariffs, Operator invitations and sign-in, map publication, discovery, slot selection, and reservation checkout.

The walkthrough ends at the payOS VietQR screen with **Pending payment / Awaiting confirmation**. It does not establish successful payment, a completed reservation, check-in/check-out, refunds, or full product acceptance.

The original image files were located in the local Screenshots folder and matched against the conversation. They are embedded unchanged in the Word file. [Image provenance](illustrated-manual-image-sources.json) records each caption, source filename, dimensions and SHA-256 digest without exposing an absolute machine path. The omitted lower Reservations capture and Parking passes policy capture are excluded.

## Reading the captured examples

- The earlier discovery screens show **Price unavailable** because they were captured before tariff activation. Captions explain the prerequisite and preserve the original evidence.
- The time-picker capture shows a two-hour example with a 30,000 VND estimate. The final checkout is a separate one-hour booking for 15,000 VND; captions distinguish the two.
- The registered vehicle photograph has a different plate from the entered example. The original is preserved and the relevant page calls out the mismatch.
- The historical payment QR expired on 4 December 2026. It is an illustration and must not be used to send money.

## Validation

- All 56 images are embedded, decoded successfully and match their original files by SHA-256.
- DOCX XML and relationships were parsed; embedded media relationships and caption counts were checked.
- The PDF has 60 page objects. The corresponding browser print layout passed checks for missing images and content crossing the page footer on all 60 pages.
- Representative rendered pages were visually inspected, including policy setup, onboarding and the final QR screen.
- Microsoft Word rendering was not available. Word may paginate differently from the supplied PDF.
- No application code changed; application builds and tests were not run.
