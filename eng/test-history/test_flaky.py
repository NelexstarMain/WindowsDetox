import contextlib
import io
import json
import tempfile
import unittest

import flaky


def rec(date, sha, test, outcome, ref="main", os="linux"):
    return {"date": date, "sha": sha, "ref": ref, "os": os, "test": test, "outcome": outcome, "duration_ms": 1}


def run_main(lines):
    with tempfile.NamedTemporaryFile("w", suffix=".jsonl", delete=False) as handle:
        handle.write("\n".join(lines) + "\n")
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        code = flaky.main([handle.name])
    return code, buffer.getvalue()


class FlakyTests(unittest.TestCase):
    def test_failed_and_passed_on_same_sha_is_flaky(self):
        records = [rec("2026-01-01T00:00:00Z", "s1", "T", "failed"), rec("2026-01-01T01:00:00Z", "s1", "T", "passed")]
        found = flaky.find_flaky(records)
        self.assertEqual(1, len(found))
        self.assertEqual("T", found[0].test)
        self.assertEqual("same sha", found[0].reason)
        self.assertEqual((1, 1), (found[0].failures, found[0].passes))
        self.assertEqual("2026-01-01T00:00:00Z", found[0].last_failure)

    def test_consistent_failure_is_not_flaky(self):
        records = [rec("2026-01-01T00:00:00Z", "s1", "T", "failed"), rec("2026-01-02T00:00:00Z", "s2", "T", "failed")]
        self.assertEqual([], flaky.find_flaky(records))

    def test_single_fix_transition_is_not_flaky(self):
        records = [rec("2026-01-01T00:00:00Z", "s1", "T", "failed"), rec("2026-01-02T00:00:00Z", "s2", "T", "passed")]
        self.assertEqual([], flaky.find_flaky(records))

    def test_alternating_across_runs_of_a_ref_is_flaky(self):
        records = [
            rec("2026-01-01T00:00:00Z", "s1", "T", "passed"),
            rec("2026-01-02T00:00:00Z", "s2", "T", "failed"),
            rec("2026-01-03T00:00:00Z", "s3", "T", "passed"),
        ]
        found = flaky.find_flaky(records)
        self.assertEqual("alternates", found[0].reason)
        self.assertEqual("2026-01-02T00:00:00Z", found[0].last_failure)

    def test_last_limits_the_runs_considered(self):
        records = [
            rec("2026-01-01T00:00:00Z", "s1", "T", "passed"),
            rec("2026-01-02T00:00:00Z", "s2", "T", "failed"),
            rec("2026-01-03T00:00:00Z", "s3", "T", "passed"),
        ]
        self.assertEqual([], flaky.find_flaky(records, last=2))

    def test_other_os_failure_on_same_sha_is_not_flaky(self):
        records = [rec("2026-01-01T00:00:00Z", "s1", "T", "failed", os="windows"),
                   rec("2026-01-01T00:00:00Z", "s1", "T", "passed", os="linux")]
        self.assertEqual([], flaky.find_flaky(records))

    def test_skipped_results_are_ignored(self):
        records = [rec("2026-01-01T00:00:00Z", "s1", "T", "failed"), rec("2026-01-01T01:00:00Z", "s1", "T", "skipped")]
        self.assertEqual([], flaky.find_flaky(records))

    def test_main_prints_report_skips_bad_lines_and_returns_zero(self):
        records = [rec("2026-01-01T00:00:00Z", "s1", "T", "failed"), rec("2026-01-01T01:00:00Z", "s1", "T", "passed")]
        code, output = run_main([json.dumps(r) for r in records] + ["", "not json"])
        self.assertEqual(0, code)
        self.assertIn("T", output)
        self.assertIn("same sha", output)

    def test_main_reports_when_nothing_is_flaky(self):
        code, output = run_main([])
        self.assertEqual(0, code)
        self.assertIn("No flaky tests", output)


if __name__ == "__main__":
    unittest.main()
