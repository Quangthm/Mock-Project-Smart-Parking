# SmartParking software user manual

[Download the Vietnamese Word manual — version 1.0 draft](smartparking-software-user-manual-v1.0-draft.docx).

Prepared on 4 December 2026 from the guided application walkthrough. The document contains 14 sections covering Driver registration and vehicle management, Owner onboarding, Admin approval and platform policies, slot registration, site policies, tariffs, Operator invitations, map publication, and reservation checkout.

The walkthrough ends at the payOS VietQR screen with **Pending payment / Awaiting confirmation**. It does not establish successful payment, a completed reservation, check-in/check-out, refunds, or end-to-end product acceptance.

## Draft status

The Word file contains 36 captioned screenshot placeholders. Original screenshot files were not available to embed; images requested to be omitted during the walkthrough are excluded from the illustration plan. Supply the original screenshots to finish the illustrated manual, then review page layout in Word before publishing a final version.

Configuration prerequisites are presented before Driver checkout: activate the platform policy, publish the site policy, register parking slots, create an effective Car tariff, and save the entrance location before map publication. Demo values describe the walkthrough and do not define production requirements.

Screenshots must use consistent vehicle data. The walkthrough vehicle photograph showed a different plate from the entered vehicle registration; replace that photograph before final publication. Payment QR codes in a shared manual should be masked or expired, and must not be used to transfer funds.

## Validation

- The committed Word file matches the file delivered in the walkthrough (SHA-256 comparison).
- All nine XML and relationship parts in the DOCX package were parsed successfully.
- Word rendering and screenshot embedding remain unverified. Application builds and tests were not run for this documentation-only addition.
