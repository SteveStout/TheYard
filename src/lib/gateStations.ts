/**
 * Does:      Judges what each gate said about one release (ADR: The factory page leads with the gates): a mark (passed,
 *            failed, a warning, no reading, carried only, not in place yet, or the author's own) and the one or two
 *            lines under it, from the release's card, the gate's row and the every-page reading. No station is green
 *            without a reading, a pass carried from an earlier release is never counted as run, and a record with a
 *            failure is never drawn as a pass.
 * Does not:  Draw anything or read anything: the caller hands in the card and the reading.
 * Used by:   GateLine, ReportCard, ProofPanel, gateTab.ts, reportWords.ts, gateStations.test.ts.
 */
import {
  compareVersions,
  type CardSuite,
  type Gate,
  type GateCard,
  type ReleasesAnswer,
} from './gates';
import { numberOf, secondsOf } from './gateWords';

/** How a station is marked. */
export type Mark = 'ok' | 'red' | 'warn' | 'none' | 'carried' | 'notyet' | 'author';

/**
 * One station: the gate, its mark, the lines under its name, and a minor line (a time, an aside) a desk shows under
 * them and a phone leaves out.
 */
export type Station = { gate: Gate; mark: Mark; lines: string[]; minor?: string };

/** The words for a station with nothing to read. */
export const NO_READING = 'no reading';

/** The words for a release older than the gate's first version. */
export const NOT_YET = 'Not in place yet';

const sum = (suites: readonly CardSuite[], pick: (suite: CardSuite) => number) =>
  suites.reduce((total, suite) => total + pick(suite), 0);

/** A tests station: what its suites ran and carried, and whether any line it owns failed. */
function tests(gate: Gate, card: GateCard): Station {
  const owned = (card.suites ?? []).filter((suite) =>
    gate.items.some((item) => item.suite === suite.id)
  );
  const checks = (card.checks ?? []).filter((check) =>
    gate.items.some((item) => item.checks.includes(check.name))
  );
  const counted = owned.filter((suite) => gate.count.includes(suite.id));
  if (owned.length === 0 && checks.length === 0) return { gate, mark: 'none', lines: [NO_READING] };
  const failed =
    sum(owned, (suite) => suite.failed) + checks.filter((check) => !check.passed).length;
  if (failed > 0) return { gate, mark: 'red', lines: [`${numberOf(failed)} failed`] };
  const ran = counted.filter((suite) => suite.carried === null);
  const carried = counted.filter((suite) => suite.carried !== null);
  if (ran.length === 0 && carried.length > 0)
    return { gate, mark: 'carried', lines: [`carried from ${carried[0]!.carried}`] };
  const unit = gate.unit ?? 'tests';
  if (carried.length > 0)
    return {
      gate,
      mark: 'ok',
      lines: [
        `${numberOf(sum(ran, (s) => s.passed))} run`,
        `${numberOf(sum(carried, (s) => s.passed))} carried`,
      ],
    };
  const seconds = sum(ran, (suite) => suite.seconds ?? 0);
  const minor = gate.aside ?? (seconds > 0 ? secondsOf(seconds) : null);
  return {
    gate,
    mark: 'ok',
    lines: [`${numberOf(sum(ran, (suite) => suite.passed))} ${unit}`],
    ...(minor ? { minor } : {}),
  };
}

/**
 * What one gate said about one release.
 * @param gate the gate
 * @param card the release's card; null when there is none to read
 * @param pages the every-page reading, for the Site check of the live release; null before the first sweep
 */
export function stationOf(
  gate: Gate,
  card: GateCard | null,
  pages: ReleasesAnswer['pages'] = null
): Station {
  if (gate.reading === 'author') return { gate, mark: 'author', lines: ['Claude'] };
  if (gate.reading === 'none' || card === null) return { gate, mark: 'none', lines: [NO_READING] };
  if (gate.since !== null && compareVersions(card.version, gate.since) < 0)
    return { gate, mark: 'notyet', lines: [NOT_YET] };
  switch (gate.reading) {
    case 'tests':
      return tests(gate, card);
    case 'cop':
      return card.run_id !== null
        ? { gate, mark: 'ok', lines: ['one version at a time'] }
        : { gate, mark: 'none', lines: [NO_READING] };
    case 'ratchet':
      if (card.ratchet === null) return { gate, mark: 'none', lines: [NO_READING] };
      return card.ratchet.held === card.ratchet.of
        ? { gate, mark: 'ok', lines: [`${card.ratchet.of} numbers, none worse`] }
        : {
            gate,
            mark: 'warn',
            lines: [`${card.ratchet.held} of ${card.ratchet.of} held`],
          };
    case 'review': {
      const review = card.review;
      if (review === null) return { gate, mark: 'none', lines: [NO_READING] };
      if (review.said === 'reviewed')
        return review.critical > 0
          ? { gate, mark: 'red', lines: [`${review.critical} critical`] }
          : { gate, mark: 'ok', lines: ['reviewed'] };
      return {
        gate,
        mark: 'warn',
        lines: [
          review.said === 'rate limited' ? 'rate limited, no review' : 'not reviewed in time',
        ],
      };
    }
    case 'pages':
      if (pages === null) return { gate, mark: 'none', lines: [NO_READING] };
      return {
        gate,
        mark: pages.up === pages.checked ? 'ok' : 'red',
        lines: [`${numberOf(pages.up)} of ${numberOf(pages.checked)} pages up`],
      };
    case 'landed':
      return card.suites !== null
        ? { gate, mark: 'ok', lines: [gate.id === 'promote' ? 'Moved main' : 'Passed'] }
        : { gate, mark: 'none', lines: [NO_READING] };
  }
  return { gate, mark: 'none', lines: [NO_READING] };
}

/** True when a station may draw its tick: a reading that passed, never a carried, missing or not-yet one. */
export const isGreen = (station: Station): boolean => station.mark === 'ok';

/** The sign inside a mark, on the gate line, a report card and its proof. */
export const MARK_SIGN: Record<Mark, string> = {
  ok: '✓',
  red: '✕',
  warn: '!',
  none: '-',
  carried: '-',
  notyet: '-',
  author: 'AI',
};
