# SQL Server Tuning Advisor
## Accepted M1 baseline and monitoring extension roadmap

**Start with one decision a DBA can verify.** The accepted [M1 synthetic demonstration](docs/reviews/M1_ACCEPTANCE_REVIEW.md) ranks two queries, shows its calculations and explains why a rewrite may avoid an unnecessary index. M1-P plans an integrated read-only monitoring and DBA workspace, with the same deterministic analysis pipeline. No live connection or production monitoring implementation is part of M1-P.

This plan contains 39 cards (25 original T01–T25, 11 MON implementation tasks and 3 review/planning gates), a portable reference implementation and progress tracker. T01–T05 have passed review; the .NET, API and web synthetic demo exist. Monitored-server connectors, persistent monitoring, SQL Server lab evidence and production readiness do not. No performance advantage over Microsoft's Database Engine Tuning Advisor (DTA) has been demonstrated.

### Review gate and next assignment

M1-P documents the archive audit, architecture and roadmap. The owner must review and explicitly approve it at **M1-P-R** before any M2 implementation. Do not read `python tools/plan.py next` as approval. An approved plan is not authorization for a SQL Server lab, database deployment, credentials, AI or a pilot.

> Read AGENTS.md, PLAN.md, docs/M2.md, docs/monitoring/ and the M1 acceptance review. Verify M1-P-R is done with recorded owner approval. If assigned, implement only the selected approved M2 ticket and its tests, preserving the synthetic demo. A lab card also requires separate approved lab access. Do not start another card merely because it is listed as next.

For a subsequent session, use the last progress record and the approved assignment. A task card is a work order, not target or deployment authorization.

### Product decisions carried forward

A DBA should be able to select a database and time window, understand which queries consume the most resources and decide which experiment to run. Each finding must connect the source query, plan, window, rule version and evidence. A recommendation can be a rewrite, an index candidate, a blocking investigation, a request for more evidence or no change.

- Use Query Store history first, complemented by transient dynamic management views, wait information, catalog snapshots and scoped optional event and log readers. Report coverage and uncertainty.
- Encode the published techniques of Pinal Dave, Brent Ozar, Erik Darling and other specialists as independent rules with counterexamples. Preserve the source links and version assumptions. Review each rule with a DBA.
- An index proposal must account for nearby indexes, leading keys, includes, filter semantics, implicit clustered keys, writes, storage and other consumers. The app must be able to explain why a tempting change was withheld.
- Run the deterministic advisor with AI off. Optional local Ollama or an approved provider can suggest explanations and experiments after a finding exists. The coding agent developing this project is separate from these runtime providers.
- Validate in a dedicated lab. A DBA controls any external production change. A priority score describes observed exposure. Only measured tests can support a savings claim.
- Add operational health and monitoring without re-running the owner-supplied DBA batches. Preserve their bytes in `reference-dba/original/`; translate selected read-only facts into bounded allowlisted projections and typed contracts. [Architecture](docs/monitoring/architecture.md), [audit](docs/monitoring/script-audit.md), [traceability](docs/monitoring/traceability.md), [security](docs/monitoring/security.md) and [test budgets](docs/monitoring/testing-and-overhead.md) are normative for the extension.

### Build order and review checkpoints

The original 16-week estimate assumed one experienced engineer, DBA support and an available lab. It is a historical envelope for the original scope, **not** an estimate for the expanded program. New planning ranges below are engineering person-weeks for one experienced engineer plus separately scheduled DBA review/lab time; parallelism and real observation cannot be compressed by an agent.

| Milestone | Tasks | Deliverable and review checkpoint |
|---|---|---|
| M1 · Accepted demo + planning | T01–T05, M1-P, M1-P-R | Preserve accepted synthetic demo; audit archive and approve revised plan. **Approval pending.** |
| M2 · [Lab monitoring slice](docs/M2.md) | T06, T07, MON-02, MON-03, MON-04, T08, MON-10A, T09, M2-R | Secure worker-only access, typed bounded inventory/activity/Query Store collection, lab-local read-only workspace and independent live reconciliation/review. |
| M3 · [History and collection](docs/M3.md) | T10–T12, MON-05 | Separate advisor PostgreSQL, index catalog and operational snapshots; schedule bounded collection and measure overhead. |
| M4 · [Diagnosis and health](docs/M4.md) | T13–T16, MON-08, MON-09, MON-11 | Parse/bind features, evaluate health, cautious trends and hypotheses, compare index alternatives in Performance. |
| M5 · [Internal DBA workspace](docs/M5.md) | T17–T19, MON-12, MON-13 | Scoped access/reviews, daily checklists and incident lifecycle; optional events and advanced rules. |
| M6 · [Comparative evaluation](docs/M6.md) | T20–T21 | Lab correctness and matched DTA comparison including unfavorable and inconclusive results. |
| M7 · [Optional extensions](docs/M7.md) | T22–T23, MON-06 | Optional AI, engine versions, AG/role/physical-index sources behind independent gates. |
| M8 · [Pilot readiness](docs/M8.md) | T24–T25 | Recovery and observation-only authorized pilot over full business cycle. |

**Effort range (rough, not a commitment):** M2 9–14 engineering weeks plus 1–3 DBA/lab weeks; M3 6–10 + 1–2; M4 7–12 + 1–2; M5 6–10 + 1–2; M6 4–7 + 2–4; optional M7 4–8 + 1–3; M8 readiness 3–5 + 1–2, plus an irreducible full pilot business cycle. Required post-M1 engineering **35–58 weeks** and DBA/lab **7–15 weeks**, not necessarily additive elapsed time; optional M7 adds its own range. Re-estimate after M2 cost and access review.

**First useful release** — T17 plus MON-12/13 yields the integrated internal lab MVP; production-ready observation additionally needs T24 and authorization. M6 comparison is required before any competitive claim. Keep optional modules disabled unless they pass their own checks.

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

Use one repository and a modular application. Keep worker credentials separate from the API. M2 uses a private atomic local snapshot handoff; M3 transitions to the separate PostgreSQL advisor store and authenticated worker ingestion. The API/web read only typed, scoped evidence. The accepted M1 fixture source stays explicit and independent; it never silently substitutes for live data. [Monitoring architecture](docs/monitoring/architecture.md) details the transition and DBA workspace.

### How to run the project with a coding agent

Use a fresh task or a small group from the same milestone. The agent should inspect current changes, reproduce the baseline, implement the bounded change, run the relevant tests and leave evidence. A second review pass can examine the diff against the specific acceptance criteria. Keep the original examples available to detect drift.

The following planning commands run from the extracted project root using Python 3.10 or later. On Windows, py -3 can replace python.

```sh
python tools/plan.py check
python tools/plan.py status
python tools/plan.py next
python tools/plan.py prompt T01
```

The helper checks the reference suite, fixture parity, archive provenance, monitoring task dependency/review gates, documents and progress records. It prints work instructions without running a coding agent or touching a database. For application work, run the separate .NET tests and UI checks defined in AGENTS.md. A skipped integration test is an outstanding check.

**When SQL Server is unavailable** — After M1-P-R approval, offline cards T07, MON-02/03/04, T08 and MON-10A can be implemented and tested with fixtures. T09/M2-R cannot pass without the authorized lab. T10/T11 and subsequent cards follow M2-R rather than being inferred ready. No mock result validates SQL templates.

**When switching agents** — Use the same files, branch and progress record. Ask the new agent to read AGENTS.md and PLAN.md, inspect the working diff and reproduce the last relevant test. Preserve edits and avoid rebuilding already accepted components. A local branch or pull request per reviewable change makes rollback easier.

### Evidence and release criteria

1. **Numerical correctness.** Keep runtime and wait measures at distinct grains. Preserve time boundaries, data scope, variants and source lifetime. Never infer per-execution percentiles from Query Store means. Suppress percentages for incomplete coverage.
2. **Data and access controls.** Check TLS validation, permissions and allowed targets in a disposable lab. Fail closed on ambiguous binding. Confirm production writes are technically unavailable. Keep customer data outside agent prompts, repository history and test reports.
3. **Recommendation quality.** For every rule, exercise a positive case, an attractive but incorrect interpretation and missing evidence. Review the impact on other workloads, including writes and month-end processing. Preserve the alternative of making no change.
4. **Fair comparison.** For unchanged SQL, compare baseline, deduplicated hints, DTA and expert rules under equivalent storage and workload budgets. Separately compare the end-to-end DBA workflow with rewrites and optional model assistance. Measure CPU, user latency, writes, storage, validation costs and review time. Never attribute a rewrite benefit to index selection.
5. **Pilot limits.** Confirm thresholds with the workload owner before testing. The engineering design proposes 10% median CPU improvement under equal work, no critical or write p95 regression above 5%, no new timeouts or deadlocks, and monitoring overhead below one percentage point of mean CPU and 2% of critical p95. These are example gates, not measured outcomes.

### Handoff inventory

The original `reference/` design, 14 draft SQL templates, nine proposed rules, source register, contracts, synthetic data, benchmark protocol and 19-test Python oracle are unchanged. The 21 owner DBA scripts and README are separately pinned under `reference-dba/`. [TASKS.md](TASKS.md) indexes all 39 cards; [docs/M2.md](docs/M2.md) is the next milestone contract. See [docs/M1.md](docs/M1.md) and [M1 acceptance review](docs/reviews/M1_ACCEPTANCE_REVIEW.md) for protected functionality.

**Sources for implementation.** Consult the included reference/planning/references.json and reference/SQL_Server_Tuning_Advisor_Plan.md for the original technical research. See [OpenAI’s AGENTS.md guide](https://developers.openai.com/codex/guides/agents-md/) for project instructions and [Microsoft’s Query Store wait categories](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-wait-stats-transact-sql?view=sql-server-ver17) for the second fixture.
