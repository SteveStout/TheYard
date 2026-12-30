import { describe, expect, it } from 'vitest';
import cards from '../../data/gate-cards.json';
import { GATES, type GateCard } from './gates';
import { figuresOf, latestOf, releaseLine, roseLine, squaresOf, stopsOf } from './gateTab';
import { chipsOf, proofOf, reportLines, summaryOf } from './reportWords';
import { stopLines } from './stopReport';

/** A release's card as the route sends it, from the file's own row. Every row is the repository's. */
function cardOf(version: string): GateCard {
  const row = (cards.rows as Record<string, unknown>[]).find((one) => one.version === version)!;
  return {
    version: row.version as string,
    commit: (row.commit as string | null) ?? null,
    run_id: (row.runId as number | null) ?? null,
    ran_at: (row.ranAt as string | null) ?? null,
    gate_seconds: (row.gateSeconds as number | null) ?? null,
    checks: (row.checks as GateCard['checks']) ?? null,
    suites:
      (
        row.suites as
          { id: string; passed: number; failed: number; seconds: number; carried?: string }[] | null
      )?.map((suite) => ({ ...suite, carried: suite.carried ?? null })) ?? null,
    record_sha256: (row.recordSha256 as string | null) ?? null,
    review: (row.review as GateCard['review']) ?? null,
    ratchet: (row.ratchet as GateCard['ratchet']) ?? null,
    coverage: (row.coverage as GateCard['coverage']) ?? null,
    attested: (row.attested as boolean | null) ?? null,
  };
}

const NOW = Date.parse('2026-12-30T18:00:00Z');

describe('a release report card, from its own record', () => {
  it('draws one line a report item, thirteen today, a carried pass dashed and never ticked', () => {
    const lines = reportLines(GATES, cardOf('1.0.5.430'));
    expect(lines).toHaveLength(13);
    const carried = lines.find((line) => line.item.name === '.NET tests again')!;
    expect(carried).toMatchObject({ mark: 'carried', value: 'carried from 1.0.5.429' });
    expect(lines.find((line) => line.item.name === '.NET format')).toMatchObject({
      mark: 'none',
      value: 'not run',
    });
    expect(lines.find((line) => line.item.name === 'CodeRabbit')).toMatchObject({
      mark: 'ok',
      value: '0 critical, 0 major, 1 minor',
    });
    expect(summaryOf(cardOf('1.0.5.430'))).toContain('carried from 1.0.5.429');
  });

  it('never draws a record with a failure green, and says so in its chip and its proof', () => {
    const card = cardOf('1.0.4.122');
    const failed = reportLines(GATES, card).filter((line) => line.mark === 'red');
    expect(failed.map((line) => line.value)).toEqual(['1 failed']);
    expect(chipsOf(card)[0]).toMatchObject({ tone: 'warn' });
    expect(proofOf(card, NOW).steps[0]!.mark).toBe('warn');
  });

  it('says a release with no record of its own so, and one from before GitHub was checked on the laptop', () => {
    const none = cardOf('1.0.3.65');
    expect(reportLines(GATES, none).filter((line) => line.mark === 'ok')).toHaveLength(0);
    expect(chipsOf(none)[0]!.words).toBe('No record of its own');
    expect(summaryOf(cardOf('1.0.3.100'))).toContain(
      'Checked on my laptop, before the gate moved to GitHub.'
    );
    expect(
      reportLines(GATES, cardOf('1.0.3.100')).find((line) => line.item.name === 'Quality ratchet')
    ).toMatchObject({
      mark: 'notyet',
      value: 'Not in place yet',
    });
  });

  it('proves a release three ways: the record, the run (gone after 90 days) and a signed proof only where one was made', () => {
    const proof = proofOf(cardOf('1.0.5.429'), NOW);
    expect(proof.steps.map((step) => step.mark)).toEqual(['ok', 'ok', 'none']);
    expect(proof.steps[1]!.words).toContain('90 days');
    expect(proof.steps[2]!.words).toBe('Not made for this release. It cannot be added afterwards.');
    expect(proof.command).toBe('git show 35cfd15:data/test-results.json');
    const later = proofOf(cardOf('1.0.5.429'), NOW + 120 * 86_400_000);
    expect(later.steps[1]!.words).toContain('GitHub has deleted the page');
    expect(proofOf({ ...cardOf('1.0.5.429'), attested: null }, NOW).steps[2]!.words).toBe(
      'Read at the next release.'
    );
    expect(proofOf({ ...cardOf('1.0.5.429'), attested: true }, NOW).command).toContain(
      'gh attestation verify'
    );
  });
});

describe('a stopped run, from its log', () => {
  const stop = {
    run: 1,
    version: '1.0.5.433',
    at: '2026-12-30T05:26:12Z',
    failed: ['cosmos', 'dotnet'],
  };

  it('names what failed, the rest as not named, and promote as never run', () => {
    const { rows, failed } = stopLines(GATES, stop);
    expect(failed).toBe(2);
    expect(rows.map((row) => [row.name, row.value])).toEqual([
      ['Traffic cop', 'passed'],
      ['Cosmos DB', 'Failed'],
      ['.NET', 'Failed'],
      ['Every other check', 'Not named in the log'],
      ['Promote to main', 'Never ran'],
    ]);
  });

  it('draws the cop dashed before it came, a stop by promote as refused, and a log that names nothing as such', () => {
    const early = stopLines(GATES, { ...stop, version: '1.0.4.100' }).rows[0]!;
    expect(early).toMatchObject({ mark: 'notyet', value: 'Not in place yet' });
    const promote = stopLines(GATES, { ...stop, failed: ['promote'] }).rows;
    expect(promote.at(-1)).toMatchObject({ mark: 'red', value: 'Refused' });
    const unnamed = stopLines(GATES, { ...stop, failed: [] }).rows;
    expect(unnamed.map((row) => row.name)).toEqual([
      'Traffic cop',
      'Which check',
      'Promote to main',
    ]);
    expect(stopLines(GATES, { ...stop, failed: ['browser 1 of 2'] }).rows[1]!.name).toBe(
      'Browser tests, part 1'
    );
  });
});

describe('the Gates tab, from an answer', () => {
  const squares = (cards.rows as { suites: { failed: number }[] | null; runId: number | null }[])
    .map((row) =>
      row.suites === null ? 'n' : row.suites.some((s) => s.failed > 0) ? 'f' : row.runId ? 'r' : 'o'
    )
    .join('');

  it('counts a square for every release in the data, and its legend adds up to them', () => {
    const kinds = squaresOf(squares);
    expect(squares).toHaveLength(cards.rows.length);
    expect(kinds.reduce((sum, kind) => sum + kind.count, 0)).toBe(cards.rows.length);
    expect(kinds.find((kind) => kind.kind === 'f')!.count).toBe(1);
    expect(kinds.find((kind) => kind.kind === 'n')!.count).toBe(1);
  });

  it('words a release row with what ran and what was carried apart', () => {
    expect(releaseLine(cardOf('1.0.5.434'))).toBe(
      '5,351 ran, 0 failed · 3,508 carried from 1.0.5.433'
    );
    expect(releaseLine(cardOf('1.0.3.65'))).toBe('No record of its own');
  });

  it('reads each gate stop count from the jobs it owns and words the rest', () => {
    const answer = {
      rows: [cardOf('1.0.5.434'), cardOf('1.0.5.433')],
      stops: {
        count: 121,
        since: '2026-10-14T16:03:20Z',
        by_job: { dotnet: 34, browser: 21 },
        unnamed: 44,
        weeks: [],
        latest: [],
      },
      review: { held: 0 },
      counts: { releases: 747, with_record: 746 },
      ratchet: { in_a_row: 434 },
      pages: null,
    } as unknown as Parameters<typeof figuresOf>[0];
    const gate = (id: string) => GATES.find((one) => one.id === id)!;
    expect(stopsOf(gate('dotnet'), answer)).toMatchObject({
      count: '34',
      words: 'runs stopped',
      red: true,
    });
    expect(stopsOf(gate('browser'), answer).count).toBe('21');
    expect(stopsOf(gate('ratchet'), answer)).toMatchObject({
      count: '-',
      words: 'counted under Front end',
    });
    expect(stopsOf(gate('coderabbit'), answer)).toMatchObject({
      count: '0',
      words: 'held: no critical yet',
    });
    expect(stopsOf(gate('cop'), answer)).toMatchObject({ count: '-', words: 'no stop logged' });
    expect(latestOf(gate('cosmos'), answer)).toMatchObject({
      title: '12 passed',
      sub: '3,508 carried from 1.0.5.433',
    });
    expect(latestOf(gate('preflight'), answer)).toMatchObject({
      mark: 'none',
      title: 'No reading',
    });
    expect(latestOf(gate('site'), answer)).toMatchObject({ title: '95.1% and 85.9%' });
    expect(figuresOf(answer).map(([figure]) => figure)).toEqual(['121', '747', '434', '5,351']);
    expect(figuresOf(answer)[0]![1]).toBe('runs the gate stopped since 14 October');
    expect(roseLine([{ key: 'react_files_without_header', rises: 9, last_rise: '1.0.5.0' }])).toBe(
      '* The only one that ever went up: React files with no header, 9 times, the last at 1.0.5.0.'
    );
  });
});

describe('the releases read and the rest of the tab words', () => {
  it('asks the route for exactly the parts it names', async () => {
    const { releasesFrom, releasesUrl } = await import('./releases');
    expect(releasesUrl()).toBe('/api/factory/releases');
    expect(releasesUrl({ before: '1.0.5.400', count: 20 })).toBe(
      '/api/factory/releases?before=1.0.5.400&count=20'
    );
    expect(releasesUrl({ release: '1.0.5.429' })).toBe('/api/factory/releases?release=1.0.5.429');
    expect(releasesUrl({ run: 52686692456 })).toBe('/api/factory/releases?run=52686692456');
    expect(releasesFrom(null)).toBeNull();
    expect(releasesFrom({ rows: [] })).toBeNull();
    const shaped = { rows: [], gates: [], squares: '', counts: {}, stops: {} };
    expect(releasesFrom(shaped)).toBe(shaped);
  });

  it('words each kind of latest result on the tab, and never ticks what did not pass', async () => {
    const { latestOf, numberName, orderedNumbers, roseLine, tabMark } = await import('./gateTab');
    const gate = (id: string) => GATES.find((one) => one.id === id)!;
    const answerWith = (card: GateCard) =>
      ({
        rows: [card],
        pages: null,
        review: { held: 0 },
        stops: { by_job: {} },
      }) as unknown as Parameters<typeof latestOf>[1];
    const newest = cardOf('1.0.5.434');
    expect(latestOf(gate('cop'), answerWith(newest))).toMatchObject({
      mark: 'ok',
      title: 'Numbered 1.0.5.434',
    });
    expect(latestOf(gate('shed'), answerWith(newest))).toMatchObject({
      mark: 'ok',
      title: 'Passed',
    });
    expect(latestOf(gate('promote'), answerWith(newest))).toMatchObject({
      mark: 'ok',
      title: 'Moved main',
    });
    expect(latestOf(gate('coderabbit'), answerWith(newest))).toMatchObject({
      mark: 'warn',
      title: 'Not reviewed in time',
    });
    expect(
      latestOf(gate('ratchet'), answerWith({ ...newest, ratchet: { held: 14, of: 15 } }))
    ).toMatchObject({
      mark: 'warn',
      title: '14 of 15 held',
    });
    const failed = cardOf('1.0.4.122');
    expect(latestOf(gate('cosmos'), answerWith(failed))).toMatchObject({
      mark: 'red',
      title: '1 failed',
    });
    expect(latestOf(gate('site'), answerWith({ ...newest, coverage: null }))).toMatchObject({
      mark: 'none',
    });
    expect(latestOf(gate('cop'), answerWith(cardOf('1.0.4.100')))).toMatchObject({
      mark: 'notyet',
    });
    expect(tabMark(gate('preflight'))).toBe('P');
    expect(tabMark(gate('site'))).toBe('10');
    expect(numberName('a_new_number_higher_is_better')).toBe('a new number');
    expect(
      orderedNumbers([
        { key: 'zz_new' },
        { key: 'blocking_waits' },
        { key: 'async_without_cancellation' },
      ]).map((n) => n.key)
    ).toEqual(['async_without_cancellation', 'blocking_waits', 'zz_new']);
    expect(roseLine([])).toBeNull();
    expect(
      roseLine([
        { key: 'blocking_waits', rises: 1, last_rise: '1.0.4.200' },
        { key: 'files_over_300', rises: 2, last_rise: '1.0.4.300' },
      ])
    ).toBe(
      '* The ones that ever went up: Blocking waits, once, the last at 1.0.4.200; Files over 300 lines, 2 times, the last at 1.0.4.300.'
    );
  });

  it('judges each report line kind, a gate added after the release not in place, a retired one gone', () => {
    const card = cardOf('1.0.5.429');
    const later = GATES.map((gate) =>
      gate.id === 'browser' ? { ...gate, since: '9.9.9.9' } : gate
    );
    expect(
      reportLines(later, card).find((line) => line.item.name === 'Browser tests')
    ).toMatchObject({ mark: 'notyet' });
    const retired = GATES.map((gate) =>
      gate.id === 'coderabbit' ? { ...gate, retired: '1.0.5.0' } : gate
    );
    expect(reportLines(retired, card)).toHaveLength(12);
    const critical = {
      ...card,
      review: { said: 'reviewed', critical: 1, major: 0, minor: 0, trivial: 0 },
    };
    expect(
      reportLines(GATES, critical).find((line) => line.item.name === 'CodeRabbit')
    ).toMatchObject({ mark: 'red' });
    expect(
      reportLines(GATES, { ...card, coverage: null }).find((line) => line.item.reads === 'coverage')
    ).toMatchObject({
      mark: 'none',
      value: 'no reading yet',
    });
    const badCheck = {
      ...card,
      checks: card.checks!.map((check) =>
        check.name === 'oxlint' ? { ...check, passed: false } : check
      ),
    };
    expect(
      reportLines(GATES, badCheck).find((line) => line.item.name === 'Format, lint and types')
    ).toMatchObject({
      mark: 'red',
      value: 'Failed',
    });
    expect(
      chipsOf({
        ...card,
        review: { said: 'reviewed', critical: 0, major: 0, minor: 0, trivial: 0 },
      })[1]
    ).toMatchObject({
      tone: 'ok',
    });
    expect(chipsOf({ ...card, review: null })).toHaveLength(1);
    expect(summaryOf(card)).toBe('8,800 ran, 0 failed. 10 min 19 s in the gate.');
    expect(proofOf({ ...card, run_id: null }, NOW).steps[1]!.words).toContain(
      'Releases name their run from 1.0.5.88 on.'
    );
    expect(proofOf(cardOf('1.0.3.100'), NOW).steps[1]!.words).toContain('laptop');
    expect(proofOf({ ...card, commit: null }, NOW).command).toBeNull();
  });
});

describe('the tabs and the words at the edges of the record', () => {
  it('marks the tab shown among the three, each a link to its own address', async () => {
    const { factoryTabs } = await import('./factory');
    expect(factoryTabs('gates')).toEqual([
      { label: 'Live', query: '', current: false },
      { label: 'History', query: 'tab=history', current: false },
      { label: 'Gates', query: 'tab=gates', current: true },
    ]);
    expect(
      factoryTabs('live')
        .filter((tab) => tab.current)
        .map((tab) => tab.label)
    ).toEqual(['Live']);
  });

  it('words an empty record, a quiet list of stops and a failed release row plainly', async () => {
    const { dayMonthOf, figuresOf, releaseLine, squaresOf } = await import('./gateTab');
    expect(dayMonthOf('2026-10-14T16:03:20Z')).toBe('14 October');
    expect(squaresOf('').every((kind) => kind.count === 0)).toBe(true);
    expect(releaseLine(cardOf('1.0.4.122'))).toContain('1 failed');
    const quiet = {
      rows: [],
      stops: { count: 0, since: null, by_job: {}, unnamed: 0, weeks: [], latest: [] },
      counts: { releases: 0, with_record: 0 },
      ratchet: { in_a_row: 0 },
    } as unknown as Parameters<typeof figuresOf>[0];
    expect(figuresOf(quiet)).toEqual([
      ['0', 'runs the gate stopped'],
      ['0', 'releases, 0 with their test record'],
      ['0', 'releases in a row, no quality number got worse'],
      ['0', 'tests run on the latest release, 0 failed'],
    ]);
  });
});
