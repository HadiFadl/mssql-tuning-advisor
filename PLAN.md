# SQL Server Tuning Advisor
## A build plan for Codex or another coding agent

**Start with one decision a DBA can verify.** Build a local web application that ranks two synthetic queries, shows its calculations and explains why a rewrite may avoid an unnecessary index. After that demonstration works, connect the same analysis pipeline to an isolated SQL Server 2022 database.

This plan is ready for implementation. The accompanying project contains 25 task cards, a portable reference implementation and a progress tracker. The .NET application and production connectors remain to be built. No performance advantage over Microsoft's Database Engine Tuning Advisor (DTA) has been demonstrated.

### First instruction to the coding agent

Open the extracted project root containing AGENTS.md. Give the agent this assignment.

> Read AGENTS.md, PLAN.md and docs/M1.md. Implement M1, tasks T01–T05, in order. Run the supplied reference tests first. Build the local .NET 10 API and React/TypeScript dashboard using the two synthetic input formats. Demonstrate Q42, including why the existing index covers it, and a counterexample where the advice changes. Run the affected tests and browser checks. Record actual evidence in progress.json. Keep databases and models disconnected. Stop at the M1 demonstration and report any remaining gaps.

For a short first session, assign only T01. For a subsequent session, use the last progress record and the next eligible ticket. The whole project can be opened by another agent without access to the original conversation.

### Product decisions carried forward

A DBA should be able to select a database and time window, understand which queries consume the most resources and decide which experiment to run. Each finding must connect the source query, plan, window, rule version and evidence. A recommendation can be a rewrite, an index candidate, a blocking investigation, a request for more evidence or no change.

- Use Query Store history first, complemented by transient dynamic management views, wait information, catalog snapshots and scoped optional event and log readers. Report coverage and uncertainty.
- Encode the published techniques of Pinal Dave, Brent Ozar, Erik Darling and other specialists as independent rules with counterexamples. Preserve the source links and version assumptions. Review each rule with a DBA.
- An index proposal must account for nearby indexes, leading keys, includes, filter semantics, implicit clustered keys, writes, storage and other consumers. The app must be able to explain why a tempting change was withheld.
- Run the deterministic advisor with AI off. Optional local Ollama or an approved provider can suggest explanations and experiments after a finding exists. The coding agent developing this project is separate from these runtime providers.
- Validate in a dedicated lab. A DBA controls any external production change. A priority score describes observed exposure. Only measured tests can support a savings claim.

### Build order and review checkpoints

The original 16-week estimate assumed one experienced engineer, DBA support and an available lab. Retain it as a rough planning envelope. The order below puts a database-free demonstration first. It makes no assumption that a coding agent can compress lab access, workload collection or observation time.

| Milestone | Tasks | Deliverable and review checkpoint |
|---|---|---|
| M1 · Offline web demo | T01–T05 | Build the solution, calculations, bounded recommendation, demo APIs and browser view. Both input formats produce identical Q42 results. |
| M2 · SQL Server connection | T06–T09 | A DBA prepares a disposable SQL Server 2022 Developer lab. The worker checks identity and permissions, reads complete Query Store intervals and reconciles a live report independently. |
| M3 · History and collection | T10–T12 | Store facts in PostgreSQL, version index definitions and schedule bounded collection. A retry, restart or source gap cannot inflate totals. Measure monitoring overhead. |
| M4 · Query and index advice | T13–T16 | Parse T-SQL and plans in the worker. Explain regressions, blocking and predicate issues. Compare candidate indexes across queries. Test false positives and abstention. |
| M5 · Internal MVP | T17–T19 | T17 joins the live lab and review UI with scoped access, evidence snapshots and audit. Optional T18 adds logs and events. Optional T19 expands diagnostics. |
| M6 · Comparative evaluation | T20–T21 | Check correctness and compare against DTA in a controlled lab. Retain unfavorable and inconclusive outcomes. |
| M7 · Optional extensions | T22–T23 | Evaluate model assistance separately from rules. Validate SQL Server 2019 and 2025 only on the combinations tested. Neither extension blocks the 2022 core. |
| M8 · Pilot readiness | T24–T25 | Exercise recovery, upgrades, target isolation, rollback and operating budgets. The owner separately authorizes an observation-only pilot and reviews a full business cycle. |

**First useful release** — A working T17 is the internal MVP. It can diagnose a real lab workload without an AI provider. A full M6 comparison is required before making a competitive claim. Keep optional modules disabled unless they pass their own checks.

### M1 in five coding assignments

| Ticket | Change | Evidence the reviewer should request |
|---|---|---|
| T01 | Scaffold Advisor.slnx, a pure Core library, API, inert worker, test projects and continuous integration. | Clean restore, build, tests, loopback health check and no unexpected worker connection. |
| T02 | Port weighted aggregation to C#. Keep pre-aggregated milliseconds separate from raw microsecond averages. | Both fixtures agree on all regular, aborted and failed groups. Multiple wait categories do not multiply runtime. |
| T03 | Implement the bounded date-range and existing-index checks with rules QRY-01 and IDX-02. | A covering prefix suppresses duplicate advice. Changing that prefix changes the test recommendation. Incomplete evidence triggers abstention. |
| T04 | Serve fixture-only review endpoints as typed records. | Schema validation, unknown-ID tests, demo-disabled behavior and no execution endpoint. |
| T05 | Add the workload table, detail view, evidence cards, alternative and validation checklist. | Browser tests at two widths, keyboard operation, partial-data behavior, screenshot and repeatable local startup. |

The synthetic fixture ranks Q77 above Q42. Q77 has no bound diagnostic features. The app should say so. Q42 has 1,200 successful calls, 36 seconds of CPU, 240 seconds of summed duration and 1.8 million logical page reads. Its priority is 18.5 points. Measured savings remain unknown.

For Q42, compare a YEAR expression on the order timestamp with a typed UTC half-open range over the same year. The existing customer and time keys plus included amount and clustered locator cover the requested output. Withhold a duplicate index. If the amount column is missing, compare rewrite-only and additional coverage in a lab. The example assumes validated dates and a simple order.

### Technical ownership

| Area | Responsibility | Avoid |
|---|---|---|
| Advisor.Core | Typed facts, deterministic scoring, versioned rules and candidate comparison. | Connections, model calls and environment-specific assumptions. |
| Advisor.Collector | .NET 10 worker, Microsoft.Data.SqlClient, fixed typed templates, ScriptDOM, XML parsing and local redaction. | User-provided commands, direct production changes or unrestricted log paths. |
| Advisor.Api and web | ASP.NET Core, OIDC, target-scoped reviews, evidence and React/TypeScript UI. | Credentials in the browser or endpoints that execute tuning actions. |
| Advisor.Store | Npgsql, PostgreSQL, migrations, transactional ingestion, audit and retention. | Writes to monitored SQL Server databases. |
| Lab runner | Approved synthetic replay, correctness checks, DTA and matched experiments. | Access to production or replay of arbitrary captured text. |
| Optional model adapter | Local Ollama or approved hosted provider with typed evidence, schema validation and safe fallback. | Unredacted SQL, plans, identifiers, secrets and tool authority. |

Use one repository and a modular application. Keep worker credentials separate from the API. Run a real lab report locally until scoped identity and review controls are in place. Prefer existing components over introducing new services prematurely.

### How to run the project with a coding agent

Use a fresh task or a small group from the same milestone. The agent should inspect current changes, reproduce the baseline, implement the bounded change, run the relevant tests and leave evidence. A second review pass can examine the diff against the specific acceptance criteria. Keep the original examples available to detect drift.

The following planning commands run from the extracted project root using Python 3.10 or later. On Windows, py -3 can replace python.

```sh
python tools/plan.py check
python tools/plan.py status
python tools/plan.py next
python tools/plan.py prompt T01
```

The helper checks the original reference suite, the two fixture paths, dependencies and progress records. It prints work instructions without running a coding agent or touching a database. For application work, run the separate .NET tests and UI checks defined in AGENTS.md. A skipped integration test is an outstanding check.

**When SQL Server is unavailable** — Complete M1. Then work on the connection policy and fixture adapters T07–T08, catalog model T11 and offline analysis T13–T16. A disposable PostgreSQL service enables T10 independently. Keep the SQL Server lab tasks open. No mock result validates the SQL templates.

**When switching agents** — Use the same files, branch and progress record. Ask the new agent to read AGENTS.md and PLAN.md, inspect the working diff and reproduce the last relevant test. Preserve edits and avoid rebuilding already accepted components. A local branch or pull request per reviewable change makes rollback easier.

### Evidence and release criteria

1. **Numerical correctness.** Keep runtime and wait measures at distinct grains. Preserve time boundaries, data scope, variants and source lifetime. Never infer per-execution percentiles from Query Store means. Suppress percentages for incomplete coverage.
2. **Data and access controls.** Check TLS validation, permissions and allowed targets in a disposable lab. Fail closed on ambiguous binding. Confirm production writes are technically unavailable. Keep customer data outside agent prompts, repository history and test reports.
3. **Recommendation quality.** For every rule, exercise a positive case, an attractive but incorrect interpretation and missing evidence. Review the impact on other workloads, including writes and month-end processing. Preserve the alternative of making no change.
4. **Fair comparison.** For unchanged SQL, compare baseline, deduplicated hints, DTA and expert rules under equivalent storage and workload budgets. Separately compare the end-to-end DBA workflow with rewrites and optional model assistance. Measure CPU, user latency, writes, storage, validation costs and review time. Never attribute a rewrite benefit to index selection.
5. **Pilot limits.** Confirm thresholds with the workload owner before testing. The engineering design proposes 10% median CPU improvement under equal work, no critical or write p95 regression above 5%, no new timeouts or deadlocks, and monitoring overhead below one percentage point of mean CPU and 2% of critical p95. These are example gates, not measured outcomes.

### Handoff inventory

The project includes the original design in Markdown, 14 draft SQL templates, nine proposed rules, a source register, JSON contracts, synthetic data, a benchmark protocol, the 19-test Python reference and the earlier backlog. TASKS.md maps all original tickets to new work orders. The additional fixture tests the SQL-style input shape. See docs/M1.md for precise acceptance cases and docs/PROMPTS.md for implementation, review, resumption and lab prompts.

**Sources for implementation.** Consult the included reference/planning/references.json and reference/SQL_Server_Tuning_Advisor_Plan.md for the original technical research. See [OpenAI’s AGENTS.md guide](https://developers.openai.com/codex/guides/agents-md/) for project instructions and [Microsoft’s Query Store wait categories](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-wait-stats-transact-sql?view=sql-server-ver17) for the second fixture.