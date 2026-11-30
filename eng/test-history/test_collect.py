import contextlib
import io
import json
import tempfile
import unittest
from pathlib import Path

import collect

TRX = """<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>
<UnitTestResult testName="A.Passes" outcome="Passed" duration="00:00:01.5000000" />
<UnitTestResult testName="A.Fails" outcome="Failed" duration="00:00:00.0420000" />
<UnitTestResult testName="A.Skipped" outcome="NotExecuted" duration="00:00:00" />
</Results></TestRun>"""


class CollectTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.addCleanup(self.dir.cleanup)
        nested = Path(self.dir.name) / "sub"
        nested.mkdir()
        (nested / "a.trx").write_text(TRX, encoding="utf-8")

    def collect(self):
        return collect.collect(Path(self.dir.name), "2026-01-02T03:04:05Z", "abc123", "main", "linux")

    def test_each_result_becomes_one_record_with_metadata(self):
        records = self.collect()
        self.assertEqual(3, len(records))
        self.assertEqual(
            {"date": "2026-01-02T03:04:05Z", "sha": "abc123", "ref": "main", "os": "linux",
             "test": "A.Passes", "outcome": "passed", "duration_ms": 1500},
            records[0])

    def test_outcomes_are_normalized(self):
        outcomes = {r["test"]: r["outcome"] for r in self.collect()}
        self.assertEqual({"A.Passes": "passed", "A.Fails": "failed", "A.Skipped": "skipped"}, outcomes)

    def test_duration_is_rounded_to_milliseconds(self):
        durations = {r["test"]: r["duration_ms"] for r in self.collect()}
        self.assertEqual(42, durations["A.Fails"])

    def test_empty_directory_gives_no_records(self):
        with tempfile.TemporaryDirectory() as empty:
            self.assertEqual([], collect.collect(Path(empty), "d", "s", "r", "o"))

    def test_main_prints_json_lines(self):
        buffer = io.StringIO()
        with contextlib.redirect_stdout(buffer):
            collect.main(["--results", self.dir.name, "--sha", "abc", "--ref", "main", "--os", "linux", "--date", "d"])
        lines = buffer.getvalue().splitlines()
        self.assertEqual(3, len(lines))
        self.assertEqual("abc", json.loads(lines[0])["sha"])


if __name__ == "__main__":
    unittest.main()
