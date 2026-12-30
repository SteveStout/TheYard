import { describe, expect, it } from 'vitest';
import { GATES, compareVersions, gatesOf, lineGates, type Gate, type GateCard } from './gates';
import { isGreen, NO_READING, NOT_YET, stationOf } from './gateStations';
import { andList, jobWords, secondsOf, stopWords, whenOf } from './gateWords';

const gate = (id: string): Gate => GATES.find((one) => one.id === id)!;

/** A release as its card holds it, every pass run here unless named carried. Every number is made up. */
function card(overrides: Partial<GateCard> = {}): GateCard {
  return {
    version: '9.0.5.434',
    commit: null,
    run_id: 7,
    ran_at: '2026-12-30T06:55:04Z',
    gate_seconds: 1960,
    checks: [
      { name: 'Prettier', passed: true, seconds: 9 },
      { name: 'oxlint', passed: true, seconds: 0 },
      { name: 'TypeScript', passed: true, seconds: 2 },
      { name: 'The SQL project', passed: true, seconds: 8 },
    ],
    suites: [
      { id: 'vitest', passed: 1233, failed: 0, seconds: 21, carried: null },
      { id: 'xunit-sqlite', passed: 3448, failed: 0, seconds: 112, carried: null },
      { id: 'xunit-live', passed: 12, failed: 0, seconds: 20, carried: null },
      { id: 'xunit-cosmos', passed: 3448, failed: 0, seconds: 123, carried: '9.0.5.433' },
      { id: 'browser-sqlite', passed: 658, failed: 0, seconds: 537, carried: null },
      { id: 'browser-cosmos', passed: 60, failed: 0, seconds: 98, carried: '9.0.5.433' },
    ],
    record_sha256: 'ab',
    review: { said: 'not reviewed', critical: 0, major: 0, minor: 0, trivial: 0 },
    ratchet: { held: 15, of: 15 },
    coverage: null,
    attested: null,
    ...overrides,
  };
}

describe('the gate line, read from data/gates.json', () => {
  it('draws the nine stations in their places, AI writes first and Site check last', () => {
    const names = lineGates(GATES).map((one) => one.name);
    expect(names).toEqual([
      'AI writes',
      'Traffic cop',
      '.NET',
      'Cosmos DB',
      'Front end',
      'Browser',
      'Quality ratchet',
      'CodeRabbit',
      'Site check',
    ]);
  });

  it('takes a gate added later in its place, and dashes it on a release older than its first version', () => {
    const rows = GATES.map((one) => ({ ...one }));
    const added: Gate = {
      ...gate('browser'),
      id: 'extra',
      name: 'Extra check',
      line: 7,
      since: '9.0.5.500',
      items: [{ at: 99, name: 'Extra', note: '', checks: [], suite: 'extra', reads: null }],
      count: ['extra'],
    };
    const moved = rows.map((one) =>
      one.line !== null && one.line >= 7 ? { ...one, line: one.line + 1 } : one
    );
    const line = lineGates([...moved, added]);
    expect(line.map((one) => one.id)).toContain('extra');
    expect(line[6]!.id).toBe('extra');
    const station = stationOf(added, card());
    expect(station.mark).toBe('notyet');
    expect(station.lines).toEqual([NOT_YET]);
    expect(isGreen(station)).toBe(false);
  });

  it('keeps a retired gate off the line from the version it retired, and on it before', () => {
    const retired = gatesOf([]).concat(
      GATES.map((one) => (one.id === 'coderabbit' ? { ...one, retired: '9.0.6.0' } : one))
    );
    expect(lineGates(retired, '9.0.6.1').map((one) => one.id)).not.toContain('coderabbit');
    expect(lineGates(retired, '9.0.5.9').map((one) => one.id)).toContain('coderabbit');
    expect(compareVersions('9.0.5.10', '9.0.5.9')).toBeGreaterThan(0);
  });
});

describe('a station, judged from the release card', () => {
  it('counts what ran and says what was carried apart, and draws the passes as passed', () => {
    expect(stationOf(gate('dotnet'), card())).toMatchObject({
      mark: 'ok',
      lines: ['3,448 tests'],
      minor: '1 min 52 s',
    });
    expect(stationOf(gate('cosmos'), card())).toMatchObject({
      mark: 'ok',
      lines: ['12 run', '3,508 carried'],
    });
    expect(stationOf(gate('node'), card())).toMatchObject({
      mark: 'ok',
      lines: ['1,233 tests'],
      minor: 'lint, types',
    });
    expect(stationOf(gate('browser'), card())).toMatchObject({
      mark: 'ok',
      lines: ['658 specs'],
      minor: '8 min 57 s',
    });
    expect(stationOf(gate('ratchet'), card())).toMatchObject({
      mark: 'ok',
      lines: ['15 numbers, none worse'],
    });
    expect(stationOf(gate('cop'), card())).toMatchObject({
      mark: 'ok',
      lines: ['one version at a time'],
    });
    expect(stationOf(gate('ai'), card())).toMatchObject({ mark: 'author', lines: ['Claude'] });
  });

  it('never draws a record with a failure green', () => {
    const failed = card({
      suites: card().suites!.map((suite) =>
        suite.id === 'xunit-cosmos' ? { ...suite, failed: 1, carried: null } : suite
      ),
    });
    const station = stationOf(gate('cosmos'), failed);
    expect(station.mark).toBe('red');
    expect(station.lines).toEqual(['1 failed']);
    expect(isGreen(station)).toBe(false);
    const check = card({ checks: [{ name: 'oxlint', passed: false, seconds: 1 }] });
    expect(isGreen(stationOf(gate('node'), check))).toBe(false);
  });

  it('dashes a station whose every pass was carried, and one with nothing to read', () => {
    const carried = card({
      suites: card().suites!.map((suite) =>
        suite.id === 'xunit-live' ? { ...suite, carried: '9.0.5.433' } : suite
      ),
    });
    expect(stationOf(gate('cosmos'), carried)).toMatchObject({
      mark: 'carried',
      lines: ['carried from 9.0.5.433'],
    });
    expect(stationOf(gate('dotnet'), null)).toMatchObject({ mark: 'none', lines: [NO_READING] });
    expect(stationOf(gate('preflight'), card())).toMatchObject({
      mark: 'none',
      lines: [NO_READING],
    });
    expect(stationOf(gate('site'), card(), null)).toMatchObject({
      mark: 'none',
      lines: [NO_READING],
    });
    expect(stationOf(gate('ratchet'), card({ ratchet: null }))).toMatchObject({ mark: 'none' });
    expect(stationOf(gate('coderabbit'), card({ review: null }))).toMatchObject({ mark: 'none' });
    expect(stationOf(gate('cop'), card({ run_id: null }))).toMatchObject({ mark: 'none' });
    const early = card({ version: '9.0.4.100' });
    expect(stationOf({ ...gate('cop'), since: '9.0.5.99' }, early)).toMatchObject({
      mark: 'notyet',
    });
  });

  it('says how the review went, and a critical finding is a failure', () => {
    expect(stationOf(gate('coderabbit'), card())).toMatchObject({
      mark: 'warn',
      lines: ['not reviewed in time'],
    });
    const limited = card({
      review: { said: 'rate limited', critical: 0, major: 0, minor: 0, trivial: 0 },
    });
    expect(stationOf(gate('coderabbit'), limited)).toMatchObject({
      mark: 'warn',
      lines: ['rate limited, no review'],
    });
    const read = card({
      review: { said: 'reviewed', critical: 0, major: 2, minor: 1, trivial: 0 },
    });
    expect(stationOf(gate('coderabbit'), read)).toMatchObject({ mark: 'ok', lines: ['reviewed'] });
    const critical = card({
      review: { said: 'reviewed', critical: 1, major: 0, minor: 0, trivial: 0 },
    });
    expect(stationOf(gate('coderabbit'), critical).mark).toBe('red');
  });

  it('reads the every-page sweep for the Site check and a number that got worse as a warning', () => {
    const pages = { up: 252, checked: 252, at: '2026-12-30T07:02:00Z' };
    expect(stationOf(gate('site'), card(), pages)).toMatchObject({
      mark: 'ok',
      lines: ['252 of 252 pages up'],
    });
    expect(stationOf(gate('site'), card(), { ...pages, up: 250 }).mark).toBe('red');
    expect(stationOf(gate('ratchet'), card({ ratchet: { held: 14, of: 15 } }))).toMatchObject({
      mark: 'warn',
      lines: ['14 of 15 held'],
    });
  });
});

describe('the gate line words', () => {
  it('words a gate time and a release time on Central clock', () => {
    expect(secondsOf(57)).toBe('57 s');
    expect(secondsOf(112)).toBe('1 min 52 s');
    expect(secondsOf(1960)).toBe('32 min 40 s');
    expect(secondsOf(605)).toBe('10 min 5 s');
    expect(secondsOf(3840)).toBe('1 h 4 min');
    expect(whenOf('2026-12-30T06:55:04Z')).toBe('Wed 12/30, 12:55 AM');
  });

  it('names a stopped run by the gates that own its failed jobs, or says the log names none', () => {
    expect(jobWords(GATES, 'browser 1 of 2')).toBe('browser tests, part 1');
    expect(jobWords(GATES, 'cosmos')).toBe('Cosmos DB');
    expect(andList(['Cosmos DB', '.NET', 'Front end'])).toBe('Cosmos DB, .NET and Front end');
    const stop = {
      run: 1,
      version: '9.0.5.433',
      at: '2026-12-30T05:26:00Z',
      failed: ['cosmos', 'dotnet'],
    };
    expect(stopWords(GATES, stop)).toBe(
      'The gate turned back a run at Cosmos DB and .NET. Nothing shipped.'
    );
    expect(stopWords(GATES, { ...stop, failed: [] })).toBe(
      'The gate turned back a run. The log names no check. Nothing shipped.'
    );
  });
});

describe('the gate words for times, jobs and stops', () => {
  it('reads an afternoon on Central clock and a count with its commas', async () => {
    const { numberOf, stoppedWords } = await import('./gateWords');
    expect(whenOf('2026-12-29T22:58:00Z')).toBe('Tue 12/29, 4:58 PM');
    expect(whenOf('2026-07-04T15:00:00Z')).toBe('Sat 7/4, 10:00 AM');
    expect(numberOf(8851)).toBe('8,851');
    const stop = {
      run: 9,
      version: '9.0.5.9',
      at: '2026-12-29T22:58:00Z',
      failed: ['browser 2 of 2', 'promote'],
    };
    expect(stoppedWords(GATES, stop)).toBe('Stopped at browser tests, part 2, Promote');
    expect(stoppedWords(GATES, { ...stop, failed: [] })).toBe('Stopped; the log names no check');
  });

  it('names a job no gate owns by its own name, and a list of one or two plainly', async () => {
    const { gateOfJob } = await import('./gateWords');
    expect(gateOfJob(GATES, 'a job nobody owns')).toBeNull();
    expect(gateOfJob(GATES, 'browser 2 of 2')!.id).toBe('browser');
    expect(jobWords(GATES, 'a job nobody owns')).toBe('a job nobody owns');
    expect(andList([])).toBe('');
    expect(andList(['.NET'])).toBe('.NET');
    expect(andList(['.NET', 'Cosmos DB'])).toBe('.NET and Cosmos DB');
  });

  it('keeps every gate the file lists with a record, a reading and its report lines in order', () => {
    expect(GATES.length).toBeGreaterThanOrEqual(12);
    for (const one of GATES) {
      expect(one.record).toMatch(/^adr-/);
      expect(['tests', 'cop', 'ratchet', 'review', 'pages', 'author', 'landed', 'none']).toContain(
        one.reading
      );
      expect(one.items.map((item) => item.at)).toEqual(
        [...one.items.map((item) => item.at)].sort((a, b) => a - b)
      );
    }
    const lines = GATES.flatMap((one) => one.items.map((item) => item.at));
    expect(new Set(lines).size).toBe(lines.length);
  });
});
