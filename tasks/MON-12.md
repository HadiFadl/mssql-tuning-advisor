# MON-12 | Deliver daily DBA checklists and review history

M5 · offline · Prerequisites T17, MON-08

## Implement

Add versioned templates, day/run materialization, scoped reviewer metadata and prior runs under `src/Advisor.Store/Checklists`, `src/Advisor.Api/Checklists` and `web/src/`. Reuse evidence and health rules; no separate checklist collector. Mark optional not applicable or unavailable with reason and support sanitized notes and expiry.

## Verify

Store/API/browser tests cover duplicate generation and DST, review revision races, stale evidence, denied cross-target reads/writes and preserving prior decisions. Acknowledgment cannot change calculated status or invoke a target action.
