# SQL Server Tuning Advisor | project instructions

Build the project described in PLAN.md. The user wants a read-only SQL Server performance advisor that can explain, prioritize and test competing interventions. Keep evidence, inference and measured outcomes separate.

M1 T01–T05 is accepted as a synthetic offline demo ([review](docs/reviews/M1_ACCEPTANCE_REVIEW.md)). M1-P extends planning for monitoring and DBA workflows. **Do not start implementation until M1-P-R records explicit owner review/approval**; a planning check or eligible ticket is not approval. Read [docs/M2.md](docs/M2.md) and [docs/monitoring/](docs/monitoring/) for the expanded architecture. A lab, deployment, pilot or external service still needs separate authorization. Preserve `reference/` and the byte-pinned owner scripts under `reference-dba/original/` independently; original DBA scripts are not executable collector templates.

## Start every task

1. Read PLAN.md, the assigned card in tasks/ and progress.json. Run `python tools/plan.py status` and inspect the current diff. Honor the user's scope. With no specific assignment, use `python tools/plan.py next` to identify a candidate only after confirming M1-P-R approval; otherwise request plan review instead of coding.
2. Read the relevant sections of reference/SQL_Server_Tuning_Advisor_Plan.md and the named fixtures. The 33 files under reference/ are the original engineering kit. Keep this baseline intact. Place implementation code and new fixtures outside it. Correct a genuine source error in a new version with a regression test and decision record.
3. Write a failing test or a concrete reproduction first. Implement the smallest complete change for the ticket. Continue through its tests and fix failures you introduce. When assigned a milestone, complete its cards in dependency order. A separate deployment, model invocation or database connection requires an authorized environment.
4. Record any unfinished integration step accurately. If a lab is absent, keep working on independent offline tasks within the assigned scope. Never simulate successful validation. Do not commit credentials, customer text or raw plans.

## Boundaries

- Only Advisor.Collector may access a monitored SQL Server. Use a fixed, allowlisted statement catalog and typed parameters. Do not consume arbitrary SQL, paths, targets or model output as commands. Never execute tuning DDL, change Query Store, force a plan, reset counters or replay statements on a monitored instance.
- The collector uses an operator-approved target/port/database policy and verified TLS, explicit limits/timeouts and one active command per target. The API never holds target credentials or connects to SQL Server; the browser never requests a target read. Do not port the archive's dynamic SQL/DBCC batches, raw SQL text, input buffers, XML deadlocks or log messages into the scheduled registry. Preserve missing, stale, partial, permission-denied, unsupported and complete-collection states separately.
- Use a separate PostgreSQL advisor database. Migrations apply only to that database. A lab runner uses separate credentials, an explicit lab allowlist and sanitized test inputs. Never connect a general coding-agent environment to production.
- Preserve scope, database epoch, interval, plan, execution type, query context and variants. Aggregate waits separately. A missing metric is unknown. Exclude incomplete populations from percentage scoring. Keep raw microsecond averages distinct from already aggregated millisecond totals.
- For analysis rules, test at least one positive case, a misleading alternative and unavailable evidence. A priority score is not a predicted improvement. Compiled plans alone cannot prove actual row counts. Never label an experiment successful without a matching result.
- AI defaults off. Keep model capabilities separate from the coding agent building this repository. No raw logs, plans, SQL or secrets in model inputs. The model cannot execute anything, raise evidence grades or change scope. Return the deterministic result on failure.
- Keep monitoring health severity, incident lifecycle, checklist review status, inferred causes and measured tuning outcomes distinct. Missing/hidden rows are not zero or healthy. A sampled blocking chain may be incomplete. No automatic remediation, session termination, index rebuild, shrinking, server configuration or database change.

## Completion and review

- Run `python tools/plan.py check` from the root. It checks the planning kit and Python reference only. Also run the affected build, unit, integration or browser checks described by the ticket. On Windows, `py -3` can substitute for `python`.
- Once T01 exists run `dotnet build Advisor.slnx` and `dotnet test Advisor.slnx`. From T05 run `npm --prefix web run typecheck`, `npm --prefix web test` and `npm --prefix web run build` for UI changes. Keep CI and this list synchronized with the real commands.
- Update the ticket entry in progress.json with state, evidence, remaining risks and the next step. For done tasks give a nonempty evidence list naming tests and outcomes. Run the plan check again. This file records evidence, it cannot approve a deployment or substitute for tests.
- M1-P-R and M2-R are human review gates; record reviewer decision and evidence, never self-approve them or infer live validation from offline tests. Follow [M2 acceptance](docs/M2.md) and milestone guides in `docs/M3.md`–`docs/M8.md`.
- Report what changed, exact tests and results, blockers and what follows. Preserve unrelated edits. No remote publication, push, paid runs or deployment unless authorized by the user.

## Code review rules

Look for permission escalation, unexpected egress, leakage in logs, query text reaching the web tier, counter resets, multiplied totals, stale index definitions, untested assumptions and incorrect rollback scope. Flag precise affected paths and tests. Do not weaken the reference assertions to make a failure disappear.
