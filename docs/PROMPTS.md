# Reusable coding and review prompts

These prompts assume the agent has the whole project folder. Select the specific task or milestone for the current session. Keep each review small enough to reproduce from its accompanying tests.

## Begin implementation

> Read AGENTS.md, PLAN.md, docs/M1.md and tasks/T01.md through tasks/T05.md. Build milestone M1 in dependency order. Run the reference check first and demonstrate the calculations using both input formats. Implement and test a local .NET 10 API and a React/TypeScript demo. Show why Q42 should test a range predicate before adding an index. Keep external connections off. Record the commands, outcomes, remaining risks and next ticket in progress.json. Stop at the M1 demonstration.

## A single small task

> Inspect the current diff, AGENTS.md and progress.json. Run python tools/plan.py next. Implement the printed offline ticket, including its negative cases. Reproduce any failing test before editing. Run affected checks, record real results and leave the next task identified. Preserve unrelated work.

## Resume work in a different coding agent

> Read AGENTS.md and PLAN.md explicitly. Check repository status and progress.json. Inspect changes since the last recorded evidence. Reproduce the last completed check and compare the actual code with the plan. Continue the first unfinished eligible task within the assigned milestone. If integration access is missing, record the affected check and work on an independent task in scope. Keep completed work intact.

## Independent review

> Review the current changes against the assigned ticket and its prerequisites. Trace one benign example and one counterexample from source grain through the API. Check denied permissions, wrong target, stale metadata, duplicated waits, secret handling and any action that could mutate a monitored database. Run the relevant tests. Return findings with severity, file location, reproduction and proposed regression test. Clearly separate untested risks. Do not edit this review pass.

## Lab handoff

> Read the latest redacted lab manifest, the selected ticket and reference/sql/README.md. Confirm the authorized target is isolated and the observer identity has the intended permissions. Prepare a reproducible check with independent expected values. Execute only within existing lab authorization. Report pass, fail and unavailable separately. Never request a production connection string in a prompt. Keep raw output outside the repository.

## After an experiment

> Compare matched arms using reference/planning/benchmark.md. Reject comparisons with different workloads or failed semantic checks. Separate index-only results from workflow benefits. Return evidence for every claimed improvement and negative findings for regressions, missing tests, skipped queries, storage and write costs. Do not fill missing runs with estimates.

## Completion record

In progress.json, edit the entry of the ticket being worked on. Valid states are pending, active, blocked and done. An example while waiting for a lab is shown below. Replace the example with actual evidence.

```json
{
  "state": "blocked",
  "evidence": ["List only checks that actually ran, with their outcomes."],
  "remaining": "Integration run requires the approved isolated SQL Server 2022 target."
}
```

A task marked done must have evidence, completed dependencies and an empty remaining field. Detailed evidence can refer to a sanitized test report. Do not invent a commit ID, validation or approval. When a blocker clears, make the task active again and rerun its checks.
