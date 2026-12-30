#!/usr/bin/env bash
# landing_check.sh
#
# Does:      The landing check (ADR-098, the addendum of 1.0.5.233): on the commit promote.sh has just folded the run's
#            results into, runs the tests that read a folded file, in three parts: the em dash scan, the xUnit classes
#            listed in the-readers on the gate's SQLite cut ("Store!=cosmos"), and all of Vitest. The whole check is
#            bounded at LANDING_CHECK_SECONDS (five minutes), and a timeout is a red that names its part. A red part
#            runs once more before it counts: red twice is red; red then green is green, with a warning naming the
#            test and both results. Prints each part's seconds, and ends with one line a person and a test can read:
#            "the landing check: green in <n> s", or "the landing check: red: <test>: <first failing line>".
# Does not:  Run the browser specs, the type check, the bundles, the deploy image or the byte budget (the gate ran
#            them before the fold; CI on main and the after-roll run them after the roll), see a reader that reaches a
#            folded file only through the host and is not listed, or change a tracked file: each part's own output
#            goes to a folder outside the tree, and promote.sh refuses a tree this leaves changed.
# Used by:   scripts/promote.sh, the-landing-check region, in the gate's promote job and by hand. LandingCheckListTests
#            reads the two lists below against promote.sh's folded files and the test tree.
set -uo pipefail
cd "$(git rev-parse --show-toplevel)"

# #region the-readers
# The xUnit classes that read a folded file, one a line: a test whose verdict a folded file's bytes can change, by
# opening it, by walking the tree for its kind, or by drawing a page the host builds from it.
readers=(
  # Direct: it opens the real file.
  AppServiceTemplateTests # README.md, the plan's size it names
  CodeRabbitRuleTests # coderabbit-findings.json
  DocsColdReadTests # test-results.json, copied, and the marks it counts from it
  DocsSayWhatRunsTests # README.md
  FactoryLedgerTests # coderabbit-findings.json, test-results.json, gate-reds.json, through FactoryLedgerFile
  FactoryReleasesTests # gate-cards.json, gate-reds.json, coderabbit-findings.json, quality-history.json, through the releases route
  GateCardsTests # gate-cards.json
  GateRedsTests # gate-reds.json
  PublicFaceTests # test-results.json, README.md, BUILT-WITH-AI.md, og.svg, og.png
  PublicSurfaceTests # README.md
  QualityHistoryTests # quality-history.json
  QualityLedeTests # test-results.json, quality-history.json
  QualityPageTilesTests # quality-history.json, coderabbit-findings.json, through the Quality page
  ReadmeResultsTests # test-results.json, README.md
  RecordLinksTests # README.md, its links
  ReviewShortPathTests # quality-history.json, copied
  TestResultsTests # test-results.json
  TestSummaryTests # test-results.json
  # Walkers: it reads every file of a kind that covers .md, .json and .svg.
  HouseVoiceTests # every .md, .json and .svg
  LibraryDocsTests # every .md, .json and .svg
  # Through the host: a page or document the host builds from a folded file (QualityCounts, ChangelogQuality and the
  # Quality page's readouts read test-results.json, quality-history.json and coderabbit-findings.json).
  AdminQueryRouteTests # through the host: the catalogue's documents
  ApiIntegrationTests # through the host: the about documents
  CacheHeaderTests # through the host: the documents' cache headers
  ChangelogTests # through the host: the changelog page
  DocumentationCatalogTests # through the host: every catalogue slug, and README.md as the root
  EdgeKeepsTests # through the host: the documents the edge keeps
  EnforcedByTests # through the host: each record's enforced-by section, counted from test-results.json
  LiveSamplesTests # through the host: the served records
  PageStatusTests # through the host: every address and document the site serves
  ResumeRedirectTests # through the host: every served page, and a walk of data/ that covers the folded .json
  ReviewShortPathRouteTests # through the host: the review route's readings of quality-history.json
)
# #endregion the-readers

# #region left-out
# Classes that name a folded path and read no folded file's bytes, one a line with the reason. Never run here. Each
# passed with all eight folded files broken at once (J:\mentor\foldtest1201\proof\).
#   ActivityTests: the address /og.png as a string
#   AuthorPageTests: test-results.json only as a link's text
#   ChangelogQualityTests: plants its own quality history in a throwaway folder
#   CiSignedProofTests: ci.yml's and gate.yml's text, and the record's path in the job's subject line
#   CloudReadersTests: the address /og.png as a string
#   CloudThresholdTests: the address /og.png as a string
#   DiagramPageTests: test-results.json only as a link's text
#   DockerBuildInputsTests: the Dockerfile's list of what the image copies
#   FillVersionScriptTests: planted files in a throwaway repository
#   GateLedgerFileTests: plants its own gates, cards, reds, findings and history in a throwaway folder
#   HealOutsideTests: README.md in a planted list of changed files
#   MachineFreeWorkflowsTests: promote.sh's text
#   PrSizeScriptTests: planted files in a throwaway repository
#   PromoteScriptTests: planted files in a throwaway repository
#   PromoteWorkflowTests: promote.sh's and gate.yml's text
#   QualityReadoutsTests: plants its own results, findings and history in a throwaway folder
#   Repo: finds the root by README.md being there and reads none of it
#   RuleGroupCountsTests: plants its own results file
#   StyleRulesTests: its .json walk keeps to src/
#   TestResultsWriterTests: planted reports in a throwaway folder
# #endregion left-out

bound=${LANDING_CHECK_SECONDS:-300}
logs=$(mktemp -d)
trap 'rm -rf "$logs"' EXIT
started=$SECONDS
second=""
filter="Store!=cosmos&($(printf 'FullyQualifiedName~TheYard.Tests.%s.|' "${readers[@]}" | sed 's/|$//'))"

# The first failing test and its first line, read from one part's output.
first_red() {
  local part=$1 log=$2
  case "$part" in
    emdash)
      echo "emdash_scan: $(sed -n 1p "$log") $(sed -n 2p "$log" | sed 's/^ *//')"
      ;;
    xunit)
      awk '
        /^ *Failed [A-Za-z]/ && !name { name = $2; sub(/^TheYard\.Tests\./, "", name); sub(/\(.*/, "", name); next }
        name && /Error Message:/ { grab = 1; next }
        grab && NF { sub(/^ +/, ""); print name ": " $0; found = 1; exit }
        END { if (!found && name) print name ": failed" }
      ' "$log"
      ;;
    vitest)
      awk '
        /^ *FAIL / && !name { name = $0; sub(/^ *FAIL +/, "", name); next }
        name && /(Error|error)/ { sub(/^ +/, ""); print name ": " $0; found = 1; exit }
        END { if (!found && name) print name ": failed" }
      ' "$log"
      ;;
  esac
}

# One part, run under what is left of the bound: 0 green, 1 red, 2 timed out.
run_part() {
  local part=$1 log=$2 left=$((bound - (SECONDS - started)))
  [ "$left" -gt 0 ] || return 2
  local code=0
  case "$part" in
    emdash) timeout "$left" bash scripts/emdash_scan.sh > "$log" 2>&1 || code=$? ;;
    xunit) timeout "$left" dotnet test api/TheYard.Tests -c Debug --filter "$filter" > "$log" 2>&1 || code=$? ;;
    # The byte budget is judged on a built site, which only the gate's node job has; this tree has no build, so Vitest
    # runs with no gate ref, as on CI on main, and the budget says it is not judged here.
    vitest) NO_COLOR=1 timeout "$left" env -u GITHUB_REF npx vitest run > "$log" 2>&1 || code=$? ;;
  esac
  [ "$code" = 124 ] && return 2
  [ "$code" = 0 ] && return 0
  return 1
}

for part in emdash xunit vitest; do
  s=$SECONDS
  run_part "$part" "$logs/$part-1.txt"
  code=$?
  if [ "$code" = 1 ]; then
    said=$(first_red "$part" "$logs/$part-1.txt")
    echo "$part: red on its first run (${said:-no failing line read}); running it once more"
    run_part "$part" "$logs/$part-2.txt"
    code=$?
    if [ "$code" = 0 ]; then
      echo "::warning::the landing check: $part was red, then green on its second run: ${said:-no failing line read}"
      second=$part
    fi
    log="$logs/$part-2.txt"
  else
    log="$logs/$part-1.txt"
  fi
  if [ "$code" = 2 ]; then
    echo "$part: timed out at the check's bound of $bound s"
    echo "the landing check: red: $part: timed out at the check's bound of $bound s"
    exit 1
  fi
  if [ "$code" = 1 ]; then
    tail -n 30 "$log"
    said=$(first_red "$part" "$log")
    echo "the landing check: red: ${said:-$part: $(grep -v '^ *$' "$log" | tail -n 1)}"
    exit 1
  fi
  echo "$part: green in $((SECONDS - s)) s"
done
echo "the landing check: green${second:+ on the second run of $second} in $((SECONDS - started)) s"
