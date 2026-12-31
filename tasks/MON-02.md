# MON-02 | Register fixed collectors and typed telemetry

M2 · offline · Prerequisite T07

## Implement

In `src/Advisor.Collector/Catalog`, `src/Advisor.Core/Telemetry` and collector/core tests, define the versioned descriptor, typed batch envelope, manifest and payload validation; register T07 identity/capture probes and the bounded local dispatcher. Define freshness, coverage, size caps, cancellation and mockable clock/adapter entry points. T07 owns connection policy; MON-10A owns local handoff and API. Use the registry and contract designs in `docs/monitoring/`.

## Verify

Reject unknown IDs/versions, extra parameters, invalid scope, over-budget records and disallowed payloads; distinguish all six evidence states including authoritative empty and partial independent sources. Prove no-target startup remains inert, one active command per target, and no assembly loads archive SQL.
