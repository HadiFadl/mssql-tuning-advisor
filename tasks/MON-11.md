# MON-11 | Correlate operational and query evidence

M4 · offline · Prerequisites T14, MON-08

## Implement

Create bounded deterministic hypothesis and timeline projection under `src/Advisor.Core/Monitoring/Correlation` and an investigations read model under `src/Advisor.Api/Monitoring`. Link verified scope, epoch and window evidence, show alternatives, negative evidence and next checks; reuse REG-01, LOCK-01 and QRY-01. Optional later event facts can enrich the same model without a hard dependency.

## Verify

Test observed versus inferred, drift/skew, false correlation across replicas/databases, incomplete chains, stale catalog, volume-only changes and a two-signal positive. Require evidence citations on every hypothesis; no attribution from matching hash or timing alone.
