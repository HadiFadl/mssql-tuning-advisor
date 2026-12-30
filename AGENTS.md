# SQL Server Tuning Advisor | project instructions

Build the project described in PLAN.md. The user wants a read-only SQL Server performance advisor that can explain, prioritize and test competing interventions. Keep evidence, inference and measured outcomes separate.

## Start every task

1. Read PLAN.md, the assigned card in tasks/ and progress.json. Run `python tools/plan.py status` and inspect the current diff. Honor the user's scope. With no specific assignment, use `python tools/plan.py next` for the next offline task.
2. Read the relevant sections of reference/SQL_Server_Tuning_Advisor_Plan.md and the named fixtures. The 33 files under reference/ are the original engineering kit. Keep this baseline intact. Place implementation code and new fixtures outside it. Correct a genuine source error in a new version with a regression test and decision record.
3. Write a failing test or a concrete reproduction first. Implement the smallest complete change for the ticket. Continue through its tests and fix failures you introduce. When assigned a milestone, complete its cards in dependency order. A separate deployment, model invocation or database connection requires an authorized environment.
4. Record any unfinished integration step accurately. If a lab is absent, keep working on independent offline tasks within the assigned scope. Never simulate successful validation. Do not commit credentials, customer text or raw plans.

## Boundaries

- Only Advisor.Collector may access a monitored SQL Server. Use a fixed, allowlisted statement catalog and typed parameters. Do not consume arbitrary SQL, paths, targets or model output as commands. Never execute tuning DDL, change Query Store, force a plan, reset counters or replay statements on a monitored instance.
- Use a separate PostgreSQL advisor database. Migrations apply only to that database. A lab runner uses separate credentials, an explicit lab allowlist and sanitized test inputs. Never connect a general coding-agent environment to production.
- Preserve scope, database epoch, interval, plan, execution type, query context and variants. Aggregate waits separately. A missing metric is unknown. Exclude incomplete populations from percentage scoring. Keep raw microsecond averages distinct from already aggregated millisecond totals.
- For analysis rules, test at least one positive case, a misleading alternative and unavailable evidence. A priority score is not a predicted improvement. Compiled plans alone cannot prove actual row counts. Never label an experiment successful without a matching result.
- AI defaults off. Keep model capabilities separate from the coding agent building this repository. No raw logs, plans, SQL or secrets in model inputs. The model cannot execute anything, raise evidence grades or change scope. Return the deterministic result on failure.

## Completion and review

- Run `python tools/plan.py check` from the root. It checks the planning kit and Python reference only. Also run the affected build, unit, integration or browser checks described by the ticket. On Windows, `py -3` can substitute for `python`.
- Once T01 exists run `dotnet build Advisor.slnx` and `dotnet test Advisor.slnx`. From T05 run `npm --prefix web run typecheck`, `npm --prefix web test` and `npm --prefix web run build` for UI changes. Keep CI and this list synchronized with the real commands.
- Update the ticket entry in progress.json with state, evidence, remaining risks and the next step. For done tasks give a nonempty evidence list naming tests and outcomes. Run the plan check again. This file records evidence, it cannot approve a deployment or substitute for tests.
- Report what changed, exact tests and results, blockers and what follows. Preserve unrelated edits. No remote publication, push, paid runs or deployment unless authorized by the user.

## Code review rules

Look for permission escalation, unexpected egress, leakage in logs, query text reaching the web tier, counter resets, multiplied totals, stale index definitions, untested assumptions and incorrect rollback scope. Flag precise affected paths and tests. Do not weaken the reference assertions to make a failure disappear.
