import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path
from xml.etree import ElementTree

OUTCOMES = {"passed": "passed", "failed": "failed", "notexecuted": "skipped", "skipped": "skipped"}


def local_name(tag):
    return tag.rsplit("}", 1)[-1]


def duration_ms(text):
    hours, minutes, seconds = (text or "0:0:0").split(":")
    return round((int(hours) * 3600 + int(minutes) * 60 + float(seconds)) * 1000)


def read_trx(path):
    for element in ElementTree.parse(path).iter():
        if local_name(element.tag) == "UnitTestResult":
            outcome = element.get("outcome", "").lower()
            yield element.get("testName"), OUTCOMES.get(outcome, outcome), duration_ms(element.get("duration"))


def collect(results_dir, date, sha, ref, os_name):
    return [
        {"date": date, "sha": sha, "ref": ref, "os": os_name, "test": test, "outcome": outcome, "duration_ms": duration}
        for path in sorted(Path(results_dir).rglob("*.trx"))
        for test, outcome, duration in read_trx(path)
    ]


def main(argv):
    parser = argparse.ArgumentParser(description="Convert TRX files into test-history JSON lines.")
    parser.add_argument("--results", required=True)
    parser.add_argument("--sha", required=True)
    parser.add_argument("--ref", required=True)
    parser.add_argument("--os", required=True)
    parser.add_argument("--date", default=datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"))
    args = parser.parse_args(argv)
    for record in collect(args.results, args.date, args.sha, args.ref, args.os):
        print(json.dumps(record, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
