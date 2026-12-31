# Local development

The T01 scaffold runs offline. It does not connect to SQL Server, PostgreSQL, a model provider or any external service, and it needs no credentials.

## Prerequisites

- .NET SDK `10.0.405` or a later `10.0.4xx` patch, as pinned by `global.json` with `rollForward: latestPatch`.
- Python 3.10 or later for the planning and reference checks.
- Node.js `22.12` or later (Node 22 LTS or 24+) and npm for the T05 web dashboard in `web/`.

## Restore, build and test

From the repository root:

```sh
python tools/plan.py check
dotnet restore Advisor.slnx --locked-mode
dotnet build Advisor.slnx --no-restore
dotnet test Advisor.slnx --no-build
```

Each project commits a `packages.lock.json` file. CI restores with `--locked-mode`, so an unreviewed dependency change fails restore. After an intentional package version change, regenerate the locks locally with `dotnet restore Advisor.slnx --force-evaluate` and commit the updated lock files.

On Windows, use `py -3` in place of `python` if necessary. To prepare an offline Python environment, run `prepare-python-offline.bat` from the repository root; it creates `.venv` using the installed Python without downloading packages and verifies the reference checks.

## Start the API

```sh
dotnet run --project src/Advisor.Api
```

The launch profile listens on loopback only at `http://127.0.0.1:5080`. Verify the health endpoint from another terminal:

```sh
curl http://127.0.0.1:5080/health
```

Expected response:

```json
{"status":"ok","service":"Advisor.Api"}
```

The health response includes no secrets, target details or connection strings. To choose another loopback port, pass `--urls http://127.0.0.1:<port>` to `dotnet run`. Non-loopback bindings are rejected at startup.

The fixture-only review endpoints run by default over the embedded synthetic workload. Try the summary and OpenAPI description:

```sh
curl http://127.0.0.1:5080/v1/analyses/demo
curl http://127.0.0.1:5080/openapi/v1.json
```

Disable demo data with `--Advisor:Demo:Enabled=false` (data routes then return structured 404) or select the aggregated synthetic input with `--Advisor:Demo:Fixture=aggregated`. See [API.md](API.md) for endpoints, error codes and boundaries.

## Start the web dashboard

The React + TypeScript + Vite dashboard consumes the fixture-only API through a same-origin Vite proxy. Keep the API from the previous section running on loopback port 5080, then in a second terminal run:

```sh
npm --prefix web install
npm --prefix web run dev
```

Open `http://127.0.0.1:5173`. The browser calls `/v1/...` on the Vite origin and the proxy forwards to `http://127.0.0.1:5080` by default. Set `VITE_API_TARGET=http://127.0.0.1:<port>` if the API listens elsewhere.

On Windows, `start-advisor.bat` starts both the API and Vite in separate command windows, waits for them to respond, and opens the dashboard in the default browser. Optional arguments: `start-advisor.bat aggregated` selects the aggregated fixture, and `start-advisor.bat --no-browser` skips opening the browser. Close the spawned command windows to stop the application.

Frontend checks from the repository root:

```sh
npm --prefix web run typecheck
npm --prefix web test
npm --prefix web run build
```

Browser tests start the real local API and Vite preview automatically. Install Chromium once with `npm --prefix web exec playwright install chromium`, then run `npm --prefix web run test:e2e` with `ADVISOR_FIXTURE=raw` and with `ADVISOR_FIXTURE=aggregated` (PowerShell: set `$env:ADVISOR_FIXTURE` before the command). The `raw` run also refreshes the synthetic screenshots in `docs/screenshots/`. See [WEB.md](WEB.md) for architecture, configuration, test coverage and the first demo path.

## Start the inert worker

```sh
dotnet run --project src/Advisor.Collector
```

With no registered targets, the worker logs that no targets are configured and waits for shutdown without opening network connections. Stop it with Ctrl+C. The collector has only the `Microsoft.Extensions.Hosting` dependency and no database client yet; T07 adds the connection boundary.

## Solution layout

| Path | Purpose |
| --- | --- |
| `src/Advisor.Core` | Pure C# core library. It has no package, project or framework references; a test enforces the boundary. |
| `src/Advisor.Api` | Read-only ASP.NET Core API: health, OpenAPI description and fixture-only review endpoints. |
| `src/Advisor.Collector` | Inert .NET worker; safe with no targets. |
| `tests/Advisor.Core.Tests` | Core aggregation, diagnostic rule, reference parity and dependency boundary tests. |
| `tests/Advisor.Api.Tests` | Real loopback Kestrel integration tests for Q42/Q77 workflows, both input formats, errors, security boundaries and JSON Schema validation. |
| `docs/openapi/advisor-api.v1.json` | Versioned OpenAPI 3.1 description served at `GET /openapi/v1.json`. |
| `tests/Advisor.Collector.Tests` | Worker startup test with a network-event probe and dependency check. |
| `web/` | React + TypeScript + Vite dashboard, unit/component tests (`src/**/*.test.*`) and Playwright browser tests (`e2e/`). |
| `docs/screenshots/` | Synthetic dashboard and Q42/Q77 review screenshots. |
| `.github/workflows/ci.yml` | Runs the Python reference check, locked .NET restore/build/tests, and frontend install/typecheck/unit tests/build/browser tests for both fixtures. |

Empty storage and AI modules are intentionally deferred until tasks have callers for them.
