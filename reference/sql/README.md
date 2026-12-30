# Collector templates for the first vertical slice

These statements target **standalone SQL Server 2022** on a selected user database. They are server-side collector templates, not a migration. Each is one read-only query without GO, dynamic execution, DDL or grants. SQL Server was unavailable when these drafts were prepared. Run the integration checks below before relying on them.

## Binding and limits

Use Microsoft.Data.SqlClient with the approved database set as Initial Catalog. Do not accept target strings, file paths or SQL from the browser. Read manifest.json. Bind variables with SqlParameter and explicit SqlDbType. For SSMS lab checks declare any input variables before the SELECT in the same batch. For instance, pass a known closed interval ID returned by 03 to both 04 and 05. Use UTC datetimeoffset inputs with +00:00. Reject end <= start, values outside the selected source and unexpected parameter types.

Prefer a service identity with only the required capabilities. Check permissions in the plan, page 5. A connection opened with ApplicationIntent alone does not enforce read-only access. If broader permissions are unacceptable, work with the DBA to design tightly scoped signed modules. Never request a privilege increase from inside the collector.

Start with 5-second command timeout, 1-second lock timeout on a dedicated connection, sequential reads and 20 MiB per cycle. Set the sensitive payload cap to 1 MiB initially and validate that it is positive and within policy. Close or cancel over-budget reads. Mark incomplete runs, keep the previous cursor and retry with a smaller window or an approved paging strategy. Never treat truncation as success. Read-only queries can still incur load.

## First integration sequence

1. Run 01 on the authorized database. For this pilot skip engines other than major 16, databases outside the allowlist, non-online databases, read-only roles and all availability groups. A NULL group_database_id alone is insufficient if metadata visibility is ambiguous. Confirm standalone status with the DBA.
2. Read 02 independently. Branch on actual state, capture policy and wait collection. OFF means no current Query Store workload. READ_ONLY may provide historical data only. Never turn it on automatically.
3. Resolve complete intervals with 03. Reject partial boundary assumptions. Use the same finite cutoff for all reads. Revisit two closed intervals on every successful poll. Compare the actual returned time span against the request.
4. Run 04 and, if authorized and enabled, 05 independently for each interval. They return pre-aggregated metrics. Do not apply the prototype’s raw-row aggregation again. Wrap in the source epoch and atomically replace the interval facts after validating all required batches. Distinguish missing optional waits from zero. Store duration and CPU in milliseconds. Never join wait rows to runtime rows before grouping waits.
5. Use only verified table IDs for 06 through 10. The query catalog object_id can identify a module or be zero. It is not in general the table read by a statement. Take table IDs from an approved local binder or a known lab fixture. Resolve key order using key_ordinal. Reconstruct implicit clustered locator coverage. Catalog visibility, object and column types, filter implications, names and partition eligibility require additional checks before any DDL preview.
6. Read 11 for two instants. Compare only matching wait types with stable start time and valid counter continuity. Use the SQL Server start value as a source identity marker, not as a UTC timestamp. A manual clear need not change it. Infer no query-level blame.
7. Read 12 only after probing the variant view. Group children for display and retain per-variant costs. Never add a parent rollup twice. Templates 13 and 14 are opt-in. They can reveal sensitive data, even when a query text view is denied. Absence of a text query must disable access to embedded statement text unless the local policy specifically permits it.
8. Enforce the catalog and database epoch again before export. Validate on the exact target build and patch. Record the template version, available fields, coverage, duration, row count and cancellations.

## Lab tests before the connector is enabled

- Compare 04 totals to independent SQL aggregates for a selected interval. Run 05 with two categories. Adding waits must leave the runtime total unchanged. Recollect one interval twice.
- Repeat with missing server state rights, metadata visibility restricted to one table, missing partition rights, Query Store disabled, wait capture disabled and a denied local-plan request. Confirm visible gaps and no rights escalation.
- Use a controlled test object with matching keys, reversed keys, an included payload, a filtered index, a disabled index and a unique constraint. Verify index and counter scopes. A missing result cannot rule out a hidden index.
- Interrupt ingestion before commit, repeat after a simulated epoch change, and cancel a long read. Test the connection with an untrusted certificate. Verify that the collector never logs payloads and does not request extra rights.
- Capture runtime and target load before scheduling. Even bounded output can require an expensive query. When the time budget is exceeded, stop the source and review its estimated and actual cost in the lab.

This is a starter collection path. It does not implement the background service, catalog binder, fallback plan-cache reader, live blocking sampler, job scheduling, XE reader or UI. Their interfaces and order of delivery are in the plan.
