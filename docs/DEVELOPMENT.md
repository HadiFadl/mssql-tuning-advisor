# Local development

The T01 scaffold runs offline. It does not connect to SQL Server, PostgreSQL, a model provider or any external service, and it needs no credentials.

## Prerequisites

- .NET SDK `10.0.405` or a later `10.0.4xx` patch, as pinned by `global.json` with `rollForward: latestPatch`.
- Python 3.10 or later for the planning and reference checks.
- Optional: Node.js is not needed until the web application in T05.

## Restore, build and test

From the repository root:

```sh
python tools/plan.py check
dotnet restore Advisor.slnx --locked-mode
dotnet build Advisor.slnx --no-restore
dotnet test Advisor.slnx --no-build
```

Each project commits a `packages.lock.json` file. CI restores with `--locked-mode`, so an unreviewed dependency change fails restore. After an intentional package version change, regenerate the locks locally with `dotnet restore Advisor.slnx --force-evaluate` and commit the updated lock files.

On Windows, use `py -3` in place of `python` if necessary.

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

The health response includes no secrets, target details or connection strings. To choose another loopback port, pass `--urls http://127.0.0.1:<port>` to `dotnet run`.

## Start the inert worker

```sh
dotnet run --project src/Advisor.Collector
```

With no registered targets, the worker logs that no targets are configured and waits for shutdown without opening network connections. Stop it with Ctrl+C. The collector has only the `Microsoft.Extensions.Hosting` dependency and no database client yet; T07 adds the connection boundary.

## Solution layout

| Path | Purpose |
| --- | --- |
| `src/Advisor.Core` | Pure C# core library. It has no package, project or framework references; a test enforces the boundary. |
| `src/Advisor.Api` | Minimal ASP.NET Core API with `GET /health`. |
| `src/Advisor.Collector` | Inert .NET worker; safe with no targets. |
| `tests/Advisor.Core.Tests` | Core marker and dependency boundary tests. |
| `tests/Advisor.Api.Tests` | Real loopback Kestrel health-endpoint test. |
| `tests/Advisor.Collector.Tests` | Worker startup test with a network-event probe and dependency check. |
| `.github/workflows/ci.yml` | Runs the Python reference check, locked restore, build and .NET tests. |

Empty storage and AI modules are intentionally deferred until tasks have callers for them.
