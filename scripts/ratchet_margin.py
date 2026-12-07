#!/usr/bin/env python3
"""ratchet_margin.py [--quality <file>] [--limits <file>]

Does:      The margin the quality ratchet hides: the test-to-production ratio is held to two places, so a tree at 0.885
           reads 0.89 against a floor of 0.89 and passes, and the same tree reads 0.88 after main moves a few lines
           under it (the red of ready/jhfix1119-3aca8b27). This reads the unrounded test and production lines the scanner
           reports (.github/quality.py, run here unless --quality names its JSON) and the floor in the ratchet's file,
           and prints a WARN, never a red, when the ratio is within 0.002 of the rounding line under that floor (under
           0.887 for a floor of 0.89), naming how many more test lines put the margin back.
Does not:  Fail the run, or judge a worse number: the ratchet (scripts/quality_ratchet.sh) is the one that is red. Write
           the ratchet's file or the scanner, which are the gate's.
Used by:   scripts/preflight.sh, beside the catch list's ratchet; RatchetMarginTests.
"""
import argparse
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
KEY = "test_to_prod_ratio_higher_is_better"
# Thousandths: the rounding line sits 5 under the floor and the margin holds 3 under it, 2 over the line.
MARGIN = 3


def scanner(path):
    if path:
        return json.loads(Path(path).read_text(encoding="utf-8"))
    run = subprocess.run([sys.executable, str(ROOT / ".github" / "quality.py"), str(ROOT)], capture_output=True, text=True, check=True, cwd=ROOT)
    return json.loads(run.stdout)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--quality")
    parser.add_argument("--limits", default=str(ROOT / ".github" / "quality-ratchet.json"))
    args = parser.parse_args()
    floor = json.loads(Path(args.limits).read_text(encoding="utf-8")).get(KEY)
    if floor is None:
        print(f"ratchet margin: no {KEY} in {args.limits}, nothing to hold")
        return 0
    try:
        tests = scanner(args.quality)["tests"]
    except (subprocess.CalledProcessError, ValueError, KeyError, OSError) as error:
        print(f"ratchet margin: UNKNOWN, the scanner's numbers could not be read ({error})")
        return 0
    test_loc, prod_loc = tests["test_loc"], max(tests["prod_loc"], 1)
    ratio = test_loc / prod_loc
    floor_milli = round(floor * 1000)
    if round(ratio, 2) < floor:
        print(f"ratchet margin: {ratio:.4f} is under the rounding line for a floor of {floor} (the ratchet is red)")
        return 0
    # Whole thousandths and whole lines, so no float decides a boundary: warn while 1000 * tests < prod * (floor - 0.003).
    short = prod_loc * (floor_milli - MARGIN) - 1000 * test_loc
    if short > 0:
        need = -(-short // 1000)
        print(f"ratchet margin: WARN test_to_prod is {ratio:.4f} against a floor of {floor}: it reads {round(ratio, 2)} today and "
              f"{(floor_milli - 5) / 1000:.3f} is the line where it reads {(floor_milli - 10) / 1000:.2f}. "
              f"{need} more test lines put it back at {(floor_milli - MARGIN) / 1000:.3f}, clear of main moving under the commit in the queue")
        return 0
    print(f"ratchet margin: ok, test_to_prod is {ratio:.4f} against a floor of {floor}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
