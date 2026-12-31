# MON-05 | Add operational snapshot sources

M3 · offline · Prerequisites M2-R, T10

## Implement

In `src/Advisor.Collector/Operations`, `src/Advisor.Core/Telemetry`, store mappings and corresponding tests, add bounded backup, Agent history/activity, tempdb and memory/scheduler descriptors and typed facts. Preserve local history/DST uncertainty, Agent epoch/outcome grain and allocation categories. Use narrow rights, no raw job messages, principals, file paths or arbitrary msdb access. T12 owns live verification and cost.

## Verify

Exercise purged/remote backup history, copy-only policy, retried steps vs final outcomes, stale Agent session, missing Agent, tempdb session/task nonadditivity, null pressure and permissions. Confirm fixtures and store replay by stable scope, units and grain.
