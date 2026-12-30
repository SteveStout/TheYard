/**
 * Does:      Words a stopped run's report card (ADR: The factory page leads with the gates): the traffic cop (dashed for
 *            a run from before it came), each check the run's log names as failed, the checks it does not name, and
 *            promote (refused when it was promote that stopped the run, else never ran), with how many failed.
 * Does not:  Read or draw anything, or name a commit title: a stop is its run, its version, its time and its jobs.
 * Used by:   FactoryStopped, reportWords.test.ts.
 */
import { compareVersions, type Gate, type GateStop } from './gates';
import type { Mark } from './gateStations';
import { gateOfJob, jobWords } from './gateWords';

/** A stopped run's report lines: the cop, each check its log names as failed, the rest, and promote. */
export function stopLines(
  gates: readonly Gate[],
  stop: GateStop
): {
  rows: { key: string; mark: Mark; name: string; note: string; value: string; seconds: string }[];
  failed: number;
} {
  const row = (key: string, mark: Mark, name: string, note: string, value: string) => ({
    key,
    mark,
    name,
    note,
    value,
    seconds: '',
  });
  const cop = gates.find((gate) => gate.reading === 'cop');
  const rows = [
    cop && cop.since !== null && compareVersions(stop.version, cop.since) < 0
      ? row('cop', 'notyet', cop.name, 'the traffic cop came later', 'Not in place yet')
      : row('cop', 'ok', cop?.name ?? 'Traffic cop', 'gave the run its version number', 'passed'),
  ];
  const named = [...new Set(stop.failed)].filter((job) => job !== 'promote');
  for (const job of named) {
    const gate = gateOfJob(gates, job);
    const words = jobWords(gates, job);
    rows.push(
      row(
        job,
        'red',
        gate && words === gate.name ? gate.name : words.replace(/^./, (c) => c.toUpperCase()),
        'named in the log as failed',
        'Failed'
      )
    );
  }
  const promote = stop.failed.includes('promote');
  rows.push(
    named.length === 0 && !promote
      ? row('which', 'none', 'Which check', 'the log kept none', 'Not named in the log')
      : row(
          'rest',
          'none',
          'Every other check',
          'the log names only what failed',
          'Not named in the log'
        )
  );
  rows.push(
    promote
      ? row('promote', 'red', 'Promote to main', 'refused to move main', 'Refused')
      : row(
          'promote',
          'none',
          'Promote to main',
          named.length === 0 ? 'the run did not reach it' : 'needs every gate green',
          'Never ran'
        )
  );
  return { rows, failed: named.length + (promote ? 1 : 0) };
}
