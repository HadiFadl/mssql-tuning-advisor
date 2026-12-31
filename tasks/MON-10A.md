# MON-10A | Deliver the lab monitoring API and workspace

M2 · offline · Prerequisites MON-03, MON-04, T08

## Implement

Add lab-only opt-in composition, atomic ACL-restricted snapshot handoff (worker writer/API reader), bounded async snapshot repository, typed GET summaries and target-scoped Overview, Activity and Performance under `src/Advisor.Collector/Publication`, `src/Advisor.Api/Monitoring`, `docs/openapi/` and `web/src/`. Reuse Core and preserve the M1 routes/demo. No historical store, browser-triggered sampling, listener beyond loopback, target credentials or SQL connection in API.

## Verify

Worker/API tests cover interrupted publish, corrupt manifest, unknown scoped IDs, stale previous values, no path input and all six evidence states. Browser tests cover mode/scope, wait attribution, blocked or partial panels, drill-down, keyboard and both original synthetic fixtures. T09 supplies live reconciliation.
