"""Read the task graph, print an assignment, or verify the offline handoff. Python 3.10+."""
import argparse
import csv
import hashlib
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / "reference"
LANES = ("offline", "store", "lab", "model", "pilot", "review")
ORIGINAL_IDS = {f"T{i:02}" for i in range(1, 26)}
MONITORING_IDS = {
    "MON-02", "MON-03", "MON-04", "MON-05", "MON-06", "MON-08",
    "MON-09", "MON-10A", "MON-11", "MON-12", "MON-13",
}
REVIEW_GATES = {"M1-P", "M1-P-R", "M2-R"}
# Pin new names instead of silently accepting an untracked task.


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
    require(set(ids) == ORIGINAL_IDS | MONITORING_IDS | REVIEW_GATES,
            "Unexpected or missing original, monitoring or review task.")
    seen, mapped = set(), set()
    with (REF / "planning/backlog.csv").open(encoding="utf-8", newline="") as f:
        legacy = {r["ID"] for r in csv.DictReader(f)}
    for card in cards:
        key = card["id"]
        require(bool(re.fullmatch(r"(?:T\d{2,}|MON-\d{2}(?:[A-Z])?|M[12]-(?:P(?:-R)?|R))", key)),
                "Malformed task ID.")
        require(card["lane"] in LANES, f"{key}: unknown lane")
        require(card["milestone"] in {f"M{i}" for i in range(1, 9)}, f"{key}: unknown milestone")
        require(isinstance(card["optional"], bool), f"{key}: optional must be boolean")
        require(isinstance(card["after"], list) and len(card["after"]) == len(set(card["after"])),
                f"{key}: duplicate/invalid prerequisites")
        require(set(card["after"]) <= seen, f"{key}: invalid dependency, cycle or task order")
        seen.add(key)
        mapped.update(card["source"])
        body = (ROOT / "tasks" / f"{key}.md").read_text(encoding="utf-8")
        require(body.startswith(f"# {key} | {card['title']}"), f"{key}: wrong title")
        require("## Implement" in body and "## Verify" in body, f"{key}: incomplete assignment")
        require("Prerequisite" in body.split("## Implement", 1)[0],
                f"{key}: card prerequisites not documented")
        for prerequisite in card["after"]:
            require(prerequisite in body.split("## Implement", 1)[0],
                    f"{key}: card does not name prerequisite {prerequisite}")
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
    require(all(not next(c for c in cards if c["id"] == key)["source"] for key in MONITORING_IDS | REVIEW_GATES),
            "New work cannot claim an original backlog ID.")
    for card in cards:
        if card["milestone"] == "M2" and card["id"] != "M2-R":
            require("M1-P-R" in ancestors(card["id"], cards), f"{card['id']}: missing plan review gate")
    require(state["M1-P-R"]["state"] != "done" or "owner approval" in " ".join(
        state["M1-P-R"]["evidence"]).lower(), "Plan review requires explicit owner approval evidence.")
    require("T09" in ancestors("M2-R", cards), "M2 review must require the live lab reconciliation.")
    verify_monitoring_inventory()
    return cards, state


def ancestors(key, cards):
    by_id = {card["id"]: card["after"] for card in cards}
    direct = set(by_id[key])
    return direct | set().union(*(ancestors(other, cards) for other in direct))


def verify_monitoring_inventory():
    files = sorted((ROOT / "reference-dba/original").iterdir())
    require(len(files) == 22 and len([p for p in files if p.suffix == ".sql"]) == 21
            and (ROOT / "reference-dba/original/README.txt") in files,
            "Original DBA checklist is incomplete.")
    lines = (ROOT / "reference-dba/SHA256SUMS").read_text(encoding="utf-8").splitlines()
    inventory = {}
    for line in lines:
        digest, filename = line.split("  ", 1)
        require(re.fullmatch(r"[0-9a-f]{64}", digest) and filename not in inventory
                and filename == Path(filename).name, "Invalid DBA hash inventory.")
        inventory[filename] = digest
    require(set(inventory) == {file.name for file in files}, "Untracked DBA original.")
    for file in files:
        require(hashlib.sha256(file.read_bytes()).hexdigest() == inventory[file.name],
                f"DBA original changed: {file.name}")
    traceability = (ROOT / "docs/monitoring/traceability.md").read_text(encoding="utf-8")
    audit = (ROOT / "docs/monitoring/script-audit.md").read_text(encoding="utf-8")
    for index in range(21):
        require(re.search(rf"(?m)^\| {index:02} \|", traceability)
                and re.search(rf"(?m)^\| {index:02} ", audit),
                f"DBA script {index:02} lacks audit/traceability.")
    for path in ("docs/monitoring/architecture.md", "docs/monitoring/security.md",
                 "docs/monitoring/collector-registry.md", "docs/monitoring/telemetry-contracts.md",
                 "docs/monitoring/health-and-correlation.md", "docs/monitoring/daily-checklists.md",
                 "docs/monitoring/testing-and-overhead.md", "docs/M2.md", "docs/M3.md",
                 "docs/M4.md", "docs/M5.md", "docs/M6.md", "docs/M7.md", "docs/M8.md",
                 "docs/reviews/M1_ACCEPTANCE_REVIEW.md"):
        require((ROOT / path).is_file(), f"Missing monitoring/M1 document: {path}")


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
    subprocess.run([sys.executable, "-B", "-m", "unittest", "discover", "-s", "tools", "-p", "test_plan.py"],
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
