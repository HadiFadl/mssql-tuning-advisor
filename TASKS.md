# Implementation and review tickets

Read [AGENTS.md](AGENTS.md). The table is in dependency order; each Requires cell lists direct prerequisites. Original IDs map to the [engineering backlog](reference/planning/backlog.csv). Review is a human lane and lab/store/model/pilot work requires authorized environments. Optional cards never block the required release path. See [PLAN.md](PLAN.md) for effort and milestone gates.

| Task | Deliverable | Lane | Requires | Original |
|---|---|---|---|---|
| M1 · [T01](tasks/T01.md) | Create the .NET workspace | offline | None | A01 |
| M1 · [T02](tasks/T02.md) | Port the workload mathematics | offline | T01 | A01, A04 |
| M1 · [T03](tasks/T03.md) | Build the first evidence-backed recommendation | offline | T02 | C02, D01 |
| M1 · [T04](tasks/T04.md) | Expose a fixture-only review API | offline | T03 | A04, D02 |
| M1 · [T05](tasks/T05.md) | Demonstrate Q42 in a browser | offline | T04 | A04, D02 |
| M1 · [M1-P](tasks/M1-P.md) | Design monitoring architecture and extend the roadmap | offline | T05 | — |
| M1 · [M1-P-R](tasks/M1-P-R.md) | Approve the monitoring plan | review | M1-P | — |
| M2 · [T06](tasks/T06.md) | Prepare an isolated SQL Server lab | lab | M1-P-R | A02 |
| M2 · [T07](tasks/T07.md) | Implement the worker connection boundary | offline | T01, M1-P-R | A03 |
| M2 · [MON-02](tasks/MON-02.md) | Register fixed collectors and typed telemetry | offline | T07 | — |
| M2 · [MON-03](tasks/MON-03.md) | Collect instance, database and storage evidence | offline | MON-02 | — |
| M2 · [MON-04](tasks/MON-04.md) | Collect active requests, blocking and transactions | offline | MON-02 | — |
| M2 · [T08](tasks/T08.md) | Collect complete runtime and wait intervals | offline | T02, MON-02 | A04 |
| M2 · [MON-10A](tasks/MON-10A.md) | Deliver the lab monitoring API and workspace | offline | MON-03, MON-04, T08 | — |
| M2 · [T09](tasks/T09.md) | Reconcile the first live lab report | lab | T06, MON-10A | A03, A04 |
| M2 · [M2-R](tasks/M2-R.md) | Review integrated monitoring acceptance | review | T09 | — |
| M3 · [T10](tasks/T10.md) | Persist facts with replay-safe transactions | store | M2-R | B01 |
| M3 · [T11](tasks/T11.md) | Capture index definitions, hints and counter history | offline | M2-R | B02 |
| M3 · [MON-05](tasks/MON-05.md) | Add operational snapshot sources | offline | M2-R, T10 | — |
| M3 · [T12](tasks/T12.md) | Schedule collection and measure its cost | lab | M2-R, T10, T11, MON-05 | B01, B02, B03 |
| M4 · [T13](tasks/T13.md) | Bind T-SQL and extract safe Showplan features | offline | T11 | C01 |
| M4 · [T14](tasks/T14.md) | Diagnose regression, blocking and query shape | offline | T03, T13, MON-04 | C02, C03 |
| M4 · [T15](tasks/T15.md) | Compare and consolidate index alternatives | offline | T03, T13 | D01 |
| M4 · [MON-08](tasks/MON-08.md) | Assess operational health from historical evidence | offline | T12 | — |
| M4 · [MON-09](tasks/MON-09.md) | Forecast capacity and flag anomalies | offline | MON-08 | — |
| M4 · [MON-11](tasks/MON-11.md) | Correlate operational and query evidence | offline | T14, MON-08 | — |
| M4 · [T16](tasks/T16.md) | Deliver the query and index review queue | offline | MON-10A, T14, T15, MON-11 | C03, D02 |
| M5 · [T17](tasks/T17.md) | Secure reviews and release the internal MVP | lab | T12, T16, MON-09 | E01, C03 |
| M5 · [T18](tasks/T18.md) | Add scoped event and error-log context (optional) | lab | T17 | E02 |
| M5 · [T19](tasks/T19.md) | Expand the diagnostic rules (optional) | offline | T14, T15 | C02, C03 |
| M5 · [MON-12](tasks/MON-12.md) | Deliver daily DBA checklists and review history | offline | T17, MON-08 | — |
| M5 · [MON-13](tasks/MON-13.md) | Manage incidents and deduplicate alerts | offline | T17, MON-11 | — |
| M6 · [T20](tasks/T20.md) | Build an isolated performance and correctness harness | lab | T17 | F01 |
| M6 · [T21](tasks/T21.md) | Run the DTA comparison and report uncertainty | lab | T20 | F02 |
| M7 · [T22](tasks/T22.md) | Evaluate optional local model reasoning (optional) | model | T17, T20 | G01 |
| M7 · [T23](tasks/T23.md) | Verify engine compatibility by capability (optional) | lab | T17 | G02 |
| M7 · [MON-06](tasks/MON-06.md) | Validate optional AG, role and physical-index sources (optional) | lab | T17, T11 | — |
| M8 · [T24](tasks/T24.md) | Prepare an observation-only release candidate | lab | T21, MON-12, MON-13 | H01 |
| M8 · [T25](tasks/T25.md) | Observe a separately authorized pilot | pilot | T24 | H01 |
