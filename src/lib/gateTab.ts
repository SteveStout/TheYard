/**
 * Does:      Words the factory's Gates tab (ADR: The factory page leads with the gates): its four figures, each gate's
 *            stops and latest result, the squares a release and their legend, a release's row, the fifteen numbers'
 *            names and the line on the one that ever went up. Every figure comes from the releases answer; none is
 *            typed here.
 * Does not:  Read anything or draw anything (the Gates tab's components do).
 * Used by:   FactoryGates, GateList, ProofWall, RatchetTable, gateTab.test.ts.
 */
import type { CardSuite, Gate, GateCard, ReleasesAnswer } from './gates';
import { stationOf, type Mark } from './gateStations';
import { numberOf, secondsOf, whenOf } from './gateWords';

const DAY_MONTH = /*#__PURE__*/ new Intl.DateTimeFormat('en-GB', {
  timeZone: 'America/Chicago',
  day: 'numeric',
  month: 'long',
});

/** "14 October", on Central's calendar. */
export const dayMonthOf = (at: string): string => DAY_MONTH.format(new Date(at));

const ran = (suites: readonly CardSuite[] | null) =>
  (suites ?? []).filter((suite) => suite.carried === null);

/** The four figures over the gate list: stops, releases, the ratchet's run, the tests the latest release ran. */
export function figuresOf(answer: ReleasesAnswer): [string, string][] {
  const newest = answer.rows[0] ?? null;
  const tests = ran(newest?.suites ?? null);
  const passed = tests.reduce((sum, suite) => sum + suite.passed, 0);
  const failed = tests.reduce((sum, suite) => sum + suite.failed, 0);
  return [
    [
      numberOf(answer.stops.count),
      answer.stops.since
        ? `runs the gate stopped since ${dayMonthOf(answer.stops.since)}`
        : 'runs the gate stopped',
    ],
    [
      numberOf(answer.counts.releases),
      `releases, ${numberOf(answer.counts.with_record)} with their test record`,
    ],
    [numberOf(answer.ratchet.in_a_row), 'releases in a row, no quality number got worse'],
    [numberOf(passed + failed), `tests run on the latest release, ${numberOf(failed)} failed`],
  ];
}

/** A gate's mark on the tab: P for the one before the gate, its place for the rest. */
export const tabMark = (gate: Gate): string => (gate.tab === 0 ? 'P' : String(gate.tab ?? ''));

/** What a gate stopped: a count and its words, or a dash and why there is none. */
export function stopsOf(
  gate: Gate,
  answer: ReleasesAnswer
): { count: string; words: string; red: boolean } {
  if (gate.reading === 'none') return { count: '-', words: 'not counted', red: false };
  if (gate.reading === 'review')
    return {
      count: numberOf(answer.review.held),
      words: answer.review.held === 0 ? 'held: no critical yet' : 'held by a critical finding',
      red: answer.review.held > 0,
    };
  if (gate.stops !== null) return { count: '-', words: gate.stops, red: false };
  const count = gate.jobs.reduce((sum, job) => sum + (answer.stops.by_job[job] ?? 0), 0);
  if (gate.reading === 'cop' && count === 0)
    return { count: '-', words: 'no stop logged', red: false };
  return { count: numberOf(count), words: 'runs stopped', red: count > 0 };
}

/** What a gate said about the latest release, as the tab's third column says it. */
export function latestOf(
  gate: Gate,
  answer: ReleasesAnswer
): { mark: Mark; title: string; sub: string } {
  const newest = answer.rows[0] ?? null;
  if (gate.reading === 'none')
    return { mark: 'none', title: 'No reading', sub: 'not logged, so no count here' };
  if (gate.reading === 'pages') {
    const read = answer.rows.find((row) => row.coverage !== null);
    return read?.coverage
      ? {
          mark: 'ok',
          title: `${read.coverage.lines}% and ${read.coverage.branches}%`,
          sub: `coverage at ${read.version}`,
        }
      : { mark: 'none', title: 'No reading yet', sub: 'coverage is read after landing' };
  }
  const station = stationOf(gate, newest, answer.pages);
  const version = newest?.version ?? '';
  if (station.mark === 'none' || station.mark === 'notyet')
    return { mark: station.mark, title: station.lines[0] ?? 'No reading', sub: version };
  switch (gate.reading) {
    case 'cop':
      return {
        mark: 'ok',
        title: `Numbered ${version}`,
        sub: newest?.ran_at ? whenOf(newest.ran_at) : '',
      };
    case 'ratchet':
      return {
        mark: station.mark,
        title: `${newest!.ratchet!.held} of ${newest!.ratchet!.of} held`,
        sub: version,
      };
    case 'review':
      return {
        mark: station.mark,
        title:
          station.mark === 'ok'
            ? 'Reviewed'
            : (station.lines[0] ?? '').replace(/^./, (c) => c.toUpperCase()),
        sub: version,
      };
    case 'landed':
      return { mark: 'ok', title: station.lines[0] ?? 'Passed', sub: version };
    default:
      return testsLatest(gate, newest!, station.mark);
  }
}

function testsLatest(
  gate: Gate,
  card: GateCard,
  mark: Mark
): { mark: Mark; title: string; sub: string } {
  const counted = (card.suites ?? []).filter((suite) => gate.count.includes(suite.id));
  const here = counted.filter((suite) => suite.carried === null);
  const carried = counted.filter((suite) => suite.carried !== null);
  const failed = counted.reduce((sum, suite) => sum + suite.failed, 0);
  if (mark === 'red') return { mark, title: `${numberOf(failed)} failed`, sub: card.version };
  if (mark === 'carried')
    return { mark, title: 'Carried', sub: `from ${carried[0]?.carried ?? 'an earlier release'}` };
  const passed = here.reduce((sum, suite) => sum + suite.passed, 0);
  const seconds = here.reduce((sum, suite) => sum + (suite.seconds ?? 0), 0);
  const sub =
    carried.length > 0
      ? `${numberOf(carried.reduce((sum, suite) => sum + suite.passed, 0))} carried from ${carried[0]!.carried}`
      : gate.aside !== null
        ? `${secondsOf(seconds)} of tests`
        : secondsOf(seconds);
  return { mark, title: `${numberOf(passed)} passed`, sub };
}

/** The squares' four kinds, in the legend's order, with how many of each. */
export function squaresOf(
  squares: string
): { kind: 'r' | 'o' | 'f' | 'n'; words: string; count: number }[] {
  const count = (kind: string) => [...squares].filter((square) => square === kind).length;
  return [
    { kind: 'r', words: 'test record and gate run', count: count('r') },
    { kind: 'o', words: 'our own record only', count: count('o') },
    { kind: 'f', words: 'record shows a failed test', count: count('f') },
    { kind: 'n', words: 'no record of its own', count: count('n') },
  ];
}

/** A release's row: what ran, what failed and what was carried, said apart. */
export function releaseLine(card: GateCard): string {
  if (card.suites === null) return 'No record of its own';
  const here = ran(card.suites);
  const passed = here.reduce((sum, suite) => sum + suite.passed, 0);
  const failed = here.reduce((sum, suite) => sum + suite.failed, 0);
  const carried = card.suites.filter((suite) => suite.carried !== null);
  const line = `${numberOf(passed + failed)} ran, ${numberOf(failed)} failed`;
  return carried.length === 0
    ? line
    : `${line} · ${numberOf(carried.reduce((sum, suite) => sum + suite.passed, 0))} carried from ${carried[0]!.carried}`;
}

/** The fifteen numbers' names, in the order the tab lists them; a number added later is named by its key. */
export const NUMBER_NAMES: Record<string, string> = {
  async_without_cancellation: 'Async calls that cannot be cancelled',
  undocumented_declarations: 'Declarations with no documentation',
  react_files_without_header: 'React files with no header',
  history_or_name_comments: 'Comments that tell history or name people',
  clock_outside_composition: 'Clock read outside the wiring',
  wide_service_classes: 'Service classes that do too much',
  behavior_types_never_named_in_a_test: 'Behaviour types no test names',
  files_within_10_of_cap: 'Files close to the size limit',
  files_over_300: 'Files over 300 lines',
  blocking_waits: 'Blocking waits',
  onion_outward_refs: 'Layers that point outward',
  inner_ring_leaks: 'Inner layer leaks',
  cross_slice_usings: 'Features reaching into each other',
  test_to_prod_ratio_higher_is_better: 'Test code per line of product code',
  dotnet_tests_higher_is_better: 'Test cases counted in the code',
};

/** A number's name: its own, or its key in words. */
export const numberName = (key: string): string =>
  NUMBER_NAMES[key] ?? key.replace(/_higher_is_better$/, '').replaceAll('_', ' ');

/** The numbers in the tab's order: the named ones first as listed, then any added later. */
export function orderedNumbers<T extends { key: string }>(numbers: readonly T[]): T[] {
  const order = Object.keys(NUMBER_NAMES);
  const at = (key: string) => (order.includes(key) ? order.indexOf(key) : order.length);
  return [...numbers].sort((a, b) => at(a.key) - at(b.key));
}

/** The line under the table: the numbers that ever got worse, how often and when last; null when none did. */
export function roseLine(
  numbers: readonly { key: string; rises: number; last_rise: string | null }[]
): string | null {
  const rose = numbers.filter((number) => number.rises > 0);
  if (rose.length === 0) return null;
  const parts = rose.map(
    (number) =>
      `${numberName(number.key)}, ${number.rises === 1 ? 'once' : `${numberOf(number.rises)} times`}, the last at ${number.last_rise}`
  );
  return rose.length === 1
    ? `* The only one that ever went up: ${parts[0]}.`
    : `* The ones that ever went up: ${parts.join('; ')}.`;
}
