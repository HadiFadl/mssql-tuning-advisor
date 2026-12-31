# M1-P architecture review request — decision pending

This document is a **request**, not an approval. Scope: planning and static assessment only. The accepted M1 functionality and screenshots remain unchanged. Source baseline `development` / `origin/development` at `01b9e4ec4c3e668eb638047758b869cc56458f9c` was clean before planning edits.

## Decisions for owner/DBA

1. Confirm standalone SQL Server 2022 Developer as the only M2 lab version and approve an isolated observer/operator environment separately from this review. Confirm actual right set for each required DMV, cross-database visibility policy, certified TLS name and operator-managed allowlist. T06/T09 cannot run without this.
2. Review the proposed M2 **lab-local atomic snapshot handoff** (separate worker writer/API reader identities, loopback-only API, no API SQL credentials). Approve its use only for the lab vertical slice; M3 moves to separate advisor PostgreSQL and target-bound mTLS ingestion. If worker/API must run on separate hosts immediately, revise MON-10A and M2 estimates before implementation.
3. Calibrate source intervals, caps and operational thresholds from [overhead policy](../monitoring/testing-and-overhead.md) and [rules](../monitoring/health-and-correlation.md). Query Store T08 and MON-03/04 are required; Agent, AG, security role inventory, physical-index scans, logs and raw plan/text are not M2 requirements.
4. Decide allowed monitored metadata visibility: state permissions may expose other databases despite source filtering. If that is unacceptable, request independently reviewed DBA-installed signed projections, or disable the affected source. The worker never installs permissions or requests elevated grants.
5. Confirm privacy policy for names, daily review notes and incident retention; current defaults are no raw query/log/plan/client text, scoped opaque IDs, 30-day detailed and 180-day daily trend proposal. Decide data deletion and backups before M3/T17.
6. Confirm M2-R reviewer roles and required evidence in [M2 acceptance](../M2.md). An approved plan does not authorize live access or any measured performance statement.

## Traceable work and limitations

- [Static audit](../monitoring/script-audit.md) covers every source SQL and README; [traceability](../monitoring/traceability.md) identifies adaptation or rejection. Files are preserved byte-for-byte in `reference-dba/original/`; hash inventory is checked by the planning validator.
- [39-card graph](../../TASKS.md) includes preserved T01–T25, 11 MON tasks and M1-P/M1-P-R/M2-R gates. T07 is the exact next **offline** implementation card after explicit approval; T06 is first M2 lab card after approval **and separate lab authorization**. Neither is underway.
- T18, T19, T22, T23 and MON-06 remain optional. T10 cannot claim PostgreSQL integration without a disposable advisor store. M2-R remains pending until real lab evidence. No original DBA script, SQL Server, PostgreSQL, model or external provider was executed/connected for this planning task.

## Reviewer verdict template (complete later)

| Field | Decision |
|---|---|
| Reviewed commit and scope | Pending |
| Owner/DBA role and approval evidence | Pending |
| M2 lab authorization (separate) | Pending |
| Policy amendments and issue links | Pending |
| Approved / changes requested / rejected | Pending |

Do not mark `M1-P-R` done until the owner explicitly states approval and the reviewed commit and decision are recorded.
