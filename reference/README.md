# SQL Server Tuning Advisor | Engineering starter kit

The editable plan is in **SQL_Server_Tuning_Advisor_Plan.md**. Page numbers in the plan refer to the companion PDF. This kit is a design aid and offline example. It does not include a deployed service, live database connection or benchmark results.

## First 15 minutes

From the extracted kit root, use Python 3.10 or later. The demonstration has no external dependencies, server credentials, provider calls or database access. On Windows, the Python launcher can be used in place of python.

~~~sh
python -B prototype/advisor.py
python -B -m unittest discover -s prototype -v
~~~

Compare the first command with **fixtures/expected.json**. The worked example on page 14 uses **fixtures/orders.json**. The prototype is a reference for porting calculations to .NET. Read **planning/backlog.csv** in dependency order to start development.

The fixture has two complete synthetic hours, multiple runtime rows per grain, multiple wait categories, a client abort and an exception. All times in its input runtime averages are microseconds. The output shows milliseconds. For Q42 the priority is 18.5 points. This is workload exposure. The potential time saving remains unknown. The script assumes that the expression, coverage and eligibility facts have already been bound correctly by a parser. It handles one equality, one range, a simple order and a single database generation. It does not parse SQL, estimate selectivity, generate DDL or implement all nine rules.

## Map of the kit

| File or folder | How to use it |
|---|---|
| sql/ | Fourteen read-only, parameterized T-SQL drafts for a standalone SQL Server 2022 lab, with a manifest and integration checklist. Start with 01 through 05. |
| contracts/finding.* | Example of the review API record and a JSON Schema 2020-12 definition. |
| contracts/reasoning-packet.example.json | Minimal synthetic provider request content. The provider adapter constructs the chat envelope. |
| contracts/explanation.* | Restricted output choices for this example, with no SQL field. Rebuild enums and evidence IDs from each individual request. |
| planning/wait_routing.csv | Eight common wait patterns, the evidence to collect next and shortcuts to avoid. Use the numeric sources in the reference register. |
| planning/rules.json | Nine design proposals with sources, prerequisites, tests and exclusions. Look up the source numbers in planning/references.json. |
| planning/backlog.csv | Nineteen delivery tickets for an engineer and DBA. The 16-week schedule is a planning assumption. |
| planning/benchmark.md and benchmark_runs.csv | Comparison protocol and intentionally empty results log. |
| prototype/ and fixtures/ | Small deterministic Python reference and synthetic inputs. Use the same outputs as golden tests for the C# port. |

## Contract checks beyond JSON Schema

Validate every field server-side. Each review request must match the target, database generation, analysis snapshot and current catalog. Require UTC bounds in ascending order and unique evidence IDs. A verified grade requires a passing experiment from the same configuration. Never accept fields that can enable production execution.

For local Ollama, create the chat request with the approved model, system instruction, a JSON-encoded data message, stream set to false and format set to the schema object. Start at temperature zero. Policy, endpoint, time limit and token budget are server configuration. Enforce the assessment-to-test mapping and evidence support after validation. For example, a rewrite needs both E1 and E3 here. If a model invents E9, suggests a statement, returns extra keys or times out, serve the deterministic finding and audit the rejection. Do not pass raw text, object names or plans to a provider.

## What has been checked

The offline unit tests cover rollups, waits, failures, counter continuity, scoring, catalog differences, evidence gaps and a regression screen. The JSON examples were checked against their schemas. The SQL files received a static check for template bindings and read-only structure. They have not been compiled or run against SQL Server. No production telemetry, model output or benchmark result is included. Validate the SQL in a disposable lab before rollout.
