#!/usr/bin/env python3
# test_check_comments.py
#
# Does:      Holds scripts/check_comments.py to its rule on files born and thrown away with the run: a comment that gives
#            a lane name as its reason fails in C#, Python and shell, and a path, a date, an ADR number, a version, a
#            lane-name-ok line and text a program writes at run time all pass.
# Used by:   scripts/preflight.sh (the comments check), before the checker itself runs over the tree.
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import check_comments  # noqa: E402


class CheckComments(unittest.TestCase):
    def found(self, name, text):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / name
            path.write_text(text, encoding="utf-8")
            return check_comments.check([tmp])

    def test_a_lane_name_as_the_reason_fails_in_each_kind_of_file(self):
        self.assertEqual(1, len(self.found("a.cs", "// nightfix1127 R8: once a day\nint x = 1;\n")))
        self.assertEqual(1, len(self.found("b.cs", "/// <summary>The gate (selfheal1120-v3).</summary>\n")))
        self.assertEqual(1, len(self.found("c.py", "def f():\n    \"\"\"AUDIT1124 follow-ups 2: never a heal.\"\"\"\n    return 1\n")))
        self.assertEqual(1, len(self.found("d.py", "x = 1  # holdfix1127: the lift\n")))
        self.assertEqual(1, len(self.found("e.sh", "echo hi  # autofix1116 fix 8\n")))

    def test_records_dates_versions_marked_lines_and_run_time_text_pass(self):
        clean = ("// J:\\mentor\\nightfix1127\\DONE.md and DONE-POUNCE1111.md name the records\n"
                 "// read 11/27, landed as 1.0.5.173 (ADR-137)\n"
                 "// reply1112-0400 -> reply-0400 (lane-name-ok: the parser's example)\n"
                 "var url = \"https://example.com//path\";\n"
                 "string why = \"nightfix1127 R1\";\n")
        self.assertEqual([], self.found("f.cs", clean))
        self.assertEqual([], self.found("g.py", "WHY = 'selfheal1120 version 1'\n# read 11/20 (ADR-135)\n"))

    def test_build_output_is_not_read(self):
        with tempfile.TemporaryDirectory() as tmp:
            (Path(tmp) / "obj").mkdir()
            (Path(tmp) / "obj" / "x.cs").write_text("// nightfix1127 R8\n", encoding="utf-8")
            self.assertEqual([], check_comments.check([tmp]))


if __name__ == "__main__":
    unittest.main()
