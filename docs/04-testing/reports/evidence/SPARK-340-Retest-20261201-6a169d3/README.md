# SPARK-340 targeted retest evidence — 01/12/2026

Candidate `6a169d3985bbd7494c7faf1e8de72ed215124a10` (PR #119). QA SPARK-370; bug SPARK-414. Historical run 30/11 is separate.

- 40/40 Deferred + unknown-route regression automated checks; 23/23 PaymentApiErrorHandlingTests; 9/9 targeted Vitest. Counts describe this retest, not new unique identities added to the baseline.
- Payment and frontend built from the new candidate using official Dockerfiles; both containers healthy/HTTP 200. Mixed QA runtime: other unchanged backend services on Windows, isolated QA DB and broker. No full payment inter-service E2E claim.
- `SPARK414-container-api.json`: 2 Newman Folder 02 requests with real Admin JWT, empty 404, 0 bytes, no Content-Type; unrelated route 404 retains JSON NOT_FOUND. `SPARK414-targeted-api.json`: prior local retest, separate.
- `manifest.json`: 15 captures (13 scenario/negative observations, 2 support images), original SHA256 and published SHA256, action/expected/actual/result. Retest browser chrome/session identifiers and local folder details masked in published PNGs; raw originals retained on tester laptop. Historical 40 images are unchanged.
- D01–D04 and D06 verified against updated guide/design/source; D05 re-tested live and with Vitest. D01 owner-only bounds, D02 fail-closed 503, D03 read-only channels/Retry on load error, D04 exact filters and published read-only, D06 ten keys/draft routes/operational_policies. Residual documentation field naming: overrideBound vs bound.
- B01 remains BLOCKED (SPARK-273/U19), B02 remains BLOCKED/outside targeted scope (PR #117), 85 NotExecuted and historical 1 NOT RUN retained. Historical 12 concurrency tests not repeated. No new confirmed functional failure. npm dependency audit reported 10 vulnerabilities (3 moderate, 4 high, 3 critical), not assessed; DevTools errors/warning not investigated. Not a release sign-off.

Full raw logs, TRX, exact source comparison and original captures remain in local QA evidence folder. This directory is the sanitized publication subset; no credentials, raw tokens, private bootstrap or environment files intentionally included. Final evidence audit 11B verified 15/15 original image hashes, required logs, two TRX files and unchanged Reservation index.
