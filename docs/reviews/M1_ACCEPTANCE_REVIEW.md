# M1 acceptance review (T01–T05)

Date: 2026-12-31
Scope: Milestone M1 only — offline scaffold, workload mathematics, bounded diagnostic decisions, fixture-only read-only API, and the React browser demo.
Baseline reviewed: `development` at `6d8220e` (T05), plus the uncommitted Windows helper scripts and documentation already present in the working tree.

## Verdict

**M1 is accepted for release as a synthetic, offline demo.** All M1 acceptance cases in `docs/M1.md` are covered by executable tests, the numeric and diagnostic outputs match the reference kit, both synthetic fixture formats agree, and no database, SQL execution, external service or AI provider path exists. No T06+ work was added.

Three confirmed defects were found and fixed with regression tests:

1. **Frontend crash on malformed route encoding (T05).**
   - Finding: `parseRoute` called `decodeURIComponent` without error handling. Loading `/queries/%E0%A4%A` threw a `URIError` during render instead of showing a recoverable state.
   - Correction: `web/src/router.tsx` now catches malformed percent-encoding and routes to the existing not-found view.
   - Test: new `web/src/router.test.ts` verifies normal/decoded routes and that malformed encoding returns `{ name: 'notFound' }`; failed before the fix with `URIError: URI malformed`.
2. **500 responses lost security headers (T04).**
   - Finding: the exception middleware called `Response.Clear()` after setting `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`, removing both headers from structured internal-error responses.
   - Correction: `src/Advisor.Api/ApiApplication.cs` centralizes header application and reapplies the headers after clearing the response.
   - Test: `ApiErrorAndSecurityTests.Internal_error_response_keeps_no_store_and_nosniff_headers` triggers an injected malformed fixture; it failed before the fix with a missing `no-store` header.
3. **Loopback binding guard could be bypassed through Kestrel configuration (T04).**
   - Finding: startup validation only inspected `urls`/`ASPNETCORE_URLS`. A non-loopback `Kestrel:Endpoints:*:Url` or wildcard `HTTP_PORTS`/`HTTPS_PORTS` configuration bypassed the documented loopback-only guarantee.
   - Correction: `EnsureLoopbackBinding` now also validates `Kestrel:Endpoints:*:Url` values and rejects wildcard `HTTP_PORTS`/`HTTPS_PORTS` configuration.
   - Test: `ApiErrorAndSecurityTests.Non_loopback_kestrel_endpoint_binding_is_rejected` covers `--Kestrel:Endpoints:Http:Url http://0.0.0.0:5080` and `--HTTP_PORTS 5080`; both failed before the fix because no exception was thrown.

No other confirmed acceptance defects were found. `docs/API.md` and `docs/WEB.md` were updated to describe the strengthened binding guard, header behavior and malformed-route handling.

## Acceptance review by card

### T01 — .NET workspace and safety boundaries

- Solution `Advisor.slnx` builds offline with committed `packages.lock.json` files; locked restore succeeds for all six projects.
- `Advisor.Core` has no infrastructure references; `Advisor.Collector` remains an inert worker with only the hosting dependency and no registered targets. Existing boundary tests pass.
- Loopback API, inert worker, planning checks and CI workflow cover the documented scaffold requirements.
- `Advisor.Api` rejects non-loopback URLs, query strings/bodies on data endpoints, non-GET methods and unknown routes; no SQL execution or DDL route exists.
- CI workflow definitions for both .NET and web jobs are consistent with the local commands; see remaining verification boundary below.

### T02 — Workload mathematics

- Raw microsecond fixture (`reference/fixtures/orders.json`) and aggregated millisecond fixture (`fixtures/interval_totals.json`) produce identical rollups and analyses.
- Verified reference values: Q42 1,200 calls, 36,000 ms CPU, 240,000 ms duration, 1,800,000 read pages, 200 ms mean, 18.5 exposure points; Q77 3,000 calls, 144,000 ms CPU, 960,000 ms duration, 10,200,000 read pages, 320 ms mean, 81.5 exposure points; all-regular totals 4,200 calls, 180,000 ms CPU, 1,200,000 ms duration, 12,000,000 read pages.
- Waits are aggregated separately (Q42 Buffer IO 3,600 ms and Lock 150 ms); Q77 has no wait capture and reports unavailable/null rather than zero.
- Aborted and exception execution types stay outside regular ranking totals. Incomplete windows suppress exposure scoring, replay replaces complete grains including waits, counter resets yield unknown deltas, and duplicate wait categories do not multiply runtime totals.
- Known limitation preserved from M1 design: p95 cannot be derived from interval means, and measured savings remain unknown.

### T03 — Evidence-backed decisions

- Q42 produces `test_rewrite_suppress_covered_index` with `corroborated` confidence, evidence E1–E4, typed UTC half-open datetime2 range rewrite, and a withheld duplicate index explanation based on keys [2,3], includes [4] and implicit clustered key [1].
- Q77 produces `collect_more_evidence` with `clue` confidence at 81.5 exposure points, unavailable catalog/predicate/access evidence, no fabricated rewrite, and withdrawn index recommendation.
- Decision cases from `docs/M1.md` are covered: missing TotalDue coverage/reversed prefix offers alternatives; disabled/filtered/hypothetical indexes are not treated as equivalent; stale catalog or unresolved semantics requires manual review; blocking evidence overrides the small lock wait; incomplete window/zero denominator suppresses priority; missing wait capture stays unavailable; changed query/plan IDs keep the computed decision under the new identity; raw/aggregated parity fails when one total is mutated.
- Finding records validate against `reference/contracts/finding.schema.json` (JSON Schema 2020-12), preserve `can_execute=false`, and never claim measured savings.

### T04 — Fixture-only review API

- All documented routes are GET-only and typed; OpenAPI at `docs/openapi/advisor-api.v1.json` matches the served `/openapi/v1.json` exactly and lists only read-only routes.
- Responses are marked `synthetic: true`; no raw SQL/query text, executable flags, fixture paths, secrets or connection strings are returned. The OpenAPI description contains no execute/targets/experiments route.
- IDs are validated; unknown IDs and disabled demo return structured 404 without file disclosure; malformed injected fixtures return structured 500 without stack traces or internal details.
- Loopback binding rejection now covers CLI/host URLs, Kestrel endpoint URLs and wildcard port settings. All responses, including 500s after the fix, carry `no-store` and `nosniff`.
- Direct live checks on both `raw` and `aggregated` fixtures returned `/health` `ok/Advisor.Api` and identical Q42/Q77 outputs and actions.

### T05 — Browser demonstration

- React 19 + TypeScript 5.9 + Vite 8 SPA consumes the T04 API through same-origin Vite proxy paths; no CORS configuration, no UI/icon/router dependency and no duplicated scoring logic on the client.
- Dashboard displays totals, UTC window/completeness/source coverage, synthetic/live distinction, Q77 above Q42, search/evidence filter/sorting, and explicit unavailable handling.
- Q42 review displays all mandatory metrics, waits, categories, intervals, typed predicate patterns, copy-only advisory SQL, evidence/reasoning/limitations, proposed and withheld actions, covering index key-order/includes/implicit cluster visualization, validation checklist and alternatives.
- Q77 review displays insufficient evidence and unavailable waits with no fabricated query text, rewrite, index recommendation or performance estimate.
- Loading, API unavailable with retry, demo-disabled, empty workload, unknown/invalid query IDs, unknown/malformed routes and partial sub-resource failures render explicit states; loaded metrics stay visible when sub-resources fail.
- Responsive desktop/tablet layout, horizontal table overflow guidance, skip link, keyboard focus and Enter/Space activation are covered by Playwright tests. Raw query text boundary is enforced by the API and rendered honestly in the UI.

## Architecture and extensibility assessment

- **Boundaries are clean:** Core owns aggregation and diagnostic rules; API maps DTOs and composes read-only snapshots; Collector is separate and inert; the web app formats and renders only. No database driver, SQL client, AI SDK or model call exists in M1 code.
- **Collector and monitoring extension path:** `Advisor.Collector` can gain an allowlisted connection boundary in T07 without changing Core math or the frontend contract; workload and diagnostic contracts are typed inputs suitable for persisted facts from additional collectors.
- **API/data extension path:** `IDemoFixtureSource` and `DemoDataService` isolate snapshot composition. Future persisted analyses will need an async repository/service abstraction and PostgreSQL migrations (T10+); the current synchronous singleton is intentionally demo-only and small. Rule dispatch in `DiagnosticEngine` is bounded and easy to extend, though a larger rule set will eventually benefit from rule registration rather than a larger switch.
- **Health/monitoring:** `/health` is currently a static liveness response ("ok"). Liveness/monitoring of collectors and persistence should be added with those components in later milestones; this does not require restructuring M1 contracts.
- **Frontend:** Custom History router and typed API client are small and dependency-light. Adding more review pages or routes is straightforward; no state management or build changes are needed yet.

## Verification evidence

Run on Windows from the repository root on 2026-12-31:

| Check | Command | Result |
| --- | --- | --- |
| Planning/reference | `python tools/plan.py check` | 25 task records verified; 19 reference tests passed; fixture parity passed for 6 runtime and 4 wait groups (Q42 18.5, Q77 81.5). |
| Locked restore | `dotnet restore Advisor.slnx --locked-mode` | Succeeded for all 6 projects from committed lock files. |
| .NET build (Debug) | `dotnet build Advisor.slnx --no-restore` | 0 warnings, 0 errors. |
| .NET test (Debug) | `dotnet test Advisor.slnx --no-build` | 215 passed, 0 failed, 0 skipped (Core 189, Api 23, Collector 3). |
| .NET build (Release) | `dotnet build Advisor.slnx --no-restore --configuration Release` | 0 warnings, 0 errors. |
| .NET test (Release) | `dotnet test Advisor.slnx --no-build --configuration Release` | 215 passed, 0 failed, 0 skipped (Core 189, Api 23, Collector 3). |
| Frontend typecheck | `npm.cmd --prefix web run typecheck` | Passed, 0 errors. |
| Frontend unit/component | `npm.cmd --prefix web test` | 7 files, 26 tests passed (previously 23; added 3 router tests). |
| Frontend build | `npm.cmd --prefix web run build` | Succeeded (Vite 8.4.6; production bundle built). |
| Browser tests (raw) | `ADVISOR_FIXTURE=raw`, `ADVISOR_API_CONFIG=Release`, `npm.cmd --prefix web run test:e2e` | 14 passed, 0 failed. |
| Browser tests (aggregated) | `ADVISOR_FIXTURE=aggregated`, `ADVISOR_API_CONFIG=Release`, `npm.cmd --prefix web run test:e2e` | 13 passed, 0 failed, 1 skipped (`@screenshots` intentionally raw-only). |
| Live fixture parity spot check | Released API on loopback with both fixtures; `GET /health`, `/v1/analyses/demo`, `/queries/42`, `/queries/77`, `/findings` | Both fixtures: `ok/Advisor.Api`, `synthetic: true`; Q42 18.5 points / 1,200 calls / 36,000 cpu_ms / 200 ms mean / waits available / `test_rewrite_suppress_covered_index`; Q77 81.5 points / 3,000 calls / 144,000 cpu_ms / 320 ms mean / waits unavailable / `collect_more_evidence`. |

Screenshots were refreshed by the raw `@screenshots` Playwright run and visually inspected:

- `docs/screenshots/dashboard.png` — synthetic banner, totals 4,200 / 180 s / 1,200 s / 12 million, Q77 above Q42, source/coverage and ranked table.
- `docs/screenshots/q42-detail.png` — Q42 metrics, predicate patterns and copy-only advisory SQL, evidence E1–E4, withheld duplicate index, index key/include/implicit-key visualization, validation checklist.
- `docs/screenshots/q77-detail.png` — Q77 81.5 exposure with insufficient evidence, unavailable waits, withheld rewrite/index recommendation.
- `docs/screenshots/dashboard-tablet.png` — 768 px layout with stacked cards and horizontally scrollable table guidance.

## Remaining blockers and risks

No M1 code or acceptance blockers remain. The following boundaries and future risks are recorded accurately:

- **No live validation:** M1 intentionally uses synthetic fixtures only. No SQL Server, PostgreSQL, AI provider or live collector was contacted or validated; a separate authorized lab is required for T06/T09 and later lab tasks.
- **CI not executed remotely:** The GitHub Actions workflow was validated locally through the equivalent commands, but this offline environment did not run it on GitHub Actions. Confirm the workflow on the next push to `development` (and never merge/push `main` without authorization).
- **Browser/accessibility coverage:** Playwright ran in Chromium only; no Firefox/WebKit runs and no full WCAG/screen-reader audit were performed. Keyboard focus, skip link, responsive viewports and semantics are covered by tests and manual inspection.
- **Demo-only persistence/health:** There is no PostgreSQL schema, repository layer, authentication/multi-user control or dependency-aware health check yet; those are planned with later milestones (T10, T17, T24) and do not affect M1 demo acceptance.
- **Static screenshots:** Screenshots are local test artifacts from the raw synthetic fixture and are not generated in CI.

## Next step

T06 is a lab task requiring an authorized SQL Server environment. The next eligible offline task is **T07 — Implement the worker connection boundary**, which should preserve the separate collector process, fixed allowlisted catalog, typed parameters and loopback/inert boundaries verified here.
