# Implementation tickets

Read [the project instructions](AGENTS.md) before each task. The code cards are the working breakdown of the [earlier 19-ticket backlog](reference/planning/backlog.csv). Dates are deliberately open. The lane names identify what is needed to finish each task. Optional work can stay disabled.

| Task | Deliverable | Lane | Requires | Original |
|---|---|---|---|---|
| M1 · [T01](tasks/T01.md) | Create the .NET workspace | offline | None | A01 |
| M1 · [T02](tasks/T02.md) | Port the workload mathematics | offline | T01 | A01, A04 |
| M1 · [T03](tasks/T03.md) | Build the first evidence-backed recommendation | offline | T02 | C02, D01 |
| M1 · [T04](tasks/T04.md) | Expose a fixture-only review API | offline | T03 | A04, D02 |
| M1 · [T05](tasks/T05.md) | Demonstrate Q42 in a browser | offline | T04 | A04, D02 |
| M2 · [T06](tasks/T06.md) | Prepare an isolated SQL Server lab | lab | None | A02 |
| M2 · [T07](tasks/T07.md) | Implement the worker connection boundary | offline | T01 | A03 |
| M2 · [T08](tasks/T08.md) | Collect complete runtime and wait intervals | offline | T02, T07 | A04 |
| M2 · [T09](tasks/T09.md) | Reconcile the first live lab report | lab | T05, T06, T08 | A03, A04 |
| M3 · [T10](tasks/T10.md) | Persist facts with replay-safe transactions | store | T08 | B01 |
| M3 · [T11](tasks/T11.md) | Capture index definitions, hints and counter history | offline | T08 | B02 |
| M3 · [T12](tasks/T12.md) | Schedule collection and measure its cost | lab | T09, T10, T11 | B01, B02, B03 |
| M4 · [T13](tasks/T13.md) | Bind T-SQL and extract safe Showplan features | offline | T11 | C01 |
| M4 · [T14](tasks/T14.md) | Diagnose regression, blocking and query shape | offline | T03, T13 | C02, C03 |
| M4 · [T15](tasks/T15.md) | Compare and consolidate index alternatives | offline | T03, T13 | D01 |
| M4 · [T16](tasks/T16.md) | Deliver the query and index review queue | offline | T05, T14, T15 | C03, D02 |
| M5 · [T17](tasks/T17.md) | Secure reviews and release the internal MVP | lab | T12, T16 | E01, C03 |
| M5 · [T18](tasks/T18.md) | Add scoped event and error-log context (optional) | lab | T17 | E02 |
| M5 · [T19](tasks/T19.md) | Expand the diagnostic rules (optional) | offline | T14, T15 | C02, C03 |
| M6 · [T20](tasks/T20.md) | Build an isolated performance and correctness harness | lab | T17 | F01 |
| M6 · [T21](tasks/T21.md) | Run the DTA comparison and report uncertainty | lab | T20 | F02 |
| M7 · [T22](tasks/T22.md) | Evaluate optional local model reasoning (optional) | model | T17, T20 | G01 |
| M7 · [T23](tasks/T23.md) | Verify engine compatibility by capability (optional) | lab | T17 | G02 |
| M8 · [T24](tasks/T24.md) | Prepare an observation-only release candidate | lab | T17, T21 | H01 |
| M8 · [T25](tasks/T25.md) | Observe a separately authorized pilot | pilot | T24 | H01 |
