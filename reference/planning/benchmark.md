# Reproducible evaluation protocol

The results CSV is blank. Do not interpret synthetic fixture values as observed performance. A server-side lab and an independent driver are required. Keep the lab isolated, remove external side effects and permit approved parameterized workloads only.

## Fixed inputs

Record immutable IDs for the baseline snapshot, schema, statistics, SQL Server build and compatibility, SQL client, session SET options, memory, CPU, storage, cache policy, workload driver, random seeds and candidate set. Use Windows DTA tools on a separate lab identity. Record the tuning options, skipped statements, stderr, proposal file and tool version. Never use the DTA auto-apply option.

Begin with the Microsoft Query Store regression sample, WideWorldImporters and a generated order table with a few very busy customers. Include short OLTP reads, DML against included columns, skewed customer lookups, annual filters, large range scans, one realistic nightly load, a blocked transaction and a no-change control. Include critical operations that do not benefit from the candidate. A tuning system must be allowed to abstain.

## Two tracks

- A0 measures the baseline. A1 uses deduplicated eligible missing-index hints. For a repeatable control, place equality IDs then inequality IDs in ascending ID order, remove redundant INCLUDE IDs, omit unsupported or over-budget designs and sort by descending estimated cost times impact times uses. This is a deliberately simple control. It is not a best-practice design or a prediction of observed savings.
- A2 uses DTA with the same retained indexes, scope, nonclustered-only policy and verified workload weights. A3 uses the rule engine with unchanged SQL. Match the input mix, storage and exploration budget. Archive the actual commands, per-query inclusion and reasons for a skipped arm.
- B0 is the DBA’s DTA-assisted workflow. B1 is expert rules with rewrites. B2 adds the optional local model. B3 adds an explicitly approved hosted model when permitted. Match the review-time allowance and blind the reviewer to origin when feasible. For stochastic proposals, fix and report a sample budget. Do not select the best of many runs and compare it with a single unreported baseline.
- Do not tune on the holdout. Choose settings on training data, freeze each design, then evaluate on unseen parameter seeds and a different time band. Preserve execution frequencies, transaction boundaries, arrival rate and concurrency. If DTA skips material statements, report the difference and rerun on the common subset before claiming equivalence.

## Execution and measurements

1. Start each arm on the same restored state. Warm equally. Run paired blocks with randomized arm order and at least five pilot replicates. Use extra blocks when the run-to-run variance is material. Keep diagnostic tracing separate from timed runs.
2. Reject any incorrect output, transaction behavior or unsupported schema change. Compare typed results with multiplicity and defined order. A data-changing replay needs equivalent end-state and rollback checks.
3. Enter one row per arm, replicate and scope. Use workload totals for the primary effect. Per-query or parameter-bucket rows diagnose harm. Never sum workload rows with component rows. Leave unavailable cells blank, document missingness and use access-controlled artifact references.
4. Per matched pair compute CPU reduction = 100 × (1 − candidate CPU / baseline CPU) at equal completed work. If baseline is zero or required work differs, mark the pair incomparable. For latency and write overhead use 100 × (candidate / baseline − 1). Compute p95 from complete representative driver events, never interval means. Retain completion, errors, timeout and cancellation counts. Reports of user-visible tails must acknowledge censored requests.
5. Report median paired effect, range, sufficiently supported uncertainty, worst critical regression, extra reserved bytes and build cost. For throughput under saturation, compare at the same latency objective in a separate experiment. For policy performance, precision@5 is confirmed beneficial findings divided by reviewed top-five findings. Report reviewed count and coverage to expose abstention or missing validation.
6. Proposed release gates are correct output, at least 10% repeatable median CPU improvement, no critical p95 or write p95 regression over 5%, no new timeouts or deadlocks, and agreed throughput and storage budgets. These are examples. Freeze thresholds before evaluation. A result can be inconclusive. For a superiority claim compare directly to A2 as well as A0. Report both positive and negative results.

The detailed documented DTA options and sample databases are linked in planning/references.json under 01 and 28.
