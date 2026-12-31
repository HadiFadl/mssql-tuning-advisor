# MON-08 | Assess operational health from historical evidence

M4 · offline · Prerequisite T12

## Implement

Add versioned typed rule policies, evaluations and explanations in `src/Advisor.Core/Monitoring/Rules`, advisor persistence, `src/Advisor.Api/Monitoring` and health panels. Cover core OPS rules in `docs/monitoring/health-and-correlation.md`; admin-managed policies initially via validated deployment settings. Keep applicability and evidence state separate from severity. No formula or SQL inputs and no target changes.

## Verify

Core/store/UI tests cover threshold edges, startup continuity, planned maintenance, complete empty versus denied, history loss, explicit unknown, repeated breach/recovery and policy revision with preserved historical evaluations. Require DBA policy review before live use.
