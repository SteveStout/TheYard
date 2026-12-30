/**
 * Does:      Words a release's gate report card and its proof (ADR: The factory page leads with the gates): a line a
 *            report item in data/gates.json's card order, judged from the release's card (passed, failed, carried,
 *            not run, no reading, or not in place yet), the summary line, and the three ways to check it yourself with
 *            the one command. A carried line is dashed and never ticked; a release from before the gate moved to GitHub
 *            says it was checked on the laptop; a run page older than 90 days says GitHub deleted it.
 * Does not:  Read or draw anything.
 * Used by:   ReleaseCard, ReportCard, ProofPanel, reportWords.test.ts.
 */
import { compareVersions, type Gate, type GateCard, type GateItem } from './gates';
import type { Mark } from './gateStations';
import { numberOf, secondsOf } from './gateWords';

/** Releases before this had their checks run on the laptop (ADR-098). */
export const FIRST_ON_GITHUB = '1.0.3.123';

/** GitHub deletes a run's page after this many days at most. */
export const RUN_DAYS = 90;

/** The public repository the proof links into. */
export const REPO = 'https://github.com/SteveStout/TheYard';

/** One line of the card. */
export type ReportLine = {
  item: GateItem;
  mark: Mark;
  value: string;
  seconds: string;
  note: string;
};

const RAN_HERE = (card: GateCard) => (card.suites ?? []).filter((suite) => suite.carried === null);

/** The card's lines for a release, in card order; a gate retired before it, or added after it, is said so. */
export function reportLines(gates: readonly Gate[], card: GateCard): ReportLine[] {
  return gates
    .filter((gate) => gate.retired === null || compareVersions(card.version, gate.retired) < 0)
    .flatMap((gate) => gate.items.map((item) => ({ gate, item })))
    .sort((a, b) => a.item.at - b.item.at)
    .map(({ gate, item }) => lineOf(gate, item, card));
}

function lineOf(gate: Gate, item: GateItem, card: GateCard): ReportLine {
  const line = (mark: Mark, value: string, seconds = '', note = item.note): ReportLine => ({
    item,
    mark,
    value,
    seconds,
    note,
  });
  if (gate.since !== null && compareVersions(card.version, gate.since) < 0)
    return line('notyet', 'Not in place yet');
  if (item.reads === 'ratchet') {
    if (card.ratchet === null) return line('none', 'no reading');
    return line(
      card.ratchet.held === card.ratchet.of ? 'ok' : 'warn',
      `${card.ratchet.held} of ${card.ratchet.of} held`,
      'time not kept'
    );
  }
  if (item.reads === 'review') {
    const review = card.review;
    if (review === null) return line('none', 'no reading');
    if (review.said === 'reviewed')
      return line(
        review.critical > 0 ? 'red' : 'ok',
        `${numberOf(review.critical)} critical, ${numberOf(review.major)} major, ${numberOf(review.minor)} minor`
      );
    return line(
      'warn',
      review.said === 'rate limited' ? 'Rate limited, no review' : 'Not reviewed in time'
    );
  }
  if (item.reads === 'coverage')
    return card.coverage === null
      ? line('none', 'no reading yet')
      : line('ok', `${card.coverage.lines}% and ${card.coverage.branches}%`);
  if (card.suites === null) return line('none', 'no record of its own');
  if (item.suite !== null) {
    const suite = card.suites.find((one) => one.id === item.suite);
    if (!suite) return line('none', 'not run');
    if (suite.failed > 0)
      return line(
        'red',
        `${numberOf(suite.failed)} failed`,
        suite.seconds ? secondsOf(suite.seconds) : ''
      );
    if (suite.carried !== null)
      return line(
        'carried',
        `carried from ${suite.carried}`,
        '',
        'not run again: nothing they read changed'
      );
    return line(
      'ok',
      `${numberOf(suite.passed)} passed`,
      suite.seconds ? secondsOf(suite.seconds) : ''
    );
  }
  const checks = (card.checks ?? []).filter((check) => item.checks.includes(check.name));
  if (checks.length === 0) return line('none', 'not run');
  const seconds = checks.reduce((sum, check) => sum + (check.seconds ?? 0), 0);
  return checks.every((check) => check.passed)
    ? line('ok', 'passed', secondsOf(seconds))
    : line('red', 'Failed', secondsOf(seconds));
}

/** The card's summary: what ran and failed, what was carried, and the gate's time; the laptop's words before GitHub. */
export function summaryOf(card: GateCard): string {
  if (card.suites === null) return 'This release has no test record of its own.';
  const here = RAN_HERE(card);
  const passed = here.reduce((sum, suite) => sum + suite.passed, 0);
  const failed = here.reduce((sum, suite) => sum + suite.failed, 0);
  const carried = card.suites.filter((suite) => suite.carried !== null);
  const kept = carried.reduce((sum, suite) => sum + suite.passed, 0);
  const ran = `${numberOf(passed + failed)} ran, ${numberOf(failed)} failed${carried.length ? ` · ${numberOf(kept)} carried from ${carried[0]!.carried}` : ''}.`;
  const time = card.gate_seconds !== null ? ` ${secondsOf(card.gate_seconds)} in the gate.` : '';
  const laptop =
    compareVersions(card.version, FIRST_ON_GITHUB) < 0
      ? ' Checked on my laptop, before the gate moved to GitHub.'
      : '';
  return `${ran}${time}${laptop}`;
}

/** One way to check a release yourself: its mark, its name, its sentence and its link. */
export type ProofStep = {
  mark: Mark;
  name: string;
  words: string;
  link: { href: string; words: string } | null;
};

/** The three ways to check a release yourself, and the one command, from its card. */
export function proofOf(
  card: GateCard,
  nowMs: number
): { steps: ProofStep[]; command: string | null; commandWords: string } {
  const commit = card.commit?.slice(0, 7) ?? null;
  const failed = (card.suites ?? []).some((suite) => suite.failed > 0);
  const record: ProofStep =
    card.suites === null
      ? {
          mark: 'none',
          name: 'Results saved inside the release',
          words: 'This release has no record of its own.',
          link: null,
        }
      : {
          mark: failed ? 'warn' : commit ? 'ok' : 'none',
          name: 'Results saved inside the release',
          words: failed
            ? `This record${commit ? `, in commit ${commit},` : ''} shows a failed test: the wrong attempt's report was saved.`
            : commit
              ? `The gate's record is part of commit ${commit}. It cannot change without the commit changing.`
              : "The gate's record is part of this release's commit, which the next release names.",
          link: commit
            ? {
                href: `${REPO}/blob/${card.commit}/data/test-results.json`,
                words: 'Read the record →',
              }
            : null,
        };
  const old = card.ran_at !== null && nowMs - Date.parse(card.ran_at) > RUN_DAYS * 86_400_000;
  const run: ProofStep =
    compareVersions(card.version, FIRST_ON_GITHUB) < 0
      ? {
          mark: 'none',
          name: 'Gate run on GitHub',
          words: 'Checked on my laptop, before the gate moved to GitHub.',
          link: null,
        }
      : card.run_id === null
        ? {
            mark: 'none',
            name: 'Gate run on GitHub',
            words: 'Not recorded. Releases name their run from 1.0.5.88 on.',
            link: null,
          }
        : old
          ? {
              mark: 'none',
              name: 'Gate run on GitHub',
              words: `Run ${card.run_id}. GitHub has deleted the page: it keeps them ${RUN_DAYS} days at most.`,
              link: null,
            }
          : {
              mark: 'ok',
              name: 'Gate run on GitHub',
              words: `GitHub's own page of every job, visible without signing in. GitHub keeps it ${RUN_DAYS} days at most.`,
              link: { href: `${REPO}/actions/runs/${card.run_id}`, words: 'Open the run →' },
            };
  const signed: ProofStep =
    card.attested === true
      ? {
          mark: 'ok',
          name: 'Public signed proof',
          words:
            'GitHub signed that CI on main passed for this commit and that this is the record in it. It does not prove the tests are good tests.',
          link: { href: `${REPO}/attestations`, words: 'See the proof →' },
        }
      : card.attested === null
        ? {
            mark: 'none',
            name: 'Public signed proof',
            words: 'Read at the next release.',
            link: null,
          }
        : {
            mark: 'none',
            name: 'Public signed proof',
            words: 'Not made for this release. It cannot be added afterwards.',
            link: null,
          };
  const command =
    card.attested === true
      ? 'gh attestation verify data/test-results.json --repo SteveStout/TheYard --signer-workflow SteveStout/TheYard/.github/workflows/ci.yml --source-ref refs/heads/main'
      : commit && card.suites !== null
        ? `git show ${commit}:data/test-results.json`
        : null;
  return {
    steps: [record, run, signed],
    command,
    commandWords:
      card.attested === true
        ? 'With the release checked out, one command checks the proof:'
        : 'In a copy of the repository, this prints the record for this release:',
  };
}

/** A chip under a report card's title. */
export type ReportChip = { tone: 'ok' | 'warn' | 'red' | 'none'; words: string };

/** The card's chips: the suite's word and CodeRabbit's. */
export function chipsOf(card: GateCard): ReportChip[] {
  const failed = (card.suites ?? []).some((suite) => suite.failed > 0);
  const suite: ReportChip =
    card.suites === null
      ? { tone: 'none', words: 'No record of its own' }
      : failed
        ? { tone: 'warn', words: '! The record shows a failed test' }
        : { tone: 'ok', words: '✓ Passed the test suite' };
  const review: ReportChip[] =
    card.review === null
      ? []
      : card.review.said === 'reviewed'
        ? [{ tone: 'ok', words: '✓ Reviewed by CodeRabbit' }]
        : [{ tone: 'warn', words: '! Not reviewed by CodeRabbit' }];
  return [suite, ...review];
}
