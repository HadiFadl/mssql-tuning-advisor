# MON-04 | Collect active requests, blocking and transactions

M2 · offline · Prerequisite MON-02

## Implement

Add bounded fixed samplers under `src/Advisor.Collector/Activity` and deterministic graph projection under `src/Advisor.Core/Monitoring`. Separate requests, raw wait-edge facts, per-database transaction rows and session linkage. Support sleeping blockers, ambiguous and cross-scope nodes, cycles and partial snapshots. Strip SQL, input buffers, client identities and raw resource strings; no target action.

## Verify

Collector/Core tests exercise MARS, parallel duplicate tasks, negative/unknown IDs, session reuse, skew and cancellation. Prove shared transaction log bytes cannot multiply; T09 validates an actual controlled blocking chain and active/idle owners.
