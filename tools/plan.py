"""Read the task graph, print an assignment, or verify the offline handoff. Python 3.10+."""
import argparse
import csv
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / "reference"
LANES = ("offline", "store", "lab", "model", "pilot")


def require(value, message):
    if not value:
        raise ValueError(message)


def read_json(relative):
    return json.loads((ROOT / relative).read_text(encoding="utf-8"))


def read_graph():
    cards = read_json("tasks/index.json")
    state = read_json("progress.json")
    ids = [card["id"] for card in cards]
    require(len(ids) == len(set(ids)) and set(ids) == set(state), "Task IDs and progress must match.")
    seen, mapped = set(), set()
    with (REF / "planning/backlog.csv").open(encoding="utf-8", newline="") as f:
        legacy = {r["ID"] for r in csv.DictReader(f)}
    for card in cards:
        key = card["id"]
        require(bool(re.fullmatch(r"T\d{2,}", key)), "Malformed task ID.")
        require(card["lane"] in LANES, f"{key}: unknown lane")
        require(set(card["after"]) <= seen, f"{key}: invalid dependency, cycle or task order")
        seen.add(key)
        mapped.update(card["source"])
        body = (ROOT / "tasks" / f"{key}.md").read_text(encoding="utf-8")
        require(body.startswith(f"# {key} | {card['title']}"), f"{key}: wrong title")
        require("## Implement" in body and "## Verify" in body, f"{key}: incomplete assignment")
        s = state[key]
        require(s["state"] in ("pending", "active", "blocked", "done"), f"{key}: invalid state")
        require(isinstance(s["remaining"], str) and isinstance(s["evidence"], list), f"{key}: invalid record")
        require(all(isinstance(x, str) and x.strip() for x in s["evidence"]), f"{key}: empty evidence")
        if s["state"] in ("done", "active"):
            require(all(state[x]["state"] == "done" for x in card["after"]), f"{key}: unmet prerequisite")
        if s["state"] == "done":
            require(bool(s["evidence"]) and not s["remaining"].strip(), f"{key}: unresolved or missing evidence")
        if s["state"] == "blocked":
            require(bool(s["remaining"].strip()), f"{key}: explain the blocker")
    require(mapped == legacy, "The original backlog has unmapped or unknown IDs.")
    return cards, state


def ready(card, state):
    return (state[card["id"]]["state"] in ("pending", "active")
            and all(state[x]["state"] == "done" for x in card["after"]))


def show_card(card, state):
    key = card["id"]
    if not ready(card, state):
        waiting = [x for x in card["after"] if state[x]["state"] != "done"]
        print(f"PREVIEW ONLY. State {state[key]['state']}. Incomplete prerequisites {waiting}.")
    print("Read AGENTS.md and PLAN.md. Work on this ticket within the user's scope and current permissions.")
    print((ROOT / f"tasks/{key}.md").read_text(encoding="utf-8").rstrip())


def verify_inputs():
    # Compare all six runtime groups and four wait groups, including failed and aborted work.
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(REF / "prototype"))
    import advisor
    raw = advisor.example()
    summed = read_json("fixtures/interval_totals.json")
    expected = read_json("reference/fixtures/expected.json")
    require(raw["synthetic"] is True and summed["synthetic"] is True, "Synthetic inputs required")
    require(raw["window"] == summed["window"] and raw["db_epoch"] == summed["db_epoch"], "Scope mismatch")
    runtime, waits, query = advisor.rollup(raw)

    def key(row):
        return (summed["db_epoch"], row["plan_id"], row["interval_id"], row["execution_type"])

    pairs = {key(r): {field: r[field] for field in advisor.METRICS} for r in summed["runtime"]}
    require(len(pairs) == len(summed["runtime"]) and pairs == runtime, "Runtime grain or total mismatch")
    require(all(query[r["plan_id"]] == r["query_id"] for r in summed["runtime"]), "Plan mapping mismatch")
    require(all({"Buffer IO": 6, "Lock": 3}[r["category_name"]] == r["wait_category"] for r in summed["waits"]),
            "Wait category ID mismatch")
    categories = {key(r) + (r["category_name"],): r["wait_ms"] for r in summed["waits"]}
    require(len(categories) == len(summed["waits"]) and categories == waits, "Wait grain or total mismatch")
    require(advisor.analyze(raw) == expected, "Reference output changed")
    regular = [r for r in summed["runtime"] if r["execution_type"] == 0]
    total = advisor.totals(regular)
    q77 = advisor.totals(r for r in regular if r["query_id"] == 77)
    require(total == expected["all_regular"] and advisor.exposure(q77, total, True) == 81.5, "Q77 mismatch")
    print(f"Fixture parity OK. {len(runtime)} runtime and {len(waits)} wait groups. Q42 18.5 points, Q77 81.5.")


def run_check():
    for row in read_json("reference/sql/manifest.json"):
        sql = (REF / "sql" / row["file"]).read_text(encoding="utf-8")
        params = set(re.findall(r"@[a-z_]+", re.sub(r"--[^\n]*", "", sql)))
        require(params == set(row["parameters"]), f"Binding inventory mismatch for {row['file']}")
    sources = {s["key"] for s in read_json("reference/planning/references.json")}
    require(all(set(rule["sources"]) <= sources for rule in read_json("reference/planning/rules.json")),
            "Missing rule source.")
    verify_inputs()
    subprocess.run([sys.executable, "-B", "-m", "unittest", "discover", "-s", "reference/prototype"],
                   cwd=ROOT, check=True)
    print("Handoff checks passed. Application, SQL Server, models and benchmarks require separate tests.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parts = parser.add_subparsers(dest="action", required=True)
    parts.add_parser("check")
    parts.add_parser("status")
    nxt = parts.add_parser("next")
    nxt.add_argument("--lane", choices=LANES, default="offline")
    parts.add_parser("prompt").add_argument("id", type=str.upper)
    args = parser.parse_args()
    cards, state = read_graph()
    if args.action == "check":
        print(f"Verified {len(cards)} task records and their dependencies.", flush=True)
        run_check()
    elif args.action == "status":
        for c in cards:
            ident = c["id"]
            label = state[ident]["state"]
            if label == "pending":
                label = "ready" if ready(c, state) else "waiting"
            suffix = " (optional)" if c["optional"] else ""
            print(f"{c['milestone']} {ident} {label:8} {c['lane']:8} {c['title']}{suffix}")
    elif args.action == "next":
        candidates = [c for c in cards if c["lane"] == args.lane and ready(c, state)]
        if candidates:
            chosen = min(candidates, key=lambda c: (state[c["id"]]["state"] != "active", c["optional"]))
            show_card(chosen, state)
        else:
            print("No eligible task for this lane. Check status for dependencies and blockers.")
    else:
        chosen = next((c for c in cards if c["id"] == args.id), None)
        if not chosen:
            parser.error("Unknown ticket. See TASKS.md.")
        show_card(chosen, state)


if __name__ == "__main__":
    try:
        main()
    except (OSError, KeyError, ValueError, TypeError, subprocess.CalledProcessError) as error:
        sys.exit(f"Check failed: {error}")
