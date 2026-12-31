# Web dashboard (T05)

The T05 frontend is a React + TypeScript + Vite single-page application in [`web/`](../web). It consumes the existing fixture-only T04 REST API and adds no database connection, SQL execution route, AI provider call or new calculation. All workload totals, exposure scores, findings, evidence and recommendations are rendered from API responses.

## Architecture

| Area | Files | Responsibility |
| --- | --- | --- |
| Entry and shell | `web/src/main.tsx`, `web/src/App.tsx` | Application shell, synthetic banner, skip link, primary navigation and footer. |
| Routing | `web/src/router.tsx` | Tiny History API router for `/` and `/queries/:id`; no router dependency. Unknown routes and malformed percent-encoding render the not-found state. Vite preview serves `index.html` for client routes. |
| API client | `web/src/api/types.ts`, `web/src/api/client.ts` | Typed GET-only client for `/health`, `/v1/analyses/demo`, `/v1/analyses/demo/findings`, query detail/history and finding/evidence/recommendation endpoints. Parses the structured error envelope into `ApiRequestError`. |
| Data loading | `web/src/hooks/useAsync.ts`, `web/src/pages/DashboardPage.tsx`, `web/src/pages/QueryDetailPage.tsx` | Abortable loading with explicit loading, error, unavailable-service, demo-disabled, unknown-query and partial-data states. Detail sub-resources load with `Promise.allSettled` so loaded metrics stay visible when one sub-resource fails. |
| Dashboard | `web/src/pages/DashboardView.tsx` | Totals for regular executions, CPU, duration and logical reads; UTC window, completeness, source and coverage; ranked table with search, evidence-grade filter and sortable columns; exposure disclaimer and unavailable handling. |
| Query review | `web/src/pages/QueryDetailView.tsx`, `QueryPredicateSection.tsx`, `IndexAnalysisSection.tsx` | Execution metrics, regular/aborted/exception categories, waits, plan IDs, interval history, readable SQL predicate patterns, advisory copy snippet, evidence/reasoning/limitations, proposed and withheld actions, index key-order/include/implicit-clustered-key visualization, validation checklist and alternatives. |
| Formatting | `web/src/lib/format.ts`, `web/src/lib/advisorySql.ts` | Unit formatting (`36 s`, `1.8 million`, `200 ms`, `18.5`), unavailable values instead of zero-filling, execution type labels, and advisory SQL formatting. |
| Styling | `web/src/styles.css` | Plain CSS variables, responsive desktop/tablet layout, visible `:focus-visible` outlines, reduced-motion-aware spinner and print-safe tables. No UI or icon dependency. |

### Raw query text boundary

The T04 API intentionally does not return raw SQL or query text. Q42's original and suggested predicate patterns are rendered from typed rewrite and evidence fields. Q77 has no rewrite fields, so the UI shows an explicit insufficient-evidence state and does not fabricate query text, rewrites, index recommendations or performance estimates.

### Advisory-only boundary

Every action is display-only. The frontend exposes no execute, deploy or database modification control. The Q42 "Copy advisory SQL" button copies a commented predicate snippet for DBA review; it does not execute SQL. Checklist checkboxes are local-only and not persisted.

## Dependencies

Runtime dependencies:

- `react` and `react-dom` (React 19).

Development dependencies:

- `typescript` 5.9, `vite` 8, `@vitejs/plugin-react`.
- `vitest`, `jsdom`, `@testing-library/react`, `@testing-library/jest-dom`, `@testing-library/user-event` for unit/component tests.
- `@playwright/test` for browser end-to-end tests and screenshots.

`web/package-lock.json` is committed; CI installs with `npm ci`.

## Configuration

| Setting | Default | Purpose |
| --- | --- | --- |
| `VITE_API_TARGET` | `http://127.0.0.1:5080` | Loopback API target used by the Vite dev and preview proxy for `/health`, `/openapi` and `/v1`. The browser always calls same-origin paths, so the API needs no CORS configuration. |
| `ADVISOR_FIXTURE` | `raw` | Playwright selects the API fixture (`raw` or `aggregated`) through `Advisor__Demo__Fixture`. |
| `ADVISOR_API_CONFIG` | `Debug` | .NET configuration passed by Playwright to `dotnet run` (`Debug` or `Release`). |

The proxy only forwards to the configured loopback target. No external service or telemetry endpoint is contacted.

## Local startup

Prerequisites: .NET SDK from `global.json` and Node.js 22.12 or later (Node 22 LTS or 24+). On Windows, use `npm.cmd` if PowerShell blocks `npm.ps1`.

Terminal 1 — fixture-only API:

```sh
dotnet run --project src/Advisor.Api
```

Terminal 2 — Vite dev server:

```sh
npm --prefix web install
npm --prefix web run dev
```

Open `http://127.0.0.1:5173`. To use the aggregated fixture, start the API with:

```sh
dotnet run --project src/Advisor.Api -- --Advisor:Demo:Fixture=aggregated
```

To point the frontend at another loopback API port, set `VITE_API_TARGET=http://127.0.0.1:<port>` before starting Vite.

## Test and build commands

From the repository root:

```sh
npm --prefix web ci
npm --prefix web run typecheck
npm --prefix web test
npm --prefix web run build
```

Browser tests start the real local API and Vite preview automatically. Install Chromium once:

```sh
npm --prefix web exec playwright install chromium
```

Run both fixture formats:

```sh
ADVISOR_FIXTURE=raw npm --prefix web run test:e2e
ADVISOR_FIXTURE=aggregated npm --prefix web run test:e2e
```

On PowerShell:

```powershell
$env:ADVISOR_FIXTURE = "raw"; npm.cmd --prefix web run test:e2e
$env:ADVISOR_FIXTURE = "aggregated"; npm.cmd --prefix web run test:e2e
```

The browser suite covers the dashboard-to-Q42/Q77 workflow, Q42 mandatory values, suppressed duplicate index explanation, Q77 insufficient evidence, both fixture formats, API unavailable with retry, demo-disabled, empty workload, unknown/invalid IDs, partial sub-resource failures, desktop and tablet viewport overflow, keyboard navigation with visible focus, reload stability and documentation screenshots. The `@screenshots` test writes only from the `raw` run into [`docs/screenshots/`](screenshots/).

## First demo path

1. Open the dashboard at `http://127.0.0.1:5173` and confirm the synthetic banner and totals.
2. Confirm Q77 (81.5 exposure) ranks above Q42 (18.5 exposure) and that exposure is labelled as observed workload, not predicted savings.
3. Open Q42: verify 1,200 regular executions, 36 s CPU, 240 s duration, 1.8 million logical reads, 200 ms mean duration and 18.5 exposure.
4. Review the side-by-side predicate patterns, copy the advisory snippet, inspect the existing covering index keys/includes/implicit clustered key, and read why another covering index is withheld.
5. Step through the validation checklist and alternatives; note that no measured improvement is claimed and nothing executes.
6. Return to the dashboard and open Q77: confirm insufficient evidence, unavailable waits, and no rewrite or index recommendation.

## Screenshots

- [`screenshots/dashboard.png`](screenshots/dashboard.png) — desktop workload dashboard (raw fixture).
- [`screenshots/q42-detail.png`](screenshots/q42-detail.png) — Q42 rewrite, evidence and covering-index review.
- [`screenshots/q77-detail.png`](screenshots/q77-detail.png) — Q77 insufficient-evidence review.
- [`screenshots/dashboard-tablet.png`](screenshots/dashboard-tablet.png) — 768 px tablet layout.

All screenshots show bundled synthetic data only.
