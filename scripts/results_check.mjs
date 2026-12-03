/**
 * Does:      Reads the results file promote.sh is about to fold into the commit and says whether only a green gate on
 *            its first tries could have written it. A suite with a failed or a skipped test was assembled from another
 *            attempt's reports (the 1.0.4.122 failure): exits 1, one line a suite. A test that passed only on its
 *            retry ('r', a Playwright flaky) is the rule TestResultsTests holds on main's own file, so a file that
 *            carries one turns every later gate on main red (1.0.5.200): exits 3, one line a test, its suite, its
 *            name and its row. Both at once exits 1 and prints both. Exits 0 and prints nothing when neither is there.
 * Does not:  Write the file (scripts/test_results.mjs does), check the counts against the rows or the suites the gate
 *            runs (TestResultsTests does, on the folded commit in the landing check), or refuse anything itself:
 *            promote.sh reads the exit code and refuses with these lines.
 * Used by:   scripts/promote.sh, the-results region, after test_results.mjs and before the commit; PromoteScriptTests.
 *            `node scripts/results_check.mjs <test-results.json>`
 */
import { readFileSync } from 'node:fs';
import process from 'node:process';

const [file] = process.argv.slice(2);
if (!file) {
  console.error('usage: node scripts/results_check.mjs <test-results.json>');
  process.exit(2);
}

const results = JSON.parse(readFileSync(file, 'utf8'));
const suites = results.suites ?? [];
const another = suites
  .filter((suite) => suite.failed > 0 || suite.skipped > 0)
  .map((suite) => `${suite.id}: ${suite.failed} failed, ${suite.skipped} skipped`);
const retried = suites.flatMap((suite) =>
  (suite.tests ?? [])
    .filter((row) => Array.isArray(row) && row[2] === 'r')
    .map((row) => `${suite.id}: ${row[1]} passed only on its retry: ${JSON.stringify(row)}`)
);

for (const line of [...another, ...retried]) console.error(line);
process.exit(another.length ? 1 : retried.length ? 3 : 0);
