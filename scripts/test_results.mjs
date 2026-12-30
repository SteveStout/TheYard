/**
 * Every test result the ship's gate produced, gathered into one file that ships
 * with the version and that the Admin tab shows (ADR: The five-minute gate,
 * the addendum on every check running once).
 *
 * The gate runs each suite once, on the machine that ships, and each runner
 * leaves its own report in the gate's raw folder: Vitest and Playwright as
 * JSON, xUnit as a TRX file per pass. This reads those reports and writes
 * data/test-results.json: for every suite its counts and its time, and for
 * every test its group, its name, its outcome and its milliseconds, one line
 * each so a diff between two versions reads test by test. It also carries the
 * checks that are not tests (prettier, lint, tsc, dotnet format, the SQL
 * project) from the gate's own result files.
 *
 * Run by the gate after every suite is green and before the commit:
 * `node scripts/test_results.mjs <raw folder> <version> <gate seconds>`.
 * No dependencies: the three formats are read with the standard library.
 *
 * Since 1.0.0.187 the gate skips the two passes on Cosmos DB (xUnit on
 * Cosmos DB, Browser on Cosmos DB) when nothing under api/, infra/cosmos/
 * or the three store specs changed, and says so with YARD_CARRY_COSMOS=1.
 * Then those two suites are carried forward from the previous file, row
 * for row, each marked with the version whose gate ran them (`carried`),
 * so the file still holds every suite and the Admin tab says which ones
 * this build did not run (ADR: The five-minute gate, the addendum on the
 * two cuts).
 */
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import process from 'node:process';

const [raw, version, gateSeconds] = process.argv.slice(2);
if (!raw || !version) {
  console.error('usage: node scripts/test_results.mjs <raw folder> <version> <gate seconds>');
  process.exit(2);
}

const OUT = path.join(process.cwd(), 'data', 'test-results.json');

/** The gate's own `key=value` result files, one per side. */
function results(file) {
  const values = {};
  const full = path.join(raw, file);
  if (!existsSync(full)) return values;
  for (const line of readFileSync(full, 'utf8')
    .replace(/^\uFEFF/, '')
    .split(/\r?\n/)) {
    const at = line.indexOf('=');
    if (at > 0) values[line.slice(0, at).trim()] = line.slice(at + 1).trim();
  }
  return values;
}

const node = results('node.result');
const dotnet = results('dotnet.result');
const build = results('build.result');
const measured = results('code.result');
// The check jobs' own wall clock, from the run's start to the verdict, beside gateSeconds, which runs to the
// promote step and so also counts the wait on CodeRabbit (ADR-098, the addendum of 1.0.5.4). Null when the
// gate did not measure it, as before that version.
const timed = results('checks.result');
const checksSeconds =
  timed.checks_s === undefined || timed.checks_s === '' ? null : Number(timed.checks_s);
const seconds = (side, key) => Number(side[`${key}_s`] ?? 0);
// A re-run of the promote job measures from its own attempt's start, which the re-run resets, while checks.result
// still holds the first attempt's check jobs. Seconds below those are such a re-run: the gate then took the checks'
// wall clock plus this attempt's own seconds, so gateSeconds is never written below checksSeconds (TestResultsTests).
const handed = Number(gateSeconds ?? 0);
const gateTotal =
  checksSeconds !== null && handed < checksSeconds ? checksSeconds + handed : handed;

// What scripts/gate_feed.sh read with gh for this promote, which promote.sh writes into the raw folder before this
// runs (the gate's own jobs do not write it): the run's id and push time, the lines the version changes, the gate's
// reds since the last promote, and when the version below went live. Empty when it was not written.
const feedOf = (folder) => {
  const full = path.join(folder, 'feed.json');
  try {
    return existsSync(full) ? JSON.parse(readFileSync(full, 'utf8')) : {};
  } catch {
    return {};
  }
};
const feed = feedOf(raw);
const secondsBetween = (from, to) =>
  from && to ? Math.max(0, Math.round((Date.parse(to) - Date.parse(from)) / 1000)) : null;

const readJson = (file) => {
  const full = path.join(raw, file);
  return existsSync(full) ? JSON.parse(readFileSync(full, 'utf8').replace(/^\uFEFF/, '')) : null;
};

/** The last part of a path written on either system: the reports come from Windows. */
const base = (file) => (file ?? '').split(/[\\/]/).pop() ?? '';

const OUTCOME = { passed: 'p', failed: 'f', skipped: 's', pending: 's', todo: 's' };

// #region vitest
function vitest(report) {
  const tests = [];
  for (const file of report?.testResults ?? []) {
    const group = base(file.name);
    for (const test of file.assertionResults ?? []) {
      const name = [...(test.ancestorTitles ?? []), test.title].filter(Boolean).join(' > ');
      tests.push([group, name, OUTCOME[test.status] ?? 'f', Math.round(test.duration ?? 0)]);
    }
  }
  return tests;
}
// #endregion vitest

// #region playwright
function playwright(report) {
  const tests = [];
  const walk = (suite, titles, file) => {
    const here = suite.file ?? file;
    for (const spec of suite.specs ?? []) {
      for (const test of spec.tests ?? []) {
        // A test that failed and then passed on Playwright's one retry is 'r', never a pass: the record
        // shows the retry, and a file holding one is refused (TestResultsTests).
        const outcome =
          test.status === 'skipped'
            ? 's'
            : test.status === 'unexpected'
              ? 'f'
              : test.status === 'flaky'
                ? 'r'
                : 'p';
        const ms = (test.results ?? []).reduce((sum, result) => sum + (result.duration ?? 0), 0);
        tests.push([base(here), [...titles, spec.title].join(' > '), outcome, ms]);
      }
    }
    for (const child of suite.suites ?? []) {
      // A file's own suite carries the file name as its title; a describe inside it carries its words.
      const title = child.file && !suite.file ? [] : [child.title];
      walk(child, [...titles, ...title], here);
    }
  };
  for (const suite of report?.suites ?? []) walk(suite, [], suite.file);
  return tests;
}
// #endregion playwright

// #region trx
const decode = (text) =>
  text
    .replace(/&quot;/g, '"')
    .replace(/&apos;/g, "'")
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&amp;/g, '&');

function attributes(tag) {
  const values = {};
  for (const match of tag.matchAll(/([A-Za-z]+)="([^"]*)"/g)) values[match[1]] = decode(match[2]);
  return values;
}

/** hh:mm:ss.fffffff, as TRX writes a duration, in milliseconds. */
function milliseconds(duration) {
  const parts = /^(\d+):(\d+):(\d+(?:\.\d+)?)$/.exec(duration ?? '');
  if (!parts) return 0;
  return Math.round((Number(parts[1]) * 3600 + Number(parts[2]) * 60 + Number(parts[3])) * 1000);
}

function trx(file) {
  const full = path.join(raw, file);
  if (!existsSync(full)) return null;
  const text = readFileSync(full, 'utf8');
  const classes = new Map();
  for (const match of text.matchAll(
    /<UnitTest\b[^>]*\bid="([^"]+)"[\s\S]*?<TestMethod\b([^>]*)>/g
  )) {
    classes.set(match[1], attributes(match[2]).className ?? '');
  }
  const tests = [];
  for (const match of text.matchAll(/<UnitTestResult\b([^>]*)>/g)) {
    const result = attributes(match[1]);
    const className = (classes.get(result.testId) ?? '').replace(/^TheYard\.Tests\./, '');
    let name = (result.testName ?? '').replace(/^TheYard\.Tests\./, '');
    if (className && name.startsWith(`${className}.`)) name = name.slice(className.length + 1);
    const outcome =
      result.outcome === 'Passed' ? 'p' : result.outcome === 'NotExecuted' ? 's' : 'f';
    tests.push([className, name, outcome, milliseconds(result.duration)]);
  }
  return tests;
}
// #endregion trx

const suites = [];
function add(id, name, tests, time) {
  if (tests === null) return;
  const count = (outcome) => tests.filter((test) => test[2] === outcome).length;
  suites.push({
    id,
    name,
    seconds: time,
    passed: count('p'),
    failed: count('f'),
    skipped: count('s'),
    tests,
  });
}

add('vitest', 'Vitest', vitest(readJson('vitest.json')), seconds(node, 'vitest'));
add('xunit-sqlite', 'xUnit on SQLite', trx('trx/xunit-sqlite.trx'), seconds(dotnet, 'xunit'));
add('xunit-live', 'The live Cosmos DB tests', trx('trx/xunit-live.trx'), seconds(dotnet, 'live'));
add('xunit-cosmos', 'xUnit on Cosmos DB', trx('trx/xunit-cosmos.trx'), seconds(dotnet, 'oncosmos'));
add(
  'browser-sqlite',
  'Browser on SQLite',
  playwright(readJson('browser-sqlite.json')),
  seconds(node, 'browser')
);
add(
  'browser-cosmos',
  'Browser on Cosmos DB',
  playwright(readJson('browser-cosmos.json')),
  seconds(node, 'browser_cosmos')
);

// #region carried
const CARRIED = ['xunit-cosmos', 'browser-cosmos'];
if (process.env.YARD_CARRY_COSMOS === '1' && existsSync(OUT)) {
  const previous = JSON.parse(readFileSync(OUT, 'utf8'));
  for (const id of CARRIED) {
    // A pass that did not run leaves no report, and a reader of a missing report answers with no rows.
    const at = suites.findIndex((suite) => suite.id === id);
    if (at >= 0 && suites[at].tests.length > 0) continue;
    const before = previous.suites.find((suite) => suite.id === id);
    if (!before) continue;
    const carried = { ...before, carried: before.carried ?? previous.version };
    if (at >= 0) suites[at] = carried;
    else suites.push(carried);
  }
}
// The file lists the suites in the gate's own order whether a pass ran or was carried.
const ORDER = [
  'vitest',
  'xunit-sqlite',
  'xunit-live',
  'xunit-cosmos',
  'browser-sqlite',
  'browser-cosmos',
];
suites.sort((a, b) => ORDER.indexOf(a.id) - ORDER.indexOf(b.id));
// #endregion carried

const checks = [
  ['Prettier', node, 'prettier'],
  ['oxlint', node, 'lint'],
  ['TypeScript', node, 'tsc'],
  ['dotnet format', dotnet, 'format'],
  ['The SQL project', dotnet, 'sqlproj'],
  ["The job hunt Function's tests", dotnet, 'functions'],
]
  // A check the gate did not run (dotnet format, when no C# or project file changed) is not in the file.
  .filter(([, side, key]) => side[key] !== undefined && side[key] !== 'skipped')
  .map(([name, side, key]) => ({ name, passed: side[key] === '0', seconds: seconds(side, key) }));

const empty = suites.filter((suite) => suite.tests.length === 0).map((suite) => suite.id);
if (suites.length === 0 || empty.length > 0) {
  console.error(`no results read for: ${empty.join(', ') || 'every suite'}`);
  process.exit(1);
}

// #region code-health
// The code's own numbers for CODE HEALTH, and the last thirty gates carried forward from the
// file this one replaces, so the tests card can show a trend from one file that ships.
const count = (side, key) =>
  side[key] === undefined || side[key] === '' ? null : Number(side[key]);
const code = {
  warnings: count(build, 'warnings'),
  distJsBytes: count(measured, 'dist_js_bytes'),
  distCssBytes: count(measured, 'dist_css_bytes'),
  outdatedNpm: count(measured, 'outdated_npm'),
  outdatedNuget: count(measured, 'outdated_nuget'),
};
const before = existsSync(OUT) ? JSON.parse(readFileSync(OUT, 'utf8')) : null;
const summed = (all) => ({
  passed: all.reduce((sum, suite) => sum + suite.passed, 0),
  failed: all.reduce((sum, suite) => sum + suite.failed, 0),
});
const history = [
  ...(before?.history ?? []),
  ...(before && before.version !== version
    ? [
        {
          version: before.version,
          ranAt: before.ranAt,
          gateSeconds: before.gateSeconds,
          checksSeconds: before.checksSeconds ?? null,
          ...summed(before.suites ?? []),
          distJsBytes: before.code?.distJsBytes ?? null,
          runId: before.runId ?? null,
          changedLines: before.changedLines ?? null,
          // Push to live, known only now: the version below went live after its own promote wrote its row.
          liveSeconds:
            feed.below?.version === before.version
              ? secondsBetween(before.pushedAt ?? feed.below?.pushedAt, feed.below?.liveAt)
              : null,
        },
      ]
    : []),
].slice(-30);
// #endregion code-health

// One test per line, so a diff between two versions reads test by test.
const lines = [
  '{',
  `  "version": ${JSON.stringify(version)},`,
  `  "ranAt": ${JSON.stringify(new Date().toISOString())},`,
  `  "gateSeconds": ${gateTotal},`,
  `  "checksSeconds": ${JSON.stringify(checksSeconds)},`,
  `  "runId": ${JSON.stringify(feed.runId ?? null)},`,
  `  "pushedAt": ${JSON.stringify(feed.pushedAt ?? null)},`,
  `  "changedLines": ${JSON.stringify(feed.changedLines ?? null)},`,
  // The gate's reds without the lane each branch named: the record ships in the public repository, and a lane's
  // name is private (ADR: The factory page leads with the gates).
  `  "reds": ${JSON.stringify((feed.reds ?? []).map((red) => Object.fromEntries(Object.entries(red).filter(([name]) => name !== 'lane'))))},`,
  `  "checks": ${JSON.stringify(checks)},`,
  `  "code": ${JSON.stringify(code)},`,
  `  "history": ${JSON.stringify(history)},`,
  '  "suites": [',
  suites
    .map((suite) => {
      const { tests, ...head } = suite;
      const header = JSON.stringify(head).slice(0, -1);
      const rows = tests.map((test) => `      ${JSON.stringify(test)}`).join(',\n');
      return `    ${header}, "tests": [\n${rows}\n    ]}`;
    })
    .join(',\n'),
  '  ]',
  '}',
];
// Every character past ASCII, and every ampersand, is written as its \\u escape: a test's name can hold
// what the house voice test forbids in a file, as a character or as an HTML entity (its own examples do),
// and the escaped form is the same JSON.
const ascii = (text) =>
  text.replace(/[&\u007f-\uffff]/g, (c) => `\\u${c.charCodeAt(0).toString(16).padStart(4, '0')}`);
writeFileSync(OUT, ascii(`${lines.join('\n')}\n`), 'utf8');

const total = suites.reduce((sum, suite) => sum + suite.tests.length, 0);
const failed = suites.reduce((sum, suite) => sum + suite.failed, 0);
console.log(
  `${total} tests in ${suites.length} suites, ${failed} failed; ${checks.length} checks; wrote ${OUT}`
);
