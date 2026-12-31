# SQL Server Tuning Advisor

> **Monitoring extension (M1-P):** The accepted M1 application is an offline synthetic demo. [PLAN.md](PLAN.md) now proposes an integrated read-only monitoring, health, checklist and tuning workspace; [docs/M2.md](docs/M2.md) defines the next lab vertical slice. The owner-supplied [DBA script reference](reference-dba/README.md) is byte-pinned and statically audited, not scheduled or executed. See [monitoring architecture](docs/monitoring/architecture.md), [script audit](docs/monitoring/script-audit.md), [traceability](docs/monitoring/traceability.md) and [task inventory](TASKS.md). **Implementation is paused pending M1-P-R owner approval**, and live validation needs a separately authorized lab.

**Project status — M1 synthetic demo available (T01–T05).** The repository includes the original research and reference kit, the offline .NET core/API/collector, and a React + TypeScript dashboard that consumes the fixture-only review API. It uses bundled synthetic data only: no SQL Server, PostgreSQL, AI provider, model or credential is contacted, and no SQL is executed.

![Synthetic workload dashboard](docs/screenshots/dashboard.png)

## Demo in two terminals

Prerequisites: .NET SDK from `global.json`, Node.js 22.12 or later, and Python 3.10+ for planning checks. From the repository root:

```sh
dotnet run --project src/Advisor.Api
```

```sh
npm --prefix web install
npm --prefix web run dev
```

Open `http://127.0.0.1:5173`. The API listens on loopback `http://127.0.0.1:5080`; Vite proxies `/health`, `/openapi` and `/v1` to it so no CORS configuration is needed.

On Windows, two batch helpers are included at the repository root:

- `prepare-python-offline.bat` creates a local `.venv` without network access, verifies Python 3.10+, and runs `tools\plan.py check`.
- `start-advisor.bat` starts the loopback API and Vite dashboard in separate windows, waits until both respond, and opens `http://127.0.0.1:5173` in the default browser. Use `start-advisor.bat aggregated` for the aggregated fixture or `start-advisor.bat --no-browser` to skip opening the browser.

First demo path:

1. Confirm the synthetic banner, totals and ranked list; Q77 (81.5 exposure) ranks above Q42 (18.5). Exposure is observed workload ranking, not predicted savings.
2. Open Q42: 1,200 regular executions, 36 s CPU, 240 s duration, 1.8 million logical reads, 200 ms mean duration, 18.5 exposure. Review the original `YEAR(column 3) = @year` pattern beside the typed half-open UTC range, copy the advisory SQL snippet (copy only — nothing executes), inspect the existing covering index keys/includes/implicit clustered key, and read why another covering index is withheld.
3. Review Q42 evidence, reasoning, limitations, proposed/withheld actions, alternatives and the validation checklist. No measured performance improvement is claimed.
4. Open Q77: exposure 81.5 ranks first but diagnostic evidence is insufficient. Waits are unavailable, and no query text, rewrite, index recommendation or performance estimate is fabricated.

For the aggregated synthetic fixture, start the API with `-- --Advisor:Demo:Fixture=aggregated`. See [docs/WEB.md](docs/WEB.md) for architecture, configuration, test commands and all screenshots.

### Screenshots (synthetic data only)

| Q42 rewrite and covering-index review | Q77 insufficient evidence |
| --- | --- |
| ![Q42 detail](docs/screenshots/q42-detail.png) | ![Q77 detail](docs/screenshots/q77-detail.png) |

## Open in Codex or another coding agent

Extract the ZIP and open the folder containing this README as your project root. If your agent operates on a remote repository, import the folder contents into a private repository you control, with AGENTS.md at its root. Do not upload SQL Server credentials or telemetry. Other agents can read AGENTS.md and PLAN.md explicitly.

For a smaller first change, use only T01 and its card in tasks/. A fresh chat can resume using the commands below.

## Planning and test commands

From this directory, with Python 3.10 or newer. The commands do not call a model, open a database connection or contact an external service.

```sh
python tools/plan.py check
python tools/plan.py status
python tools/plan.py next
python tools/plan.py prompt T05
```

On Windows use `py -3` if necessary, and `npm.cmd` if PowerShell blocks `npm.ps1`. For the next lab task, use `python tools/plan.py next --lane lab`. The helper prints the ticket. It cannot run a lab or change completion state.

Application checks:

```sh
dotnet restore Advisor.slnx --locked-mode
dotnet build Advisor.slnx --no-restore
dotnet test Advisor.slnx --no-build
npm --prefix web ci
npm --prefix web run typecheck
npm --prefix web test
npm --prefix web run build
```

Browser tests require Chromium once (`npm --prefix web exec playwright install chromium`) and start the real local API plus Vite preview automatically. Run them for both fixtures:

```sh
ADVISOR_FIXTURE=raw npm --prefix web run test:e2e
ADVISOR_FIXTURE=aggregated npm --prefix web run test:e2e
```

PowerShell: set `$env:ADVISOR_FIXTURE = "raw"` (or `"aggregated"`) before running `npm.cmd --prefix web run test:e2e`.

## Navigation

- [Build plan](PLAN.md) gives the architecture, order of work, reviews and release boundaries.
- [Task index](TASKS.md) links 25 individual work orders to the 19 earlier engineering tickets.
- [Agent instructions](AGENTS.md) preserve project rules between sessions.
- [Progress](progress.json) and [handoff prompts](docs/PROMPTS.md) support passing work between agents.
- [First milestone](docs/M1.md) defines the API, reference calculations and executable acceptance cases.
- [Web dashboard](docs/WEB.md) documents the T05 frontend architecture, dependencies, configuration, tests and demo path.
- [Local development](docs/DEVELOPMENT.md) documents startup, build and test commands for the .NET services and web dashboard.
- [Reference kit](reference/README.md) holds the original design, contracts, sample data, SQL, studies, benchmark protocol and Python tests.

The development stack is .NET 10, React with TypeScript, PostgreSQL and a separate SQL Server collector. The Python tooling is for the handoff and reference checks. M1 uses synthetic data. M2 introduces the first real SQL Server lab validation.
