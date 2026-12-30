"""gate_cards.py backfill | append <version>. The gate's report card for every release (ADR: The factory page leads with
the gates): data/gate-cards.json, one row a release from 1.0.3.64, oldest first, each read from that release's own
test record (data/test-results.json as its commit holds it): the run, when it ran and how long, each check and suite
with its seconds and whether it was carried from an earlier release, the record's sha256, CodeRabbit's word, the
ratchet and coverage from data/quality-history.json, and whether GitHub answered for a signed proof of the record.

`backfill` writes the file from git history: a release is a version line of the changelog, and its record is the
commit that changed data/test-results.json to name it, never a commit subject (1.0.5.291's has no "TheYard"); a
release no record names (1.0.3.65) is kept with no checks and no suites. `append` is promote.sh's, after the record,
the quality history and CodeRabbit's row are written: this version's row from the record it just wrote, the commit of
the row before it (a release cannot name its own commit, so main's commit names it once it is the one below), coverage
for rows that had none, and the signed proof asked for again where the release's CI carries one and no answer came.
`attested` is true when GitHub answered, null while it has not, and false where the release's ci.yml makes no proof.
A read that fails leaves its field as it was, and nothing here stops a ship."""
import hashlib, json, os, re, subprocess, sys

ROOT = subprocess.run(["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True, check=True).stdout.strip()
OUT = os.path.join(ROOT, "data", "gate-cards.json")
RECORD = "data/test-results.json"
REPO = os.environ.get("GITHUB_REPOSITORY", "SteveStout/TheYard")
FIRST = "1.0.3.64"
ASKED = 20
ABOUT = ("The gate's report card for every release from 1.0.3.64, oldest first, one row a line: its commit (filled at "
         "the next release, since a release cannot name its own), its gate run, when the record was written and the "
         "gate's seconds, each check and suite with its seconds and the release it was carried from, the sha256 of its "
         "test record, CodeRabbit's word, the ratchet's numbers held and coverage after landing, and whether GitHub "
         "answered for a signed proof of the record (true), has not yet (null) or none was made (false). A release with "
         "no record of its own has no checks and no suites. Written by scripts/gate_cards.py at every promote "
         "(ADR: The factory page leads with the gates).")
VERSION_LINE = re.compile(r"^- \*\*(\d+\.\d+\.\d+\.\d+)\*\*", re.M)


def git(*args, binary=False):
    out = subprocess.run(["git", "-C", ROOT, *args], capture_output=True, check=True).stdout
    return out if binary else out.decode("utf-8")


def key(version):
    return tuple(int(part) for part in version.split("."))


def releases(changelog):
    """The changelog's versions from FIRST, oldest first."""
    return sorted({v for v in VERSION_LINE.findall(changelog) if key(v) >= key(FIRST)}, key=key)


def review_of(row):
    """CodeRabbit's word for a version and what it found, or None when the log holds no row for it."""
    if row is None:
        return None
    said = row.get("reviewed") or ""
    word = "reviewed" if said == "full" else "rate limited" if said.startswith("rate limited") else "not reviewed"
    found = row.get("findings") or {}
    return {"said": word, **{level: found.get(level, 0) for level in ("critical", "major", "minor", "trivial")}}


def worse(name, before, after):
    """Whether a number moved the wrong way from one reading to the next; a missing side is not (src/lib/qualityHeld.ts)."""
    if not isinstance(before, (int, float)) or not isinstance(after, (int, float)):
        return False
    return after < before if name.endswith("_higher_is_better") else after > before


def ratchet_of(row, before):
    """How many of the version's numbers held against the reading before it, the one meaning of held (ADR-130), or None
    before the ratchet: a version whose reading carries no limits."""
    if not row or not row.get("limits") or not row.get("numbers"):
        return None
    numbers = {name: value for name, value in row["numbers"].items() if isinstance(value, (int, float))}
    earlier = (before or {}).get("numbers") or {}
    return {"held": sum(1 for name, value in numbers.items() if not worse(name, earlier.get(name), value)), "of": len(numbers)}


def coverage_of(row):
    found = (row or {}).get("coverage")
    return {"lines": found["lines"], "branches": found["branches"]} if found else None


def card(version, commit, record, raw, review, quality, attested, before=None):
    """One release's row. record is None for a release with no record of its own."""
    if record is None:
        return {"version": version, "commit": commit, "runId": None, "ranAt": None, "gateSeconds": None, "checks": None,
                "suites": None, "recordSha256": None, "review": review_of(review), "ratchet": ratchet_of(quality, before),
                "coverage": coverage_of(quality), "attested": False}
    return {
        "version": version,
        "commit": commit,
        "runId": record.get("runId"),
        "ranAt": record.get("ranAt"),
        "gateSeconds": record.get("gateSeconds"),
        "checks": [{"name": c.get("name"), "passed": bool(c.get("passed")), "seconds": c.get("seconds")} for c in record.get("checks") or []],
        # carried only where the suite was carried, the release whose gate ran it.
        "suites": [{"id": s.get("id"), "passed": s.get("passed", 0), "failed": s.get("failed", 0), "seconds": s.get("seconds"),
                    **({"carried": s["carried"]} if s.get("carried") else {})} for s in record.get("suites") or []],
        "recordSha256": hashlib.sha256(raw).hexdigest(),
        "review": review_of(review),
        "ratchet": ratchet_of(quality, before),
        "coverage": coverage_of(quality),
        "attested": attested,
    }


def measured_before():
    """Each measured version's reading before it, in the history's order."""
    try:
        with open(os.path.join(ROOT, "data", "quality-history.json"), encoding="utf-8") as f:
            rows = [r for r in json.load(f).get("rows") or [] if r.get("source") == "quality.py" and r.get("version")]
    except (OSError, ValueError):
        return {}
    return {row["version"]: rows[at - 1] if at > 0 else None for at, row in enumerate(rows)}


def by_version(path, rows_key="rows"):
    try:
        with open(os.path.join(ROOT, path), encoding="utf-8") as f:
            rows = json.load(f).get(rows_key) or []
    except (OSError, ValueError):
        return {}
    found = {}
    for row in rows:
        if isinstance(row, dict) and row.get("version"):
            found[row["version"]] = row
    return found


def proof_made(commit):
    """Whether CI at <commit> makes a signed proof of the record: its ci.yml carries the attestation step."""
    try:
        return "actions/attest" in git("show", f"{commit}:.github/workflows/ci.yml")
    except subprocess.CalledProcessError:
        return False


def answered(sha256):
    """True when GitHub holds a signed proof for the record's sha256, None when it does not answer or holds none."""
    try:
        out = subprocess.run(["gh", "api", f"repos/{REPO}/attestations/sha256:{sha256}", "--jq", ".attestations | length"],
                             capture_output=True, text=True, timeout=30)
        return True if out.returncode == 0 and out.stdout.strip() not in ("", "0") else None
    except (OSError, subprocess.TimeoutExpired):
        return None


def save(rows):
    rows = sorted(rows, key=lambda row: key(row["version"]))
    body = ",\n".join(f"    {json.dumps(row, ensure_ascii=True)}" for row in rows)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(f'{{\n  "about": {json.dumps(ABOUT)},\n  "rows": [\n{body}\n  ]\n}}\n')


def records_in(*limit):
    """Every record git history holds, by the version it names: its commit, the record and its bytes."""
    records = {}
    for sha in git("log", "--reverse", "--format=%H", *limit, "--", RECORD).split():
        try:
            raw = git("show", f"{sha}:{RECORD}", binary=True)
            record = json.loads(raw)
        except (subprocess.CalledProcessError, ValueError):
            continue
        if record.get("version"):
            records[record["version"]] = (sha[:8], record, raw)
    return records


def backfill():
    reviews, quality, prior = by_version("data/coderabbit-findings.json"), by_version("data/quality-history.json"), measured_before()
    records = records_in()
    subjects = {}
    for line in git("log", "--first-parent", "--format=%H %s", "HEAD").splitlines():
        sha, subject = line.split(" ", 1)
        m = re.match(r"(?:TheYard )?(\d+\.\d+\.\d+\.\d+)\b", subject)
        if m:
            subjects.setdefault(m.group(1), sha[:8])
    rows = []
    for version in releases(git("show", "HEAD:docs/CHANGELOG.md")):
        if version in records:
            commit, record, raw = records[version]
            rows.append(card(version, commit, record, raw, reviews.get(version), quality.get(version), None if proof_made(commit) else False, prior.get(version)))
        else:
            rows.append(card(version, subjects.get(version), None, b"", reviews.get(version), quality.get(version), False, prior.get(version)))
    save(rows)
    print(f"gate cards: {len(rows)} releases, {sum(1 for r in rows if r['suites'] is not None)} with their own record")


def append(version):
    with open(OUT, encoding="utf-8") as f:
        rows = [row for row in json.load(f)["rows"] if row.get("version") != version]
    reviews, quality, prior = by_version("data/coderabbit-findings.json"), by_version("data/quality-history.json"), measured_before()
    # The row below names main's commit once main is that release.
    try:
        main = git("rev-parse", "origin/main").strip()
        on_main = releases_top(git("show", f"{main}:docs/CHANGELOG.md"))
        for row in rows:
            if row["version"] == on_main and not row.get("commit"):
                row["commit"] = main[:8]
    except subprocess.CalledProcessError:
        pass
    with open(os.path.join(ROOT, RECORD), "rb") as f:
        raw = f.read()
    record = json.loads(raw)
    if record.get("version") != version:
        raise SystemExit(f"the record names {record.get('version')}, not {version}")
    rows.append(card(version, None, record, raw, reviews.get(version), quality.get(version), None if proof_made("HEAD") else False, prior.get(version)))
    # A release that landed after the file was last written in this commit's history (another lane's, between this
    # commit and its promote) is read from its own record, so no release is ever left out.
    known = {row["version"] for row in rows}
    missing = [v for v in releases(git("show", "HEAD:docs/CHANGELOG.md")) if v not in known]
    if missing:
        records = records_in("-n", "200")
        for v in missing:
            if v in records:
                commit, found, bytes_ = records[v]
                rows.append(card(v, commit, found, bytes_, reviews.get(v), quality.get(v), None if proof_made(commit) else False, prior.get(v)))
    for row in rows:
        if row.get("coverage") is None:
            row["coverage"] = coverage_of(quality.get(row["version"]))
        if row.get("review") is None and row["version"] in reviews:
            row["review"] = review_of(reviews[row["version"]])
        if row.get("ratchet") is None and row["version"] in quality:
            row["ratchet"] = ratchet_of(quality[row["version"]], prior.get(row["version"]))
    for row in [r for r in rows if r.get("attested") is None and r.get("recordSha256") and r["version"] != version][-ASKED:]:
        row["attested"] = answered(row["recordSha256"])
    save(rows)
    print(f"gate cards: {version} written, {len(rows)} releases")


def releases_top(changelog):
    found = VERSION_LINE.search(changelog)
    return found.group(1) if found else None


if __name__ == "__main__":
    action = sys.argv[1] if len(sys.argv) > 1 else ""
    if action == "backfill":
        backfill()
    elif action == "append" and len(sys.argv) > 2:
        append(sys.argv[2])
    else:
        sys.exit(__doc__)
