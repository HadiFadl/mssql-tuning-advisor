"""Offline test oracle for the plan. Python 3.10+ standard library. No I/O to SQL or AI."""
from collections import defaultdict
from pathlib import Path
import json
import math

ROOT = Path(__file__).resolve().parents[1]
METRICS = ("calls", "cpu_ms", "duration_ms", "read_pages")


def delta(prev, curr, same_epoch=True):
    if not same_epoch or prev is None or curr is None or curr < prev:
        return None
    return curr - prev


def totals(rows):
    rows = list(rows)
    return {k: sum(r[k] for r in rows) for k in METRICS}


def rollup(batch):
    """One source generation per batch. Preserve fact keys and execution types separately."""
    runtime = defaultdict(lambda: {k: 0 for k in METRICS})
    waits = defaultdict(int)
    queries = {}
    epoch = batch["db_epoch"]

    def key(row):
        return epoch, row["plan_id"], row["interval_id"], row["execution_type"]

    for row in batch["runtime"]:
        k = key(row)
        query_id = row["query_id"]
        if query_id is None or queries.setdefault(k[1], query_id) != query_id:
            raise ValueError("Unresolved or reassigned plan")
        n = row["count_executions"]
        if type(n) is not int or n < 1:
            raise ValueError("Invalid count")
        r = runtime[k]
        r["calls"] += n
        for dest, src, scale in (("cpu_ms", "avg_cpu_time", 1000),
                                 ("duration_ms", "avg_duration", 1000),
                                 ("read_pages", "avg_logical_io_reads", 1)):
            v = row[src]
            if v is None or not math.isfinite(v) or v < 0:
                raise ValueError("Incomplete runtime metric")
            r[dest] += n * v / scale
    for row in batch["waits"]:
        waits[key(row) + (row["category"],)] += row["total_query_wait_time_ms"]
    return dict(runtime), dict(waits), queries


def exposure(q, overall, complete):
    fields = ("cpu_ms", "read_pages", "duration_ms")
    if not complete or any(overall[k] <= 0 for k in fields):
        return None
    return round(100 * sum(w * q[k] / overall[k] for k, w in zip(fields, (.5, .3, .2))), 6)


def regression(before, after):
    """Pilot REG-01 screen. Caller must supply matched windows, contexts and classes."""
    if min(before["calls"], after["calls"]) < 30:
        return None
    b = before["duration_ms"] / before["calls"]
    a = after["duration_ms"] / after["calls"]
    if b <= 0:
        return None
    return a >= 1.5 * b and (a - b) * after["calls"] >= 30000


def decide(c, repeats, complete):
    """Only the synthetic one-equality, one-range, no-mixed-order use case on page 14."""
    if c["blocking_evidence"]:
        return "investigate_blocking"
    if repeats < 2 or not complete or not c["access_cost_confirmed"]:
        return "collect_more_evidence"
    if not all(c[k] for k in ("bound", "catalog_complete", "schema_current", "eligible_rowstore")):
        return "manual_review"
    if not (c["residual_year"] and c["utc_datetime2"] and c["validated_year_domain"]):
        return "manual_review"
    pair = [c["equality_column"], c["range_column"]]
    # The fixture has a fixed equality key and a single requested order dimension.
    # The clustered key is leaf coverage, not an extra seek key in this check.
    for ix in c["indexes"]:
        if (ix["enabled"] and not ix["filtered"] and not ix["hypothetical"]
                and ix["keys"][:2] == pair):
            covered = set(ix["keys"] + ix["includes"] + c["clustered_key"])
            if set(c["projection"]) <= covered:
                return "test_rewrite_suppress_covered_index"
    return "compare_rewrite_and_index_in_lab"


def analyze(batch):
    if batch.get("synthetic") is not True:
        raise ValueError("Synthetic, pre-bound examples only")
    runtime, waits, qids = rollup(batch)
    regular = {k: v for k, v in runtime.items() if k[3] == 0}
    c = batch["case"]
    target = c["query_id"]
    filtered = {k: v for k, v in regular.items() if qids[k[1]] == target}
    r = totals(filtered.values())
    overall = totals(regular.values())
    intervals = {k[2] for k in filtered}
    w = defaultdict(int)
    for k, ms in waits.items():
        if k[:4] in filtered:
            w[k[4]] += ms
    ok = batch["window"]["complete"]
    action = decide(c, len(intervals), ok)
    return {"synthetic": True, "query_id": target, "db_epoch": batch["db_epoch"],
            "regular": r, "all_regular": overall, "wait_ms": dict(w) or None,
            "mean_duration_ms": r["duration_ms"] / r["calls"] if r["calls"] else None,
            "priority_points": exposure(r, overall, ok) if r["calls"] else None,
            "action": action, "measured_savings": None}


def example():
    return json.loads((ROOT / "fixtures/orders.json").read_text(encoding="utf8"))


if __name__ == "__main__":
    print(json.dumps(analyze(example()), indent=2))
