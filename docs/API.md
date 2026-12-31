# Fixture-only review API (v1)

T04 exposes a read-only review API over bundled synthetic workloads. It has no database connection, no SQL execution route and no dependency on an AI provider. Every review response is marked `"synthetic": true` and every action/flag is advisory (`"can_execute": false`).

The API binds to loopback only. Non-loopback `--urls` values (for example `http://0.0.0.0:5080` or a LAN address), `Kestrel:Endpoints:*:Url` values and wildcard `HTTP_PORTS`/`HTTPS_PORTS` configuration are rejected at startup. Clients cannot submit file paths, URLs, SQL, bodies or query parameters; data endpoints return `400` when a query string or body is present.

## Run

```sh
dotnet run --project src/Advisor.Api
```

The launch profile listens on `http://127.0.0.1:5080`. The machine-readable description is committed at [`docs/openapi/advisor-api.v1.json`](openapi/advisor-api.v1.json) and served at `GET /openapi/v1.json`.

### Configuration

| Setting | Default | Purpose |
| --- | --- | --- |
| `Advisor:Demo:Enabled` | `true` | Enable the synthetic data endpoints. When `false`, data endpoints return `404` with `demo_disabled`; `/health` and `/openapi/v1.json` remain available. |
| `Advisor:Demo:Fixture` | `raw` | Selects a server-side embedded synthetic fixture pair: `raw` (microsecond averages from `reference/fixtures/orders.json`) or `aggregated` (millisecond totals from `fixtures/interval_totals.json`). Both use the pre-bound Q42 diagnostic case. |

Example with the aggregated fixture:

```sh
dotnet run --project src/Advisor.Api -- --Advisor:Demo:Fixture=aggregated
```

Tests inject a different `IDemoFixtureSource` through the host service collection; no HTTP input selects files.

## Endpoints

| Method | Route | Response |
| --- | --- | --- |
| GET | `/health` | Service availability: `{"status":"ok","service":"Advisor.Api"}`. Contains no secrets or targets. |
| GET | `/openapi/v1.json` | OpenAPI 3.1 description for API v1. |
| GET | `/v1/analyses/demo` | Synthetic analysis summary: UTC window, coverage, all-regular totals, ranked queries and links. |
| GET | `/v1/analyses/demo/queries` | Ranked regular queries with exposure, mean duration, plan IDs, interval IDs, wait capture and links. |
| GET | `/v1/analyses/demo/queries/{id}` | Query detail with regular totals, per-execution-type totals (including aborts/exceptions), waits and links. |
| GET | `/v1/queries/{id}/history` | Per-interval costs and wait categories split by execution type, plus regular totals. |
| GET | `/v1/analyses/demo/findings` | Findings sorted by exposure with coverage, synthetic marker and detail/evidence/recommendation links. |
| GET | `/v1/findings/{id}` | Read-only finding record matching `reference/contracts/finding.schema.json` (JSON Schema 2020-12). |
| GET | `/v1/findings/{id}/evidence` | Evidence items, reasoning steps referencing evidence IDs, and limitations. |
| GET | `/v1/findings/{id}/recommendation` | Advisory action, confidence, proposed/withheld actions, rewrite and index analysis, validation checklist. |

Query IDs are positive integers (`42`, `77` in the demo). Finding IDs are opaque strings returned by the findings list (`demo-1-q42-1`, `demo-1-q77-1`). Only GET is routed; other methods on known paths return a structured `405`.

## Structured errors

All error responses use the same JSON envelope:

```json
{
  "error": {
    "code": "query_not_found",
    "message": "The requested synthetic query was not found in demo mode.",
    "status": 404
  }
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `invalid_request` | Query string, request body or transfer encoding supplied to a read endpoint. |
| 400 | `invalid_query_id` | Query ID is not a positive integer. |
| 400 | `invalid_finding_id` | Finding ID is empty, too long or contains control characters. |
| 404 | `demo_disabled` | `Advisor:Demo:Enabled=false`. No fixture files are disclosed or loaded. |
| 404 | `query_not_found` / `finding_not_found` | Unknown synthetic ID. No file or host path is disclosed. |
| 404 | `not_found` | Unknown route or unversioned path (for example `/v1/execute`). |
| 405 | `method_not_allowed` | Non-GET method on a known route. |
| 500 | `internal_error` | Injected fixture or internal failure. The response does not include stack traces or file paths. |

## Synthetic demonstration

`GET /v1/analyses/demo/findings` returns Q77 first (`81.5` exposure points, `clue`, `collect_more_evidence`) and Q42 second (`18.5`, `corroborated`, `test_rewrite_suppress_covered_index`). `GET /v1/findings/demo-1-q42-1/recommendation` proposes testing a typed UTC half-open range and withholds a duplicate covering index because the existing index prefix and implicit clustered locator already cover the projection. No proposed test or action is executable by the API.

`GET /v1/queries/42/history` returns both intervals with regular, aborted and exception execution types separated. Wait capture appears only where supplied; missing waits are reported as `wait_capture_available: false` and `wait_milliseconds: null`, never as zero-filled data.

All responses, including structured errors and internal failures, carry `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`.
