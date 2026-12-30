# SQL Server Tuning Advisor

**Project status — planning complete, application implementation pending.** The original research, Python example and SQL drafts are included. No past chat, provider account, SQL credentials or source download is needed to read this project or run its reference checks.

## Open in Codex or another coding agent

Extract the ZIP and open the folder containing this README as your project root. If your agent operates on a remote repository, import the folder contents into a private repository you control, with AGENTS.md at its root. Do not upload SQL Server credentials or telemetry. Other agents can read AGENTS.md and PLAN.md explicitly.

Start with this prompt.

> Read AGENTS.md and PLAN.md. Implement milestone M1, tasks T01–T05, in dependency order. Run the reference check first. Build and test the .NET and React application against the synthetic fixture without a database, model or credentials. Demonstrate Q42 in the browser, test the missing-data and alternative-index cases, and record actual evidence in progress.json. Stop at the M1 demo and report any checks you could not run.

For a smaller first change, use only T01 and its card in tasks/. A fresh chat can resume using the commands below.

## Planning commands

From this directory, with Python 3.10 or newer, run the following commands. The commands do not call a model or open a database connection.

```sh
python tools/plan.py check
python tools/plan.py status
python tools/plan.py next
python tools/plan.py prompt T01
```

On Windows use `py -3` if necessary. For the next lab task, use `python tools/plan.py next --lane lab`. The helper prints the ticket. It cannot run a lab or change completion state.

## Navigation

- [Build plan](PLAN.md) gives the architecture, order of work, reviews and release boundaries.
- [Task index](TASKS.md) links 25 individual work orders to the 19 earlier engineering tickets.
- [Agent instructions](AGENTS.md) preserve project rules between sessions.
- [Progress](progress.json) and [handoff prompts](docs/PROMPTS.md) support passing work between agents.
- [First milestone](docs/M1.md) defines the API, reference calculations and executable acceptance cases.
- [Reference kit](reference/README.md) holds the original design, contracts, sample data, SQL, studies, benchmark protocol and Python tests.

The development stack is .NET 10, React with TypeScript, PostgreSQL and a separate SQL Server collector. The Python tooling is for the handoff and reference checks. M1 uses synthetic data. M2 introduces the first real SQL Server lab validation.

For the current offline scaffold, locked restore, tests and local API/worker startup commands, see the [local development guide](docs/DEVELOPMENT.md).
