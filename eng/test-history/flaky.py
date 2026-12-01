import argparse
import json
import sys
from collections import defaultdict
from dataclasses import dataclass


@dataclass(frozen=True)
class Flaky:
    test: str
    os: str
    ref: str
    reason: str
    failures: int
    passes: int
    last_failure: str


def load(path):
    records = []
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            try:
                record = json.loads(line)
            except json.JSONDecodeError:
                continue
            if isinstance(record, dict) and record.get("outcome") in ("passed", "failed"):
                records.append(record)
    return records


def transitions(outcomes):
    return sum(1 for before, after in zip(outcomes, outcomes[1:]) if before != after)


def find_flaky(records, last=None):
    by_test = defaultdict(list)
    for record in records:
        if record.get("outcome") in ("passed", "failed"):
            by_test[(record["test"], record["os"], record["ref"])].append(record)

    found = []
    for (test, os_name, ref), items in by_test.items():
        items.sort(key=lambda r: r["date"])
        runs = defaultdict(list)
        for item in items:
            runs[(item["date"], item["sha"])].append(item["outcome"])
        run_keys = sorted(runs)
        if last:
            run_keys = run_keys[-last:]
        window = [item for item in items if (item["date"], item["sha"]) in run_keys]

        by_sha = defaultdict(set)
        for item in window:
            by_sha[item["sha"]].add(item["outcome"])
        same_sha = any(len(outcomes) == 2 for outcomes in by_sha.values())
        run_outcomes = ["failed" if "failed" in runs[key] else "passed" for key in run_keys]
        reason = "same sha" if same_sha else "alternates" if transitions(run_outcomes) >= 2 else None
        if reason:
            failures = [item for item in window if item["outcome"] == "failed"]
            found.append(Flaky(test, os_name, ref, reason, len(failures), len(window) - len(failures), failures[-1]["date"]))
    return sorted(found, key=lambda f: (f.last_failure, f.test), reverse=True)


def main(argv):
    parser = argparse.ArgumentParser(description="List flaky tests from a test-history JSON lines file.")
    parser.add_argument("history")
    parser.add_argument("--last", type=int, default=None, help="only consider the newest N runs per test")
    args = parser.parse_args(argv)
    found = find_flaky(load(args.history), args.last)
    if not found:
        print("No flaky tests found.")
        return 0
    for item in found:
        print(f"{item.test} | {item.os} | {item.ref} | {item.reason} | failed {item.failures}x, passed {item.passes}x | last failure {item.last_failure}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
