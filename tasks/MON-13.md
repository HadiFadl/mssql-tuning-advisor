# MON-13 | Manage incidents and deduplicate alerts

M5 · offline · Prerequisites T17, MON-11

## Implement

Add scoped incident grouping, transactional deduplication, lifecycle audit and in-app notifications under `src/Advisor.Store/Incidents`, `src/Advisor.Api/Incidents` and `web/src/`. Accept optional T18 event references and allow checklist cross-links when available. No external notification egress or remediation in this card.

## Verify

Test concurrent/replayed alerts, quiet-period reopen, distinct epochs, maintenance expiry, denied data not clearing an incident, per-object authorization and misleading symptom correlation. Load-check alert flooding with synthetic fixtures.
