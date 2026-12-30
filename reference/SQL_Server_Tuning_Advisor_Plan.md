# SQL Server Tuning Advisor

**Design and implementation plan**  ·  30 December 2026  ·  Version 1.0

From SQL Server telemetry to a ranked, testable decision about a query or index.

The earlier research report, Authoritative SQL Server Index Design and Query Optimization References, guided the selection of sources, workload checks and examples. The architecture, thresholds, scope, scoring policy and estimates here are proposed engineering decisions.

## 02  /  Which change is worth testing?

Build a read-only advisor for SQL Server DBAs and developers. Its main output is a short, ranked list of investigations. Each entry identifies the workload, shows the evidence, compares alternatives and says what would change the recommendation.

### The first useful release

A DBA registers one SQL Server 2022 instance and selects one primary user database. The app checks visibility, imports complete Query Store intervals, snapshots indexes and waits, then shows the five most consequential cases in a chosen time window. A reviewer can trace each finding to the exact query, plan, interval and rule version.

Start with disk-based rowstore OLTP, including applications with scheduled ETL. Separate interactive hours from batch and month-end windows. Generate additive nonclustered index candidates only for eligible tables. Recommend rewrites, tests or no change for the remaining cases.

### What Microsoft already does

| Tool | Existing capability | Opportunity for this app |
| --- | --- | --- |
| DTA [[01]](#ref-01) | Uses the optimizer for workload analysis and what-if designs. Accepts Query Store, plan cache and workload files. Can consider views and partitioning. | Explain competing diagnoses, test rewrites and compare measured outcomes across business windows. |
| Missing-index hints [[02]](#ref-02) | Expose optimizer estimates for individual statements. They omit key order and include-width costing. Collection stops at 600 groups. | Link to actual workload cost, consolidate overlaps and account for existing indexes and writes. |
| Automatic tuning [[02]](#ref-02) | SQL Server supports plan correction. Azure SQL Database also supports automatic index management. | Recognize forced plans, record regressions and keep production decisions with the DBA. |

### Definition of success

Compare with DTA on the same workload and limits. Record workload CPU, tail latency, write cost, disk usage, analysis overhead and DBA review time separately. An improvement on one metric may come with a loss on another. Current evidence supports building and testing this system. No performance advantage has been demonstrated.

Wang and colleagues found DTA generally more reliable than language models in their SQL Server study. Some model-generated configurations won in measured execution time. The cost of finding those wins belongs in the comparison. Wu and colleagues also show why an apparently beneficial design can regress queries when built. [[23]](#ref-23) [[24]](#ref-24)

> The most valuable first demonstration is a slow query with a missing-index hint where a simpler predicate lets an existing index do the work. Show the reason and the experiment.

## 03  /  How expert practice becomes software

Convert each published technique into a testable rule. Preserve its scope, the observations that support it, and a counterexample where the rule must stay silent.

| Source | Decision to encode | Counterexample to test |
| --- | --- | --- |
| Pinal Dave [[16]](#ref-16) | Check nearby indexes, useful key order and the cost of included columns. Investigate lock waits at the affected object where possible. | A close index differs by filter. A high table update count alone does not establish this index’s cost. |
| Brent Ozar [[17]](#ref-17) | Bring expensive queries, duplicates, index width and write activity into a single review. Collapse repeated hints. | Five similar missing-index rows can describe one access pattern. One wide covering index may make writes worse. |
| Erik Darling [[18]](#ref-18) | Connect wait categories to Query Store plans. Compare equality prefixes, range boundaries, residuals and ordering. | Two equality orders may serve one query equally well. A second query may depend on one prefix. |
| Paul Randal and Kimberly Tripp [[19]](#ref-19) [[20]](#ref-20) | Optimize the index set across the workload. Account for clustered row locators and real storage costs. | A wide clustering key increases secondary index cost. A rebuild threshold alone does not justify action. |
| Rob Farley, Paul White and Erland Sommarskog [[20]](#ref-20) [[21]](#ref-21) | Distinguish coverage from ordered access. Test skew, optional predicates and compile order. | An included column cannot normally supply sort order. Different variants may be appropriate. |
| Adam Machanic [[22]](#ref-22) | Capture live requests, head blockers and transaction context separately from history. | The request with the largest lock wait can be the victim. |

### Rule review process

Keep a catalog in Git with source link, author, review date, version gates, required evidence, conditions, exclusions, action, risk, fixtures and rule owner. A DBA reviews both a positive case and a false-positive case. Re-run fixtures before every release and retain old versions for audit.

Implement these ideas independently. Use public documentation and your own lab examples. Review the exact license and notices before bundling code. Keep optional community procedure imports separate. Do not ingest whole books, paid training or third-party posts into a model without appropriate rights.

### Example knowledge card

IDX-02 checks for a redundant proposal. It requires a current catalog, eligible rowstore keys, equivalent filtering and effective leaf coverage. If the filter is hidden or the index is disabled, report uncertainty instead. A positive test uses matching keys with includes in a different order. The negative test uses a filtered subset.

> The rules are design proposals informed by the authors’ public work. The authors have neither endorsed the product nor supplied the proposed thresholds.

## 04  /  Where each component runs

Use one repository and a modular .NET application. Run the collector under a separate identity near SQL Server. Only the collector can connect to monitored instances. [[15]](#ref-15)

The worker reads approved SQL Server sources over TLS and sends minimized batches to the API. The API writes to the advisor store and runs the rules. The DBA browser talks only to the API. The optional model receives approved facts. A separate lab receives reviewed test manifests.

### Recommended implementation

| Component | Choice | Why it belongs here |
| --- | --- | --- |
| Advisor.Collector | .NET 10 Worker Service, Microsoft.Data.SqlClient, fixed parameterized query catalog. | Windows service with integrated authentication for the first deployment. Local extraction keeps sensitive text close to SQL Server. |
| Advisor.Core | Pure C# rules, ScriptDOM visitors, safe Showplan XML reader and canonical records. | One library shared by collection, analysis and offline fixture tests. No database or model calls inside rules. |
| Advisor.Api and Web | ASP.NET Core APIs, typed services, React and TypeScript, OIDC sign-in. | Serve the web bundle from one origin. Use paged REST endpoints and a collection progress feed. |
| Advisor.Store | PostgreSQL on a separate host, Npgsql, migrations, a durable jobs table and encrypted backups. | Keep analysis writes off the monitored server. Start with one worker per target and PostgreSQL leases. |
| Advisor.Models and Lab | Optional model gateway. A separately deployed replay process can reach approved lab databases only. | Run analysis with both disabled. The lab accepts approved test manifests and has no production connection. |

### Worker protocol

The worker polls an authenticated API over outbound mutual TLS. Jobs contain a target ID, collector template ID, UTC bounds and limits. The worker resolves these against its local allowlist and rejects free-form commands. It uploads a batch with an idempotency key, payload version, row counts and coverage. Acknowledgment follows commit. A bounded encrypted spool can retry an interrupted transfer.

> Keep scheduling, rules and storage in one deployable API initially. Separate credentials and network access where the risk changes. A message broker and vector database can wait.

## 05  /  Enroll a server with limited access

Use an approved host, explicit port, database allowlist and secret reference. Let the collector test each source separately. A permission gap disables dependent findings and remains visible to the reviewer.

### Enrollment sequence

1. Register the endpoint through an administrator-only workflow. Resolve it against permitted network ranges. Bind the worker certificate and identity to that target. Reject arbitrary browser connection strings and user-provided SQL.

2. Prefer a dedicated Windows service identity or gMSA. If SQL authentication is necessary, retrieve the secret from a vault at runtime. Set `Encrypt=True` and `TrustServerCertificate=False` with a trusted, name-matching certificate. Set the database and application name explicitly. [[15]](#ref-15)

3. Detect version, edition, compatibility level, role, Query Store settings, visible objects and permissions. Verify a known catalog object with the DBA. Probe actual views using the service identity. Save observed capabilities per database and timestamp.

### Starting permission matrix for SQL Server [[05]](#ref-05) [[06]](#ref-06) [[07]](#ref-07) [[08]](#ref-08) [[09]](#ref-09) [[10]](#ref-10) [[11]](#ref-11)

| Source | SQL Server 2019 | SQL Server 2022 and 2025 |
| --- | --- | --- |
| Query Store query, plan, runtime, waits | VIEW DATABASE STATE | VIEW DATABASE PERFORMANCE STATE |
| Query Store text, instance waits, cache, usage and missing-index group query stats | VIEW SERVER STATE | VIEW SERVER PERFORMANCE STATE |
| Catalog and partition sizes | Check metadata visibility. Partition stats need VIEW DATABASE STATE and VIEW DEFINITION. | Check metadata visibility. Partition stats need VIEW DATABASE PERFORMANCE STATE and VIEW SECURITY DEFINITION. |
| Optional error log reader | VIEW SERVER STATE | Prefer VIEW ANY ERROR LOG for this module. |
| Stats properties | Visibility depends on rights over the statistics columns or ownership. | Same concern. Use a DBA-approved wrapper or omit unavailable statistics. |

These are starting points for the named sources. Provision CONNECT and narrowly scoped metadata visibility as needed. Server-level state permissions can expose cross-database SQL. A filtered SELECT alone does not restrict the account’s other access. Prefer signed modules that return selected fields in stricter environments.

> Never request sysadmin, db_owner, blanket table reads or ALTER for routine monitoring. Exclude sensitive plan payloads too when text access is disabled. A read-only label on the connection is insufficient.

## 06  /  What the collector should read

Query Store supplies workload history. Dynamic management views (DMVs) add transient context. Extended Events and log readers answer focused questions. All frequencies below are starting settings for a pilot.

| Source and cadence | SQL Server objects | Use and limitation |
| --- | --- | --- |
| Discovery, on connect and hourly | SERVERPROPERTY, sys.databases, sys.database_scoped_configurations, sys.database_query_store_options, sys.dm_os_sys_info | Build, compatibility, restart time, capture mode, read-only reason, retention, interval length, wait capture and feature switches. |
| Query Store, poll every 5 min [[04]](#ref-04) [[05]](#ref-05) [[06]](#ref-06) | sys.query_store_query, _plan, _runtime_stats, _runtime_stats_interval, _wait_stats and _query_text. Query variants where supported. | Totals per completed interval. Fetch selected plans and permitted text only after ranking. Polling cannot increase native resolution. |
| Server state, 60 s [[10]](#ref-10) | sys.dm_os_wait_stats, sys.dm_io_virtual_file_stats, sys.dm_os_schedulers, sys.dm_exec_query_memory_grants | Calculate deltas for cumulative counters. Snapshot current queues and grants. Separate signal waits from total waits. |
| Live incident, 15–30 s temporarily | sys.dm_exec_requests, sys.dm_os_waiting_tasks, sys.dm_exec_sessions, sys.dm_tran_session_transactions | Blocking chains, sleeping owners and current wait resources. Deduplicate parallel tasks. Sampling can miss short incidents. |
| Catalog, hourly or on drift [[07]](#ref-07) [[09]](#ref-09) | sys.tables, schemas, columns, types, indexes, index_columns, partitions, stats, stats_columns, dm_db_partition_stats and dm_db_stats_properties | Version ordered keys, filters, data types, constraints, sizes, sampled rows and modifications. Omit unavailable fields. |
| Index activity, 15 min [[07]](#ref-07) [[08]](#ref-08) | sys.dm_db_index_usage_stats, targeted sys.dm_db_index_operational_stats, sys.dm_db_missing_index_details, groups, group_stats, group_stats_query and missing_index_columns | Compare use, writes and contention. Collect hint columns as IDs. Never interpret raw impact as observed time saved. |
| Cache fallback, 5 min [[10]](#ref-10) | sys.dm_exec_query_stats with bounded sys.dm_exec_sql_text and sys.dm_exec_query_plan lookups | Completed cached statements. Reset on eviction or recompile. Do not add these numbers to Query Store totals. |

Apply the sys schema and full object family prefix to abbreviated names in this table. For example, the Query Store runtime source is sys.query_store_runtime_stats. The kit includes the exact source queries for the first collection path.

> Avoid full-cache XML scans, broad physical statistics scans and table sampling. Use one connection per active target, short timeouts, a row and byte budget, and exponential backoff. Measure the collector itself.

## 07  /  Fill gaps without tracing everything

The SQL Server error log is useful incident context. It is not a complete history of executed queries. A per-execution timeline needs a different source from Query Store’s interval aggregates.

### Optional connectors [[10]](#ref-10) [[11]](#ref-11) [[14]](#ref-14)

| Connector | How to collect | What to preserve |
| --- | --- | --- |
| Extended Events (XE) | Read selected deadlock reports from the existing system_health session. A DBA may configure a bounded event_file session with filtered rpc_completed or sql_batch_completed for slow calls. | UTC, database, outcome, duration, CPU, reads, event type and approved correlation keys. Preserve threshold and dropped-event status. |
| SQL Server error log | Use an optional, separately authorized sp_readerrorlog reader. Filter for restarts, relevant errors and I/O warnings. Handle rotation, local time and duplicate timestamps. | Redacted category and timestamp. Correlate with a workload window. Do not claim a specific statement caused an error. |
| Application traces | Accept an approved export or OpenTelemetry-derived spans. Use operation ID, service, deployment, duration, retry count and pseudonymous query fingerprint. | Separate user-facing latency from SQL execution. Mark sampling rate and missing identifiers. |

### Ingestion rules

Read approved XE targets only. For `sys.fn_xe_file_target_read_file`, several events can share a file offset. Commit an entire buffer before advancing the file and offset checkpoint. Retain occurrence order within a buffer or replace the whole buffer transactionally. Detect lost rollover files and flag a gap. [[11]](#ref-11)

Use one completion level per workload metric. A stored procedure call and its statements can describe the same work. Never sum nested totals. A slow-query filter biases the distribution. Derive p95 only from a representative execution sample and state the population.

### Capability states

If Query Store is OFF, show cache-only evidence with timestamps and observed coverage. If it is READ_ONLY or in ERROR, show the last trustworthy interval and reason. If waits are disabled, record unknown. A DBA can enable capture outside the product. No automatic configuration changes.

> The first release can read existing telemetry. Broad statement logging, persistent actual-plan capture and unrestricted file access stay disabled. Keep local clocks synchronized and normalize source times to UTC.

## 08  /  Make every total reproducible

Start with one primary database and one Query Store history. Preserve the source grain before building any charts. Group runtime and wait facts independently. [[04]](#ref-04) [[05]](#ref-05) [[06]](#ref-06)

### Exactly what to aggregate

Use a source generation that changes on restore, replacement or Query Store clear. Within it, identify queries by query_id and plans by plan_id. Keep context_settings_id, object_id, query_hash and query_plan_hash for investigation. Hashes group similar statements and can collide. They are insufficient as primary keys.

```text
runtime key = generation + plan_id + interval_id + execution_type
wait key    = runtime key + wait_category
executions  = SUM(count_executions)
cpu_ms      = SUM(avg_cpu_time * count_executions) / 1000
duration_ms = SUM(avg_duration * count_executions) / 1000
read_pages  = SUM(avg_logical_io_reads * count_executions)
mean_ms     = duration_ms / NULLIF(executions, 0)
wait_ms     = SUM(total_query_wait_time_ms) per wait key
```

Runtime means are in microseconds. Reads use 8 KiB pages. Preserve fractional totals derived from averages. Keep regular, client-aborted and failed executions separate. For the main ranking use regular executions, with a separate failure panel. Show waits alongside CPU. Parallel workers and overlapping requests make simple addition misleading.

### Watermarks, joins and resets

1. Use half-open UTC windows. Re-read the last two closed intervals to catch late data. Replace each captured grain in one transaction. Never increment an existing total on retry. Treat the open interval as provisional or leave it out. Expose actual covered boundaries.

2. Active Query Store intervals can contain multiple records for the same key. Group them first. Fetch waits separately, pivot or summarize to the same grain, then join. Two categories must never double execution count. Keep plan attributes in a dimension.

3. For cumulative DMVs, subtract two observations only within the same source lifetime and stable key. On a restart, clear, drop, cache eviction, recompile or counter decrease, mark the first sample unknown. Some metadata caches reset independently. Track discontinuities per source.

4. Reject ambiguous multiple-replica data in the pilot. Later add replica identity where exposed. If one view lacks it, aggregate both sides to a compatible grain or omit attribution. Preserve child variants separately when rolling up a parent.

> A mean of 10 ms over 100 executions and 1,000 ms over one gives 19.80 ms across 101 executions. The two means alone cannot tell you the p95. This calculation belongs in the test suite.

## 09  /  Store evidence before conclusions

Keep SQL Server identifiers scoped to a target and database incarnation. Use PostgreSQL time partitions for growing facts. Make past recommendations reproducible from immutable evidence snapshots.

| Relation | Key and essential columns | Integrity rule |
| --- | --- | --- |
| target, database_epoch | target_id, approved_endpoint_id, secret_ref, db_epoch, compatibility, build, capture_mode, role | No credentials in the store. Start a new epoch on restore, ID reuse or confirmed Query Store reset. |
| collection_run, capability | run_id, db_epoch, source, started_utc, cutoff, cursor, status, lag, rows, bytes, build, permission result | Unique source window and attempt. Persist cursor only after a successful merge. |
| query_dim, plan_dim | db_epoch plus query_id or plan_id, context, hash, parent, forced flag, feature blob, parse status, digest | Version changes. Keep optional encrypted artifacts separately from summary data. |
| runtime_fact, wait_fact | Keys on page 8 plus interval UTC bounds. Include counts, CPU, elapsed, pages and wait milliseconds. | One value per natural key. Index by database, interval and plan. Keep raw numerators. |
| catalog_version, index_sample, hint_sample | object_id, index_id, definition fingerprint, ordered key IDs, includes, filter status, partitions, bytes, counter_epoch, sample_utc | Detect drift and handle reuse. Keep a hint-to-query link with its strength. |
| analysis, finding, evidence | analysis_id, window, feature_version, rule_version, entity, priority, evidence IDs, exclusions, alternative, validation state | Deduplicate by entity, action, rule and schema version. Freeze supporting values when facts roll off. |
| review, experiment, outcome | finding_id, actor, decision, reason, expiry, manifest digest, baseline, candidate, guardrails, result | Append decisions. Keep negative and inconclusive outcomes. Audit exports and sensitive reads. |

### Processing and retention

Use a durable job lease per target and source, jittered starts, bounded retries and a failed-job queue. Stage batches with a manifest and checksum. Mark partial reads explicitly. In one transaction replace the relevant keys, finalize the run and advance the watermark. Generate findings only from a frozen run set.

Start with 30 days of detailed facts, 180 days of daily rollups and zero raw SQL retention by default. Measure row size, cardinality and compression during the pilot. Set per-target quotas. Purge application copies and expire backups per policy.

## 10  /  Read the plan at the right level

Build features from statement syntax, catalog metadata and plans. Label every feature as observed, estimated, inferred or unavailable. Each kind supports different claims. [[03]](#ref-03) [[09]](#ref-09) [[12]](#ref-12) [[13]](#ref-13) [[14]](#ref-14) [[15]](#ref-15)

### Statement and plan pipeline

1. Select the union of top queries by total CPU, reads, excess duration and user-pinned operations. Deduplicate in scope. Include a rotating sample to catch emerging cases. Fetch distinct plan IDs and texts in small batches with size caps.

2. Parse T-SQL using the ScriptDOM version matching the target grammar and quoted identifier setting. Resolve aliases, CTEs, table sources and expression types against the catalog. ScriptDOM supplies syntax. A separate binder is required to establish column identity.

3. Extract equality and range predicates, join roles, order directions, group keys, expressions, parameter types and output columns per table. Preserve NULL behavior and collation. If a synonym, temporary object, dynamic fragment or cross-database reference cannot be bound, withhold DDL for that object.

4. Parse Showplan with a namespace-aware streaming XML reader, external resources and DTDs disabled, and document, depth and time limits. Store statement and node IDs, object bindings, seek keys, residuals, lookups, join types, sorts, spools, warnings and every MissingIndexGroup. Handle encrypted or truncated content as unavailable.

| Evidence tier | Can support | Cannot establish alone |
| --- | --- | --- |
| Compiled plan from Query Store or cache | Operator shape, estimates, warnings, possible residuals and index choices. | Actual rows read, per-node elapsed time, an observed spill or the exact execution behind a historical aggregate. |
| Query Store runtime and waits | Execution-weighted workload cost per plan and interval, regression timing and broad wait categories. | A per-call percentile, parameter distribution, head blocker or operator-level cost. |
| Targeted actual plan | Rows read and output, execution counts, per-thread counters and observed warnings when present. | That one execution represents every parameter or interval. |

### Getting an actual plan

Prefer an approved lab run. If already enabled and available, sys.dm_exec_query_plan_stats can return the last known actual plan for a cached handle. Treat it as a separate sample. Match database, statement offsets and plan identity. Sum thread counters carefully and compare estimates on the same per-execution basis. Never enable profiling automatically.

## 11  /  Decide what to investigate first

Classify the symptom before generating an index. The following are proposed versioned rules. Thresholds are configurable screening choices. A finding can have several plausible causes.

| Rule | Evidence required | Advice and reason to abstain |
| --- | --- | --- |
| REG-01   Regression | Comparable windows, stable context, sufficient executions, more cost per call and a material increase in total cost. Check plan, deployment and mix changes. | Compare before and after plans, forcing and variants. Increased volume alone belongs in workload growth. Preserve a separate high-impact one-off path. |
| LOCK-01   Blocking | Lock waits coincide with slow calls. Live graphs or XE show a blocking chain, transaction or deadlock. | Prioritize the transaction owner, duration and access order. Query Store identifies waiting work. With no chain, ask for evidence before naming a cause. |
| QRY-01   Predicate | Bound function or column-side conversion, costly access and a viable search key. Confirm the affected side of a conversion. | Test a typed parameter or equivalent range. Some conversions still seek. Suppress automatic rewrites for uncertain semantics. |
| PAR-01   Parameter sensitivity | Large variability or plan changes plus skew evidence or per-value lab runs. Detect dispatcher, variants and optional predicates. | Test rare, common and NULL inputs in both compile orders. Multiple plans can be expected. Avoid automatic forcing or RECOMPILE. |
| EST-01   Estimates | Same node and execution scope, material actual-to-estimated mismatch and relevant statistics or correlation evidence. | Check first error, data skew, sampling, conversions and independence assumptions. Statistics age alone is weak evidence. |
| MEM-01   Grants and spills | Confirmed spill or pressured grants plus sort or hash shape. Check concurrent grants and row estimates. | Test narrower projection, corrected estimates or order support. A compiled sort alone proves no spill. |
| IO-01   Reads and latency | High logical reads, file-level deltas and workload timing. Separate page I/O, in-memory page latches and log flush waits. | Investigate access pattern, hot page or log throughput respectively. Instance waits do not establish query ownership. |
| IDX-01 / IDX-02   Index portfolio | Validated access path, material cost and a catalog snapshot, with or without a hint. | Compare existing coverage, narrow alternatives, overlap and writes. A duplicate or insufficient evidence can close the case. |

For the pilot, screen recurring regressions at 30 or more executions in each matched window, a 50% increase in mean duration and 30 seconds of excess aggregate duration. Keep a critical-query override. Tune these provisional cutoffs against labeled cases.

> Roll out REG-01, LOCK-01, QRY-01 and IDX-01/02 first. Show parallelism, network waits and storage symptoms as context. Never make blanket MAXDOP, isolation or server setting changes. [[10]](#ref-10) [[13]](#ref-13) [[16]](#ref-16) [[18]](#ref-18) [[19]](#ref-19)

## 12  /  Design an index for the workload

The unit of work is an access pattern on a table, linked back to all observed consumers. A missing-index entry is one way to discover it. The generator also works directly from statements and plans. [[02]](#ref-02) [[03]](#ref-03) [[07]](#ref-07) [[08]](#ref-08)

### 1    Bind and compare

Join missing-index groups to details by index_handle, then group stats by group handle. Read typed column roles via sys.dm_db_missing_index_columns. Use group_stats_query and hashes to find possible statements. Prefer direct plan XML linkage. Require a matching database, table and predicates. Label ambiguous matches and avoid assigning savings.

Build each existing index’s ordered (column ID, direction) list and unordered leaf coverage, plus filter predicate, uniqueness, constraints, disabled or hypothetical status, partitioning, compression and implicit clustered locator. Distinguish an identical definition, usable wider coverage and a partial prefix. Include order is immaterial. Key order and filters matter.

### 2    Generate a bounded set

| Decision | Candidate generator | Reason to reject or split |
| --- | --- | --- |
| Leading keys | Propose equality prefixes that other queries can reuse. Treat joins according to the access side. Enumerate a small set of useful permutations. | For two equality keys, selectivity alone cannot decide the order. Keep a different prefix if another high-cost query requires it. |
| Range and order | Compare one useful range next with an alternative supporting ORDER BY, grouping or TOP. Account for a backward scan or mixed directions. | After a range, later keys may act as residuals. An intervening unfixed key can prevent the requested order. |
| Coverage | Try a narrow key-only variant and a minimal INCLUDE variant. Subtract implicit leaf coverage and compare lookup frequency. | Skip large payloads and frequently updated fields by default. Covering every projection can be expensive. |
| Filter or merge | Consider a filtered subset when the statement implies a stable supported filter. Compare shared prefixes with smaller independent alternatives. | Test parameterization, SET options and NULL semantics. A similar filter, a reusable generic plan or a changed key can invalidate reuse. |

### 3    Fail closed

For the pilot, render only additive, unfiltered, nonunique rowstore indexes on ordinary, fully bound tables. Validate key types, byte and column limits, identifier quoting and target build. Block stale metadata. Treat filtered, partitioned, memory-optimized, columnstore, indexed views, replacements and constraint changes as manual design reviews. Never emit a DROP from low DMV usage.

> A practical search budget is four alternatives per table and ten candidates per database per analysis, plus pinned cases. Keep the rejected reasons. For large tables, compare estimated widths first, then verify size on a lab copy.

## 13  /  Rank evidence without promising savings

Separate observed workload exposure, confidence in a diagnosis and the cost of a change. A CPU-heavy query deserves attention even when the right solution is still unknown.

### Rank the investigations

At the same window, scope and execution type, calculate CPU share, logical-read share and summed-duration share using complete workload denominators. Use a separate queue for incidents, timeouts and pinned critical workloads. If capture is partial, state the captured population or suppress percentages. Never normalize only over a top-N extract and call it server share.

```text
exposure(q) = 100 * (0.50 * cpu_share + 0.30 * read_share
                      + 0.20 * duration_share)
excess_ms   = max(0, current_mean_ms - baseline_mean_ms) * current_calls
```

These weights are an editable starting policy for an OLTP workload. Scores are priority points, not a percentage speedup. Show the individual measures. If a denominator is missing, suppress this score and sort by available raw cost. Compare the same weekday, time band and workload class. Keep ETL separate.

| Evidence grade | Minimum support | Permitted output |
| --- | --- | --- |
| Clue | A hint, operator warning or short-lived snapshot. | Investigation and missing information only. |
| Corroborated | Repeated measured cost, a bound pattern, relevant plan features and checked alternatives. | Candidate and test plan, with uncertainty and write exposure. |
| Lab verified | Correctness and workload guardrails pass under a recorded manifest. | Measured effects limited to the tested configuration. External DBA review remains required. |

### Select the next experiment

Map candidate indexes to sets of compatible statements. Use the sum of unique query exposures for test ordering only. Prefer smaller alternatives at equal coverage. Drop dominated definitions only after checking ordering, predicates and semantics. Cap candidates per table and use a storage budget. A workload’s exposure is counted once even when two indexes match.

In the lab, evaluate each proposed addition against the currently selected set. Choose the largest measured incremental CPU saving within write, latency and storage limits. Re-test the combination and the strongest alternative pair. Stop when no feasible benefit remains. This bounded greedy search can miss interactions. It does not guarantee an optimum. [[24]](#ref-24) [[25]](#ref-25)

> Use write counters to flag exposure. user_updates counts operations, not rows or milliseconds. Establish maintenance cost using measured write latency, log bytes and storage on a representative copy. [[07]](#ref-07)

## 14  /  When a rewrite could avoid an index

Synthetic case Q42. The figures below are invented inputs for a unit test. No performance result is implied. This is the information a DBA should see before deciding to run a lab experiment.

| Regular calls | Total CPU | Read pages | Total duration | Priority points |
|---|---|---|---|---|
| 1,200 | 36 s | 1.8M | 240 s | 18.5 |

Window totals for all regular queries: 180 CPU seconds, 12M read pages and 1,200 duration seconds.

### The existing access path

Assume dbo.Orders has a unique clustered primary key on OrderId, OrderTime is UTC datetime2(0), and IX_Orders_Customer_Time has keys (CustomerId, OrderTime) and includes TotalDue. The projection is already covered. A compiled plan seeks by customer, then evaluates a residual expression on OrderTime.

```sql
SELECT OrderId, OrderTime, TotalDue
FROM dbo.Orders
WHERE CustomerId = @customer AND YEAR(OrderTime) = @year
ORDER BY OrderTime DESC;
```

### First test    QRY-01

Use validated application parameters @startUtc and @endUtc of the same type as OrderTime. Bind the first instant of the requested year and the next year. For this example the supported year domain is 1 through 9998. Define an explicit policy for NULL and year 9999 before extending it.

```sql
SELECT OrderId, OrderTime, TotalDue
FROM dbo.Orders
WHERE CustomerId = @customer
  AND OrderTime >= @startUtc AND OrderTime < @endUtc
ORDER BY OrderTime DESC;
```

The existing index can support a bounded time range and a reverse scan for this customer. Verify this in a new plan. Test empty, sparse and busy customers, leap day, both boundaries, NULLs, identical timestamps and large years. Preserve result multiplicity. The original query does not define how ties are ordered.

### Alternative if the catalog differs    IDX-01

If only a CustomerId index exists, compare the rewrite alone with an additive (CustomerId, OrderTime) index, then a variant including TotalDue. Compare the effect on order insertion and on a second query that filters only by CustomerId. A query filtering only by time has a different useful prefix.

> Disposition for the supplied fixture is “Test the rewrite, suppress the covered index.” No observed improvement is claimed. Record unchanged performance or a regression just as carefully as a win.

## 15  /  Give a model a bounded role

The rules produce a usable finding with AI disabled. A model can explain evidence, challenge a diagnosis and propose a second experiment. A human can compare the explanation to the source. [[23]](#ref-23) [[26]](#ref-26) [[27]](#ref-27)

### Deployment modes

| Mode | Implementation | Control |
| --- | --- | --- |
| Off, default | Render the rule’s deterministic explanation and test checklist. | Same priority, evidence, exports and workflow with no model available. |
| Local Ollama | Use /api/chat, stream false, a pinned local model and format set to a JSON schema. Set OLLAMA_NO_CLOUD=1. Verify local-only operation. | Bind to loopback or a private authenticated gateway. Block public egress. Isolate inference resources from SQL Server. |
| Hosted provider | Use a separate IReasoningProvider adapter and an approved endpoint with structured outputs if supported. | Explicit per-target opt-in, redacted payload preview, region, retention and cost controls. No fallback from local to cloud. |

### Ground the explanation

Pass only typed facts, pseudonymous column roles, evidence IDs and short reviewed knowledge cards tagged by rule, build and compatibility level. Retrieve by exact rule and version first. Keep source links in the app. Never forward raw SQL, plan XML, error messages, literals, prompts from logs or connection material to an online model.

```text
Instruction: Use only supplied facts and approved cards.
State an alternative and the evidence needed to distinguish it.
Cite evidence IDs. Return the schema only. No SQL or commands.
Example: {"assessment":"test_rewrite","evidence":["E1","E3"],
          "alternative":"parameter_skew","next_test":"compare_ranges",
          "uncertainty":"no_actual_rows"}
```

Treat SQL comments, identifiers, log messages, model output and retrieved prose as untrusted. Match every ID to this request. Validate enum choices and rule permissions. The production template supplies names and numbers from evidence. Reject unsupported claims, unknown sources, executable output and invalid JSON. On failure return the deterministic card.

### Justify the extra component

Keep model version, prompt and schema digests, response validation status, latency and cost. Compare blinded DBA judgments, unsupported claims and measured incremental wins against rules alone. A later research mode may propose typed column IDs for a separate lab queue. It cannot generate executable SQL, call tools, raise a grade or change production.

## 16  /  Make the recommendation auditable

The default view should answer three questions quickly. What changed? Why should I investigate it? Which test is safe and informative?

| Screen | Content | User action |
| --- | --- | --- |
| Connection health | Target, database role, versions, evidence sources, last complete interval, gaps and collection overhead. | Test access, change window, pause a connector or download a permission report. |
| Workload explorer | Time bands for CPU, reads, duration, waits and deployments. Compare like periods. Separate volume growth and per-call changes. | Filter by application when attribution exists, batch window, query family, context, plan or wait. |
| Query case | Plan history and variants, estimated versus observed properties, evidence links, competing explanations and missing data. | Compare snapshots, request a scoped diagnostic, flag false positive or assign a reviewer. |
| Index review | Existing and proposed ordered keys, filters, coverage, reads, writes, size, consumers and disqualifying differences. | Compare alternatives, preview a lab script or defer until a full business cycle. |
| Validation history | Experiment inputs, outcome by query and parameter bucket, affected writes, reviewer, release and rollback notes. | Record approval for external review, rejection with reason, expiry or observed follow-up. |

### Minimal HTTP contract

```text
POST /v1/targets/{id}/probe              GET /v1/targets/{id}/coverage
POST /v1/analyses                       GET /v1/analyses/{id}/findings
GET  /v1/findings/{id}                  GET /v1/queries/{id}/history
POST /v1/findings/{id}/reviews          POST /v1/findings/{id}/explain
POST /v1/experiments                    POST /v1/experiments/{id}/results
```

Use opaque scoped IDs. The analysis request includes database epoch, UTC bounds, baseline, policy and objective. Return 202 with a job ID. Use idempotency keys for writes, cursor pagination and an evidence version on review. Reject stale edits with 409. A lab experiment endpoint records a manifest or results only.

### Workflow and roles

Move from open to investigating, lab requested, verified or inconclusive, then externally deployed and observed. Permit rejected, snoozed, stale, regressed and rolled back states. Require an actor and reason. Reopen on definition or cost drift. Separate viewer, reviewer, connection administrator and sensitive-evidence permissions. Enforce target authorization on every endpoint.

> There is no production execute endpoint. SQL previews are rendered from validated catalog IDs, quoted locally and marked for review. Encode all untrusted text before browser display or export.

## 17  /  Prove correctness before speed

Use an isolated SQL Server Developer Edition lab for development and testing. Keep its credentials, network and data separate. Use synthetic data first. A sanitized restore requires permission and a distribution check.

### An experiment that can be repeated

1. Freeze the manifest. Record build, edition, compatibility, configuration, data seed or sanitized snapshot ID, schema and statistics versions, client SET options, resource limits, worker count, concurrency, mix, parameter strata, cache policy and objective.

2. Reproduce the symptom. Replay approved parameterized templates, preserving transaction boundaries and submission timing. Query Store aggregates do not reconstruct a faithful replay. Never execute captured free-form SQL directly. Start with a controlled workload generator. [[28]](#ref-28)

3. Compare original and rewritten results on identical data. Validate types, values, NULLs, duplicates, declared ordering, error behavior, side effects and transaction semantics. For unordered output compare multisets. EXCEPT alone hides duplicate-count errors. Keep DML rewrites outside the first release.

4. Test baseline, rewrite only, index only and combination on equivalent restored copies. Collect actual plans and STATISTICS IO/TIME in separate diagnostic runs to limit profiling effects. Record per-operation completion latency, CPU, reads, log volume, write throughput, deadlocks, storage and build time.

5. Warm each arm identically. Randomize paired arm order. Start with five paired repetitions and increase if noisy. Report per-run effects and uncertainty using paired resampling at the run level with enough repeats. Hold out unseen parameter mixes and time periods until the policy is frozen.

### Proposed pilot acceptance policy

| Test | Example pass condition | Otherwise |
| --- | --- | --- |
| Correctness | All semantic and supported edge-case comparisons pass. | Block the change on any mismatch. |
| Benefit | Median paired workload CPU reduction at least 10% at equal completed work, with repeatable direction. | If noise is material or samples are sparse, report inconclusive. |
| Harm | No critical operation p95 or write p95 more than 5% worse. No new timeouts or deadlocks. Throughput and storage stay in budget. | Reject or narrow scope. Inspect changed plans for regressions outside the target. |

> These are initial product gates, not Microsoft thresholds. Agree them with the workload owner. A latency-led service can select a different primary metric before the experiment begins.

## 18  /  Test whether the advisor is better

Run two separate comparisons. The first isolates physical design on identical statements. The second measures the broader value of diagnosis, rewrites and reviewer time. Publish each outcome with its constraints. [[01]](#ref-01) [[23]](#ref-23) [[24]](#ref-24)

### Track A    Index selection under equal limits

Freeze a training workload with representative statement frequencies and DML. Collect advisor telemetry from that run. Give DTA the same statements and weights using a controlled workload file or verified Query Store selection. Audit skipped events. DTA’s Query Store selection can prioritize expensive statements by total duration. An identical database name does not ensure equivalent inputs.

| Arm | Selection policy | Measurement |
| --- | --- | --- |
| A0   Baseline | Current design, no change. | Repeated runs estimate natural variability. |
| A1   Hint control | Deterministic deduplication of missing-index hints. Document tie-breaking, eligible types and budget. | Reference for the added value of consolidation. Lab only. |
| A2   DTA | Keep existing structures. Limit the comparison to ordinary nonclustered indexes and no partitioning. Record options and time. | Measure the resulting feasible design on a restored lab copy. Retain DTA estimates separately. |
| A3   Rules | Same eligible objects, additional storage, tuning time, exploration and validation allowances. | Use the held-out mix. Include rejected and inconclusive cases. |

For an isolated DTA session use the options below with a unique session name and reviewed workload. Join the wrapped lines into a single command. Set -B in MB for DTA’s storage semantics and reconcile the actual incremental storage across arms. Never apply the script automatically. Run DTA only under the lab operator’s identity.

```text
dta -S LABSQL -E -D AdvisorLab -d AdvisorLab -s LabRun001
    -if training.sql -fa NCL_IDX -fk ALL -fp NONE -A 30
    -of proposed.sql -or report.xml
```

### Track B    End-to-end decision quality

Compare DTA plus a DBA’s usual review, the full rules workflow, and rules plus a local or approved hosted model. Count human review minutes, valid top-five findings, tested gains, false positives, severe regressions, model calls, analysis CPU and validation costs. Hold reviewer time constant. Blind the origin of comparable recommendations where possible.

> A good result could be comparable CPU with less storage or fewer bad recommendations. Define success before testing. Never report a rewrite win as a DTA index-selection loss. Keep a no-change option in every arm.

## 19  /  A 16-week path to a pilot

Planning estimate for one experienced full-stack .NET engineer with regular SQL Server DBA support and an available lab. The first usable slice is due in week 2. The model-assisted experiment can ship later without delaying the core product.

| Weeks | Build in order | Exit demonstration |
| --- | --- | --- |
| 1–2 | Create projects, CI, offline fixtures and a SQL Server 2022 lab. Wire integrated authentication, capability checks and one read-only Query Store report. | A selected window and top queries reconcile with a hand calculation. A denied permission shows a clear gap. |
| 3–4 | Add durable collection, UTC interval keys, independent waits, epoch handling, catalog versions, retention and the health page. | Replay and crash recovery produce no duplicates. A restart yields an unknown counter delta. |
| 5–6 | Implement query and plan parsing, safe redaction, regression detection, blocking triage and the first predicate rule. | Show a change in plan, a victim query and a rewrite candidate. Unsupported input produces abstention. |
| 7–8 | Implement candidate generation, overlap and locator checks, bounded ranking and the review UI. Add a draft test manifest. | One case suppresses redundant DDL. Another explains why a different prefix is necessary. |
| 9–10 | Complete case history, sensitive access, optional XE and error-log adapters, reviewer decisions, idempotent exports and audit logging. | Demonstrate safe review end to end. Simulate an XE rollover and partially authorized target. |
| 11–12 | Implement lab replay, correctness checks, paired outcomes, DTA comparison and a regression report. | Run baseline and candidate arms, preserve a negative case and publish the comparison with limitations. |
| 13–14 | Add local Ollama behind a flag, optional provider adapter, evidence allowlist, leakage and injection tests. Validate 2019 fallback and 2025 feature detection. | With the provider disconnected, all core findings still work. Reject unsafe output. Advertise only tested versions. |
| 15–16 | Pilot in observation mode. Tune overhead and retention. Test upgrade, restore, credential rotation, cancellation and support procedures. | A DBA can trace every finding. Overhead and safety gates pass or rollout stays paused. |

### What to cut if time is tight

Preserve telemetry correctness, catalog comparison, the lab and DTA benchmark. Defer broad log import, hosted models and additional engine versions. Add filtered-index generation, columnstore, partition analysis and multi-replica aggregation only after dedicated test cases exist.

## 20  /  Operate safely and learn from outcomes

Roll out by database. Begin with a development instance, then a low-risk production target in observation mode. Extend only after measuring monitoring overhead and reviewing false positives.

### Release checks

| Area | Exercise | Pass condition |
| --- | --- | --- |
| Version coverage | 2022 with compatibility 150 and 160. Then 2019 at 150 and 2025 at 160 and 170. Test Query Store OFF, READ_ONLY and capture gaps. | No unsupported column references. PSP requires 160+ and suitable settings. OPPO requires 170 and its feature setting on 2025. [[13]](#ref-13) |
| Correctness | Duplicate runtime rows, two wait categories, exceptions, SQL restart, clock shift, restore, plan eviction and definition changes. | Totals reconcile within documented float rounding. Gaps stay visible. Historical evidence does not migrate to a new identity. |
| Overhead | Run the same workload with collector off and on. Start with a 5-second query timeout, 1-second lock timeout, one concurrent command per target and 20 MiB per cycle. | Example limits are under 1 percentage point extra mean server CPU and under 2% critical p95 inflation. Throttle, pause and alert when exceeded. |
| Security | Test certificate mismatch, unauthorized target access, arbitrary SQL, secret handling, malicious XML, model injection and offline packet capture. | Fail closed. No unexpected egress, unredacted payloads, target DDL or cross-target evidence. |
| Recovery | Interrupt a collection, restore the advisor store, rotate secrets, pause jobs and replay a completed run. | No duplicated totals or lost decisions. Record lag, skipped work, last success and source error. |

### Post-change review

A DBA deploys through an external change process with a prechecked rollback. For an additive index, verify the exact new definition and dependencies before considering removal. For a rewrite, retain the prior application release. Observe comparable windows including write spikes and at least one full business cycle. Record confounders such as deployments and data growth.

Track false-positive reasons and changed plans, including unaffected queries that got worse. Use these cases to build fixtures and recalibrate the next rule version. Keep acceptance rate separate from measured benefit. Do not train a model on customers’ telemetry by default.

> The first sprint is successful when a DBA can reproduce a ranking, explain a missing data source and show why a plausible index was withheld. Those tests remain useful through every later release.

## Sources

<a id="ref-01"></a>

**01  /  Microsoft Learn**  ·  [Database Engine Tuning Advisor](https://learn.microsoft.com/en-us/sql/relational-databases/performance/database-engine-tuning-advisor?view=sql-server-ver17)  /  [Query Store input](https://learn.microsoft.com/en-us/sql/relational-databases/performance/tuning-database-using-workload-from-query-store?view=sql-server-ver17)  /  [CLI options](https://learn.microsoft.com/en-us/sql/tools/dta/dta-utility?view=sql-server-ver17)

<a id="ref-02"></a>

**02  /  Microsoft Learn**  ·  [Automatic tuning by platform](https://learn.microsoft.com/en-us/sql/relational-databases/automatic-tuning/automatic-tuning?view=sql-server-ver17)  /  [Missing-index limitations](https://learn.microsoft.com/en-us/sql/relational-databases/indexes/tune-nonclustered-missing-index-suggestions?view=sql-server-ver17)

<a id="ref-03"></a>

**03  /  Microsoft Learn**  ·  [Index design guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-index-design-guide?view=sql-server-ver17)  /  [CREATE INDEX](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql?view=sql-server-ver17)  /  [Filtered indexes](https://learn.microsoft.com/en-us/sql/relational-databases/indexes/create-filtered-indexes?view=sql-server-ver17)

<a id="ref-04"></a>

**04  /  Microsoft Learn**  ·  [Query Store monitoring](https://learn.microsoft.com/en-us/sql/relational-databases/performance/monitoring-performance-by-using-the-query-store?view=sql-server-ver17)  /  [Collection model](https://learn.microsoft.com/en-us/sql/relational-databases/performance/how-query-store-collects-data?view=sql-server-ver17)  /  [Best practices](https://learn.microsoft.com/en-us/sql/relational-databases/performance/manage-the-query-store?view=sql-server-ver17)

<a id="ref-05"></a>

**05  /  Microsoft Learn**  ·  [Runtime statistics](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-runtime-stats-transact-sql?view=sql-server-ver17)  /  [Wait categories](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-wait-stats-transact-sql?view=sql-server-ver17)  /  [Database options](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-database-query-store-options-transact-sql?view=sql-server-ver17)

<a id="ref-06"></a>

**06  /  Microsoft Learn**  ·  [Query identity](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-query-transact-sql?view=sql-server-ver17)  /  [Query text permissions](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-query-text-transact-sql?view=sql-server-ver17)  /  [Plans](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-plan-transact-sql?view=sql-server-ver17)

<a id="ref-07"></a>

**07  /  Microsoft Learn**  ·  [Index usage](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-index-usage-stats-transact-sql?view=sql-server-ver17)  /  [Index columns](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-index-columns-transact-sql?view=sql-server-ver17)  /  [Partition statistics](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-partition-stats-transact-sql?view=sql-server-ver17)

<a id="ref-08"></a>

**08  /  Microsoft Learn**  ·  [Missing-index columns](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-missing-index-columns-transact-sql?view=sql-server-ver17)  /  [Group-to-query statistics](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-missing-index-group-stats-query-transact-sql?view=sql-server-ver17)

<a id="ref-09"></a>

**09  /  Microsoft Learn**  ·  [Statistics](https://learn.microsoft.com/en-us/sql/relational-databases/statistics/statistics?view=sql-server-ver17)  /  [Statistics properties](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-stats-properties-transact-sql?view=sql-server-ver17)  /  [Index operations](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-index-operational-stats-transact-sql?view=sql-server-ver17)

<a id="ref-10"></a>

**10  /  Microsoft Learn**  ·  [Instance waits](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-os-wait-stats-transact-sql?view=sql-server-ver17)  /  [Plan cache statistics](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-exec-query-stats-transact-sql?view=sql-server-ver17)  /  [Blocking](https://learn.microsoft.com/en-us/troubleshoot/sql/database-engine/performance/understand-resolve-blocking)

<a id="ref-11"></a>

**11  /  Microsoft Learn**  ·  [system_health](https://learn.microsoft.com/en-us/sql/relational-databases/extended-events/use-the-system-health-session?view=sql-server-ver17)  /  [Reading XEL files](https://learn.microsoft.com/en-us/sql/relational-databases/system-functions/sys-fn-xe-file-target-read-file-transact-sql?view=sql-server-ver17)  /  [Error log access](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-readerrorlog-transact-sql?view=sql-server-ver17)

<a id="ref-12"></a>

**12  /  Microsoft Learn**  ·  [Execution plans](https://learn.microsoft.com/en-us/sql/relational-databases/performance/execution-plans?view=sql-server-ver17)  /  [Showplan operators](https://learn.microsoft.com/en-us/sql/relational-databases/showplan-logical-and-physical-operators-reference?view=sql-server-ver17)  /  [Last actual plan](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-exec-query-plan-stats-transact-sql?view=azuresqldb-current&viewFallbackFrom=sql-server-ver17)

<a id="ref-13"></a>

**13  /  Microsoft Learn**  ·  [Parameter Sensitive Plan](https://learn.microsoft.com/en-us/sql/relational-databases/performance/parameter-sensitive-plan-optimization?view=sql-server-ver17)  /  [Optional parameters](https://learn.microsoft.com/en-us/sql/relational-databases/performance/optional-parameter-optimization?view=sql-server-ver17)  /  [Query variants](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-query-variant?view=sql-server-ver16)

<a id="ref-14"></a>

**14  /  Microsoft Learn**  ·  [SARGable predicates](https://learn.microsoft.com/en-us/troubleshoot/sql/database-engine/performance/troubleshoot-high-cpu-usage-issues)  /  [Query profiling](https://learn.microsoft.com/en-us/sql/relational-databases/performance/query-profiling-infrastructure?view=sql-server-ver17)  /  [Query Store replicas](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-replicas?view=sql-server-ver17)

<a id="ref-15"></a>

**15  /  Microsoft**  ·  [SqlClient TLS](https://learn.microsoft.com/en-us/sql/connect/ado-net/encryption-and-certificate-validation?view=sql-server-ver17)  /  [ScriptDOM](https://github.com/microsoft/SqlScriptDOM)  /  [.NET release support](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

<a id="ref-16"></a>

**16  /  Pinal Dave**  ·  [Three checks for missing indexes](https://blog.sqlauthority.com/2019/11/12/missing-index-suggestions-three-checks-before-you-create-one/)  /  [Index lock waits](https://blog.sqlauthority.com/2021/01/18/finding-the-indexes-behind-lock-waits-with-operational-stats/)

<a id="ref-17"></a>

**17  /  Brent Ozar**  ·  [Index recommendation pitfalls](https://www.brentozar.com/archive/2019/11/the-problems-with-sql-servers-index-recommendations/)  /  [sp_BlitzIndex](https://www.brentozar.com/blitzindex/)  /  [First Responder Kit](https://github.com/BrentOzarULTD/SQL-Server-First-Responder-Kit)

<a id="ref-18"></a>

**18  /  Erik Darling**  ·  [Key order and seeks](https://erikdarling.com/before-you-ship/key-order-decides-the-seek/)  /  [Wait analysis in sp_QuickieStore](https://erikdarling.com/sp_quickiestore-searching-for-wait-stats/)  /  [DarlingData](https://github.com/erikdarlingdata/DarlingData)

<a id="ref-19"></a>

**19  /  Paul Randal**  ·  [Workload indexing](https://www.sqlskills.com/blogs/paul/sql101-indexing-strategies-for-sql-server-performance/)  /  [Wait statistics reference](https://www.sqlskills.com/help/waits/)

<a id="ref-20"></a>

**20  /  Tripp & Farley**  ·  [Kimberly Tripp on clustering keys](https://www.sqlskills.com/blogs/kimberly/more-considerations-for-the-clustering-key-the-clustered-index-debate-continues/)  /  [Rob Farley on keys and INCLUDE](https://sqlperformance.com/2014/07/sql-indexes/new-index-columns-key-vs-include)

<a id="ref-21"></a>

**21  /  White & Sommarskog**  ·  [Paul White on parameter sniffing](https://www.sql.kiwi/2013/08/parameter-sniffing-embedding-and/)  /  [Erland Sommarskog on dynamic search](https://www.sommarskog.se/dyn-search.html)

<a id="ref-22"></a>

**22  /  Adam Machanic**  ·  [sp_WhoIsActive and its license](https://github.com/amachanic/sp_whoisactive)

<a id="ref-23"></a>

**23  /  Wang et al. · 2026**  ·  [Evaluating the Practical Effectiveness of LLM-Driven Index Tuning on Microsoft SQL Server](https://www.microsoft.com/en-us/research/publication/evaluating-the-practical-effectiveness-of-llm-driven-index-tuning-with-microsoft-database-tuning-advisor/)  /  [Open paper](https://arxiv.org/abs/2603.09181)

<a id="ref-24"></a>

**24  /  Wu et al. · 2025**  ·  [Understanding and Detecting Query Performance Regression in Practical Index Tuning](https://www.microsoft.com/en-us/research/publication/understanding-and-detecting-query-performance-regression-in-practical-index-tuning/)

<a id="ref-25"></a>

**25  /  Microsoft Research**  ·  [Cost-driven index selection, VLDB 1997](https://www.microsoft.com/en-us/research/publication/an-efficient-cost-driven-index-selection-tool-for-microsoft-sql-server/)  /  [DISTILL on candidate filtering](https://www.microsoft.com/en-us/research/publication/distill/)

<a id="ref-26"></a>

**26  /  Ollama**  ·  [Schema-constrained local responses](https://docs.ollama.com/capabilities/structured-outputs)  /  [Local-only mode and network binding](https://docs.ollama.com/faq)

<a id="ref-27"></a>

**27  /  OWASP**  ·  [Indirect prompt injection and mitigation](https://genai.owasp.org/llm2026/llm012026-prompt-injection/)

<a id="ref-28"></a>

**28  /  Microsoft samples**  ·  [AdventureWorks](https://learn.microsoft.com/en-us/sql/samples/adventureworks-install-configure?view=sql-server-ver17)  /  [WideWorldImporters and drivers](https://github.com/microsoft/sql-server-samples/blob/master/samples/databases/wide-world-importers/README.md)  /  [Query Store demos](https://github.com/microsoft/sql-server-samples/blob/master/samples/features/query-store/README.md)
