#!/usr/bin/env python3
# check_comments.py
#
# Does:      Fails when a comment gives a lane name as its reason. Steve's rule (9/30): a comment stands on its own in
#            plain words. "nightfix1127 R8: once a day" tells a reader nothing until they find that lane's notes;
#            "once a day, so the proposals are ranked without anyone asking" tells them why. A lane name is a word that
#            ends in a month and a day (nightfix1127, AUDIT1124, selfheal1120-v3). A file or path (a record a reader can
#            open), an ADR number, a version and a date (11/27) all pass, and so does a line carrying the marker
#            lane-name-ok, for a comment that is about lane names themselves (a parser's example).
# Reads:     The C# comments (// and ///) of every .cs file, the # comments and docstrings of every .py file, and the
#            # comments of every .sh file, under functions/, server/ and scripts/box-agent by default; the paths given
#            on the command line instead. Text a program writes at run time is data, not a comment, and is not read.
# Used by:   scripts/preflight.sh (the comments check), before every push. The same check runs on the box's own
#            scripts on J: (J:\tools\check_comments.py).
#
#   python3 scripts/check_comments.py [PATH ...]     exit 0 when clean, 1 with one line per hit (file:line: comment)
import ast
import io
import re
import sys
import tokenize
from pathlib import Path

DEFAULT = ["functions", "server", "scripts/box-agent"]
SKIP_PARTS = {"bin", "obj", "node_modules", ".git", "TestResults"}
ALLOW = "lane-name-ok"
# A word ending in a month (01 to 12) and a day (01 to 31), with an optional short tail (-v3, b, -s1): the shape every
# lane name on this system has had since August.
LANE = re.compile(r"(?<![\w.\\/-])([A-Za-z][A-Za-z-]*?(?:0[1-9]|1[0-2])(?:0[1-9]|[12]\d|3[01]))(?:-?[a-z0-9]{1,6})?(?![\w\\/])")
# A file or a path names a record a reader can open; it is taken out before the check.
PATH = re.compile(r"\S*[\\/]\S*|\S+\.(?:md|py|txt|json|cs|sh|yml|yaml|log|tsv|csv|sql|ts|tsx|mjs)\b")
# An XML doc tag (<summary>, </param>, <see cref="X"/>) is markup, not a path; it is taken out first.
TAG = re.compile(r"</?[A-Za-z][^<>]*/?>")
CS_COMMENT = re.compile(r"(?<![:\"'\w])//+(.*)$")
SH_COMMENT = re.compile(r"(?:^|\s)#(?!!)(.*)$")


def hits(text):
    """The lane names one comment line gives, after its paths are taken out; none on a lane-name-ok line."""
    if ALLOW in text:
        return []
    return [m.group(1) for m in LANE.finditer(PATH.sub(" ", TAG.sub(" ", text)))]


def python_comments(source):
    """(line, text) for every # comment and every docstring in one Python source."""
    out = []
    try:
        for tok in tokenize.generate_tokens(io.StringIO(source).readline):
            if tok.type == tokenize.COMMENT:
                out.append((tok.start[0], tok.string))
    except (tokenize.TokenError, IndentationError, SyntaxError):
        pass
    try:
        tree = ast.parse(source)
    except SyntaxError:
        return out
    for node in [tree] + [n for n in ast.walk(tree) if isinstance(n, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef))]:
        body = getattr(node, "body", [])
        if body and isinstance(body[0], ast.Expr) and isinstance(getattr(body[0], "value", None), ast.Constant) and isinstance(body[0].value.value, str):
            out += [(body[0].lineno + i, line) for i, line in enumerate(body[0].value.value.splitlines())]
    return out


def line_comments(source, pattern):
    """(line, text) for the comment part of each line that has one."""
    out = []
    for number, line in enumerate(source.splitlines(), 1):
        found = pattern.search(line)
        if found:
            out.append((number, found.group(1)))
    return out


def comments(path, source):
    """The comments of one file, by its kind."""
    if path.suffix == ".py":
        return python_comments(source)
    if path.suffix == ".cs":
        return line_comments(source, CS_COMMENT)
    if path.suffix == ".sh":
        return line_comments(source, SH_COMMENT)
    return []


def files(targets):
    """Every .cs, .py and .sh file under the targets, build output and dependencies left out."""
    for target in map(Path, targets):
        found = [target] if target.is_file() else sorted(p for p in target.rglob("*") if p.is_file()) if target.is_dir() else []
        for path in found:
            if path.suffix in (".cs", ".py", ".sh") and not SKIP_PARTS.intersection(path.parts):
                yield path


def check(targets):
    """Every hit as 'file:line: comment'."""
    out = []
    for path in files(targets):
        source = path.read_text(encoding="utf-8", errors="replace")
        out += [f"{path}:{line}: {text.strip()[:160]}" for line, text in comments(path, source) if hits(text)]
    return out


def main(argv=None):
    args = sys.argv[1:] if argv is None else argv
    found = check(args or DEFAULT)
    for line in found:
        print(line)
    if found:
        print(f"{len(found)} comments give a lane name as their reason: say the reason in plain words (or mark a comment about lane names {ALLOW})")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main())
