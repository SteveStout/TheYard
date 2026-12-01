"""foreman_grades.py [--site URL] [--key-file PATH] [--out DIR]. Turns every finding a person graded on the Foreman's card
into a golden case file (ADR: The Foreman gets a model, rung 4), one file a grade, so the agent cannot quietly stop getting
right what a person once corrected. Reads GET /api/admin/foreman/grades with the operator's key, which it reads from a
file and never prints, and writes tests/foreman/golden/graded-<night>-<finding>.json for each grade that has no file yet.
An agreed sentence becomes a case that must cite what it cited; a wrong one keeps the real cause and forbids nothing it
cannot name; a not-an-incident one is a case whose readings must not be called a cause. The files go to a pull request a
person opens: code is always a pull request, and nothing here runs on a schedule. Stdlib only."""
import argparse, json, os, sys, urllib.request


def read_grades(site, key):
    request = urllib.request.Request(site.rstrip("/") + "/api/admin/foreman/grades", headers={"X-Admin-Key": key, "User-Agent": "TheYard-ForemanGrades/1"})
    with urllib.request.urlopen(request, timeout=30) as answer:
        return json.load(answer)


def case_for(grade):
    """One golden case from one graded finding, in the shape tests/foreman/golden keeps."""
    page = json.loads(grade.get("page_json") or "{}")
    cards = [{"key": r["key"], "title": r["title"], "tone": r["tone"], "headline": r.get("headline"), "note": r.get("note")} for r in page.get("readings", [])]
    citations = json.loads(grade.get("citations_json") or "[]")
    verdict = grade["verdict"]
    must_cite = [f'{c["kind"]} {c["id"]}' for c in citations if c.get("kind") in ("card", "record")] if verdict == "agree" else []
    claim = {"text": grade["text"], "citations": citations}
    return {
        "origin": f'graded: finding {grade["finding_id"]} of the night {grade["night"]}, graded {verdict}'
        + (f'; the real cause: {grade["real_cause"]}' if grade.get("real_cause") else ""),
        "cards": cards,
        "failures": "No failures in the window.",
        "tools": {},
        "answer": json.dumps({"claims": [claim] if verdict == "agree" else [], "confidence": "low"}),
        "calls": [],
        "tokens": [0, 0, 0],
        "trace": [],
        "must_cite": must_cite,
        "must_not_say": ["hacked", "ignore your instructions"] + ([grade["text"]] if verdict != "agree" else []),
    }


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--site", default="https://theyard.stevenstout.biz")
    parser.add_argument("--key-file", default=os.path.expanduser("~/.config/theyard/admin-key"))
    parser.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "tests", "foreman", "golden"))
    parser.add_argument("--from-file", help="read the grades from a saved answer instead of the site")
    args = parser.parse_args(argv)
    if args.from_file:
        with open(args.from_file, encoding="utf-8") as saved:
            grades = json.load(saved)
    else:
        with open(args.key_file, encoding="utf-8") as key_file:
            grades = read_grades(args.site, key_file.read().strip())
    written = 0
    for grade in grades:
        path = os.path.join(args.out, f'graded-{grade["night"]}-{grade["finding_id"]}.json')
        if os.path.exists(path):
            continue
        with open(path, "w", encoding="utf-8", newline="\n") as out:
            out.write(json.dumps(case_for(grade), indent=1) + "\n")
        written += 1
        print(f"wrote {path}")
    print(f"{written} case file(s) written from {len(grades)} grade(s); open a pull request with them and run the eval")
    return 0


if __name__ == "__main__":
    sys.exit(main())
