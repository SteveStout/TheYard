import { describe, expect, it } from 'vitest';
import {
  factoryAnswerFrom,
  placeOf,
  queryOf,
  type FactoryEntry,
  type FactoryState,
  type FactoryView,
} from './factory';
import { filterFactory, NO_FACTORY_FILTER, type FactoryFilter } from './factoryFilter';
import {
  artOf,
  bandLine,
  clockOf,
  countLine,
  countOf,
  dayClockOf,
  dayCount,
  failedWords,
  lengthOf,
  longDayOf,
  planWords,
  reviewBadge,
  shipLine,
  stagesDone,
  stagesOf,
  stampOf,
  stateWords,
  stoppedDayLine,
  stripWords,
  testsLine,
  unlistedDayLine,
  unlistedLine,
  versionsOf,
} from './factoryWords';

/**
 * The factory's states, case by case (ADR: The software factory is a page of its own): every state's words, stages
 * and ring, every review's badge, every count line at none, one and many, the filter's every status, and the address
 * and the answer's shape at their edges. Every name is made up.
 */
const entry = (over: Partial<FactoryEntry> = {}): FactoryEntry => ({
  key: 'fedcba987654',
  title: 'Example docs search',
  area: 'Docs',
  note: null,
  state: 'building',
  version: null,
  landed_at: null,
  review: null,
  tests: null,
  lines: null,
  live_seconds: null,
  commit: null,
  metric: null,
  model: null,
  queued_at: null,
  started_at: null,
  finished_at: null,
  step: null,
  steps: null,
  attempt: 1,
  failed: [],
  ...over,
});

const view = (over: Partial<FactoryView> = {}): FactoryView => ({
  window: '7d',
  as_of: '2026-12-29T20:58:00Z',
  reading_at: '2026-12-29T20:58:00Z',
  quiet: false,
  private_running: 0,
  running: [],
  figures: { today: 0, week: 0, tests: null, stopped: 0 },
  cards: [],
  versions: 0,
  unlisted_today: 0,
  days: [],
  last_listed: null,
  ...over,
});

const marks = (state: FactoryState) => stagesOf(entry({ state })).map((stage) => stage.mark);

describe('every state of a lane', () => {
  it.each<[FactoryState, string]>([
    ['queued', 'Queued'],
    ['building', 'Building now'],
    ['gate', 'In the gate'],
    ['stopped', 'Stopped by the gate'],
    ['live', 'Shipped'],
    ['ended', 'Ended'],
  ])('words %s as %s', (state, words) => {
    expect(stateWords(entry({ state }))).toBe(words);
  });

  it.each<[FactoryState, string[], number]>([
    ['queued', ['now', 'next', 'next', 'next'], 0],
    ['building', ['done', 'now', 'next', 'next'], 1],
    ['gate', ['done', 'done', 'now', 'next'], 2],
    ['stopped', ['done', 'done', 'stop', 'next'], 2],
    ['ended', ['done', 'done', 'stop', 'next'], 2],
    ['live', ['done', 'done', 'done', 'done'], 4],
  ])('marks the stages of a %s lane and counts the ones done', (state, expected, done) => {
    expect(marks(state)).toEqual(expected);
    expect(stagesDone(entry({ state }))).toBe(done);
  });

  it('names the four stages in order, whatever the state', () => {
    for (const state of ['queued', 'building', 'gate', 'stopped', 'live', 'ended'] as const)
      expect(stagesOf(entry({ state })).map((stage) => stage.name)).toEqual([
        'Queued',
        'Building',
        'In the gate',
        'Live',
      ]);
  });

  it('says Claude writes the code until the gate, and wrote it after', () => {
    expect(stagesOf(entry({ state: 'building' }))[1].note).toBe(
      'Claude writes the code and its tests'
    );
    expect(stagesOf(entry({ state: 'gate' }))[1].note).toBe('Claude wrote the code and its tests');
  });

  it("words the gate stage for each state, and the live stage by the lane's version", () => {
    const gate = (over: Partial<FactoryEntry>) => stagesOf(entry(over))[2].note;
    expect(gate({ state: 'building' })).toBe('The full test suite, then CodeRabbit when it can');
    expect(gate({ state: 'gate' })).toBe('The full test suite is running. Nothing is live yet.');
    expect(gate({ state: 'ended' })).toBe('It ended without a version. Nothing shipped.');
    expect(gate({ state: 'stopped', failed: ['dotnet'] })).toBe(
      'The dotnet job failed. Nothing shipped; the lane goes back to Building for its fix.'
    );
    expect(gate({ state: 'live', tests: 8417, review: 'reviewed' })).toBe(
      '8,417 tests passing. CodeRabbit reviewed it.'
    );
    expect(gate({ state: 'live', tests: null, review: 'rate_limited' })).toBe(
      'The full test suite passed. CodeRabbit was rate limited and did not review it.'
    );
    expect(gate({ state: 'live', tests: 0, review: 'not_reviewed' })).toBe(
      'The full test suite passed. CodeRabbit did not finish a review in time.'
    );
    expect(stagesOf(entry({ version: '9.0.0.1' }))[3].note).toBe('Version 9.0.0.1');
    expect(stagesOf(entry())[3].note).toBe('A version number, and on this site');
  });

  it("says the plan's step only when both its numbers are known", () => {
    expect(planWords(entry({ step: 0, steps: 4 }))).toBe('step 0 of 4');
    expect(planWords(entry({ step: 3, steps: null }))).toBeNull();
    expect(planWords(entry({ step: null, steps: 4 }))).toBeNull();
  });
});

describe('the band and the card in words', () => {
  const started = '2026-12-29T20:00:00Z';
  const clock = Date.parse('2026-12-29T20:42:00Z');

  it('names Claude when the model is not known, and leaves out what the lane did not report', () => {
    expect(bandLine(entry(), clock)).toEqual([{ text: 'Claude', bold: false }]);
    const line = bandLine(entry({ model: 'Claude Opus 5.5', started_at: started }), clock);
    expect(line.map((part) => part.text)).toEqual(['Claude Opus 5.5', 'started 2:00 PM', '42 min']);
    expect(line.filter((part) => part.bold).map((part) => part.text)).toEqual(['42 min']);
  });

  it.each<[number, string]>([
    [0, 'under a minute'],
    [59_000, 'under a minute'],
    [60_000, '1 min'],
    [59 * 60_000, '59 min'],
    [60 * 60_000, '1 h 0 min'],
    [112 * 60_000, '1 h 52 min'],
    [25 * 60 * 60_000, '25 h 0 min'],
  ])('says %i ms as %s', (ms, words) => {
    expect(lengthOf(ms)).toBe(words);
  });

  it.each<[Partial<FactoryEntry>, string]>([
    [{ live_seconds: 30 }, 'Pushed to live in 1 min'],
    [{ live_seconds: 600 }, 'Pushed to live in 10 min'],
    [{ live_seconds: 0, lines: 1234 }, '1,234 lines changed'],
    [{ live_seconds: null, lines: 0 }, 'Passed the full test suite'],
    [{}, 'Passed the full test suite'],
  ])("writes a card's first footer line for %o", (over, words) => {
    expect(shipLine(entry(over))).toBe(words);
  });

  it('counts tests on the second footer line, and says the newest just landed before its count', () => {
    expect(testsLine(entry({ tests: 12_345 }), false)).toBe('12,345 tests passing');
    expect(testsLine(entry({ tests: 0 }), true)).toBe('just landed');
    expect(testsLine(entry(), false)).toBe('Full suite green');
  });

  it('gives every area a drawing', () => {
    const areas = ['Search', 'Blog', 'Speed', 'Design', 'Docs', 'Tests', 'Admin', 'Other', 'Nope'];
    for (const area of areas) expect(typeof artOf(area)).toBe('string');
    expect(artOf('Tests')).toBe(artOf('Docs'));
    expect(artOf('Admin')).toBe(artOf('Other'));
  });

  it.each([
    ['reviewed', false, 'CodeRabbit reviewed', 'ok'],
    ['rate_limited', false, 'Rate limited', 'no'],
    ['not_reviewed', false, 'Not reviewed by CodeRabbit', 'no'],
    ['not_reviewed', true, 'Not reviewed', 'no'],
    [null, false, 'Not reviewed by CodeRabbit', 'no'],
  ] as const)('badges a %s review (short %s) as %s', (review, short, words, tone) => {
    expect(reviewBadge(review, short)).toEqual({ words, tone });
  });

  it('names at most three failed jobs', () => {
    expect(failedWords({ failed: ['a', 'b', 'c', 'd'] })).toBe('The a, b, c jobs failed.');
    expect(failedWords({ failed: ['browser 1 of 2'] })).toBe('The browser 1 of 2 job failed.');
    expect(failedWords({ failed: [] })).toBe('A check in the gate failed.');
  });
});

describe('the count lines at none, one and many', () => {
  it('counts versions', () => {
    expect(versionsOf(0)).toBe('0 versions');
    expect(versionsOf(1)).toBe('1 version');
    expect(versionsOf(1200)).toBe('1,200 versions');
    expect(countOf(1_234_567)).toBe('1,234,567');
  });

  it('writes the unlisted line under the cards', () => {
    expect(unlistedLine(-1)).toBe('Nothing else shipped today.');
    expect(unlistedLine(0)).toBe('Nothing else shipped today.');
    expect(unlistedLine(1)).toBe('1 more version shipped today that is not listed here.');
    expect(unlistedLine(1500)).toBe('1,500 more versions shipped today that are not listed here.');
  });

  it("writes a day's small line, with stopped runs only when there are some", () => {
    expect(dayCount(0, 0)).toBe('0 versions');
    expect(dayCount(1, 1)).toBe('1 version · 1 run stopped');
    expect(dayCount(4, 3)).toBe('4 versions · 3 runs stopped');
  });

  it("writes a day's count lines for unlisted work", () => {
    expect(unlistedDayLine(1)).toBe('1 more version shipped, not listed here.');
    expect(unlistedDayLine(2)).toBe('2 more versions shipped, not listed here.');
    expect(stoppedDayLine(2)).toBe(
      '2 gate runs on unlisted work were stopped. Nothing shipped from them.'
    );
  });

  it('writes the count line on the clock the answer was built at', () => {
    expect(countLine(1, view({ versions: 1 }))).toBe(
      '1 of 1 version shown · as of 2:58 PM Central'
    );
    expect(countLine(0, view())).toBe('0 of 0 versions shown · as of 2:58 PM Central');
  });
});

describe('the home strip in every state', () => {
  const last = entry({ state: 'live', version: '9.0.0.4', landed_at: '2026-12-29T19:06:00Z' });

  it('says nothing before the first answer', () => {
    expect(stripWords(null)).toBeNull();
  });

  it('says it is building while a lane runs and the server reports', () => {
    expect(stripWords(view({ running: [entry()] }))).toEqual({
      rest: '. It is building this site right now.',
      go: 'Watch →',
    });
  });

  it('says what shipped last when the server is quiet, even with a lane running', () => {
    expect(stripWords(view({ running: [entry()], quiet: true, last_listed: last }))).toEqual({
      rest: '. Last shipped 9.0.0.4 at 1:06 PM.',
      go: 'See it →',
    });
  });

  it('ends its sentence plainly when nothing is listed or the last has no time', () => {
    expect(stripWords(view())).toEqual({ rest: '.', go: 'See it →' });
    expect(stripWords(view({ last_listed: { ...last, landed_at: null } }))).toEqual({
      rest: '.',
      go: 'See it →',
    });
  });
});

describe('the filter in every status', () => {
  const shipped = entry({ key: '9.0.0.1', state: 'live', version: '9.0.0.1', review: 'reviewed' });
  const ended = entry({ key: '9.0.0.2', state: 'ended', landed_at: '2026-12-28T10:00:00Z' });
  const building = entry({ key: 'aaaaaa', state: 'building', started_at: '2026-12-29T10:00:00Z' });
  const gate = entry({ key: 'bbbbbb', state: 'gate', started_at: '2026-12-29T11:00:00Z' });
  const stopped = entry({ key: 'cccccc', state: 'stopped', started_at: '2026-12-29T09:00:00Z' });
  const queued = entry({ key: 'dddddd', state: 'queued' });
  const lanes = [building, gate, stopped, queued];
  const keysOf = (filter: Partial<FactoryFilter>) =>
    filterFactory([shipped, ended], lanes, { ...NO_FACTORY_FILTER, ...filter }).map(
      (each) => each.key
    );

  it('shows every status under Any, newest first, and only what finished under Shipped', () => {
    expect(keysOf({})).toEqual(['bbbbbb', 'aaaaaa', 'cccccc', '9.0.0.2', 'dddddd', '9.0.0.1']);
    expect(keysOf({ status: 'live' })).toEqual(['9.0.0.2', '9.0.0.1']);
  });

  it('shows the lanes at work under Building, newest first, and not the stopped one', () => {
    expect(keysOf({ status: 'building' })).toEqual(['bbbbbb', 'aaaaaa', 'dddddd']);
  });

  it('shows only the stopped lane under Stopped', () => {
    expect(keysOf({ status: 'stopped' })).toEqual(['cccccc']);
  });

  it('reads a lane with no review as not reviewed', () => {
    expect(keysOf({ status: 'live', review: 'not_reviewed' })).toEqual(['9.0.0.2']);
    expect(keysOf({ review: 'reviewed' })).toEqual(['9.0.0.1']);
  });

  it('searches without case or the spaces around it, and finds nothing for a stranger', () => {
    expect(keysOf({ status: 'live', q: '  EXAMPLE docs ' })).toEqual(['9.0.0.2', '9.0.0.1']);
    expect(keysOf({ q: '9.0.0.1' })).toEqual(['9.0.0.1']);
    expect(keysOf({ q: 'nothing like it' })).toEqual([]);
  });

  it('keeps an area it is asked for and none other', () => {
    expect(keysOf({ status: 'live', area: 'Docs' })).toEqual(['9.0.0.2', '9.0.0.1']);
    expect(keysOf({ area: 'Blog' })).toEqual([]);
  });

  it('sorts a card with no live time last when sorting by fastest', () => {
    const quick = entry({ key: 'q', state: 'live', live_seconds: 60 });
    const slow = entry({ key: 's', state: 'live', live_seconds: 6000 });
    const none = entry({ key: 'n', state: 'live' });
    const sorted = filterFactory([none, slow, quick], [], { ...NO_FACTORY_FILTER, sort: 'fast' });
    expect(sorted.map((each) => each.key)).toEqual(['q', 's', 'n']);
  });

  it('never changes the lists it is handed', () => {
    const cards = [shipped, ended];
    filterFactory(cards, lanes, { ...NO_FACTORY_FILTER, sort: 'old' });
    expect(cards.map((each) => each.key)).toEqual(['9.0.0.1', '9.0.0.2']);
  });
});

describe('the address and the answer at their edges', () => {
  it('takes a lane of forty characters and refuses forty-one', () => {
    expect(placeOf(`lane=${'a'.repeat(40)}`).lane).toBe('a'.repeat(40));
    expect(placeOf(`lane=${'a'.repeat(41)}`).lane).toBeNull();
    expect(placeOf('lane=ABC123').lane).toBeNull();
    expect(placeOf('lane=').lane).toBeNull();
  });

  it('reads every window, and writes the Live tab, which shows the week, as the bare address', () => {
    for (const window of ['7d', '30d', 'all'] as const) {
      expect(placeOf(`tab=history&window=${window}`).window).toBe(window);
      expect(queryOf({ tab: 'live', window, lane: null })).toBe('');
    }
  });

  it('refuses an answer missing any of the lists the page draws', () => {
    const whole = { cards: [], running: [], days: [], figures: {} };
    expect(factoryAnswerFrom('text')).toBeNull();
    expect(factoryAnswerFrom({})).toBeNull();
    for (const missing of Object.keys(whole)) {
      const rest = Object.fromEntries(Object.entries(whole).filter(([key]) => key !== missing));
      expect(factoryAnswerFrom({ view: rest, lane: null })).toBeNull();
    }
  });
});

describe("every time on Central's clock, at its edges", () => {
  it.each([
    ['2026-12-30T05:59:00Z', '11:59 PM', 'Tue 11:59 PM'],
    ['2026-12-30T06:00:00Z', '12:00 AM', 'Wed 12:00 AM'],
    ['2026-12-29T18:00:00Z', '12:00 PM', 'Tue 12:00 PM'],
    ['2026-07-04T17:30:00Z', '12:30 PM', 'Sat 12:30 PM'],
  ])('reads %s as %s', (at, clock, dayClock) => {
    expect(clockOf(at)).toBe(clock);
    expect(dayClockOf(at)).toBe(dayClock);
  });

  it('reads a time given as milliseconds the same as one given as text', () => {
    const at = '2026-12-29T20:56:00Z';
    expect(clockOf(Date.parse(at))).toBe(clockOf(at));
    expect(stampOf(Date.parse(at))).toBe(stampOf(at));
  });

  it('dots the hour on the lane page in the morning and the afternoon', () => {
    expect(stampOf('2026-12-29T15:06:00Z')).toBe('Dec 29, 9:06 a.m. CST');
    expect(stampOf('2026-12-30T05:59:00Z')).toBe('Dec 29, 11:59 p.m. CST');
    expect(longDayOf('2026-12-30T05:59:00Z')).toBe('Tuesday 29 December, 11:59 p.m.');
    expect(longDayOf('2026-12-30T06:01:00Z')).toBe('Wednesday 30 December, 12:01 a.m.');
  });

  it('names daylight time in summer', () => {
    expect(stampOf('2026-07-04T17:30:00Z')).toBe('Jul 4, 12:30 p.m. CDT');
    expect(longDayOf('2026-07-04T17:30:00Z')).toBe('Saturday 4 July, 12:30 p.m.');
  });

  it('counts the band clock across midnight and a whole day', () => {
    const started = '2026-12-29T23:30:00Z';
    const clock = Date.parse('2026-12-30T06:45:00Z');
    const line = bandLine(entry({ started_at: started, model: 'Claude Opus 5.5' }), clock);
    expect(line.map((part) => part.text)).toEqual([
      'Claude Opus 5.5',
      'started 5:30 PM',
      '7 h 15 min',
    ]);
    const behind = bandLine(entry({ started_at: started }), Date.parse(started) - 60_000);
    expect(behind[2].text).toBe('under a minute');
  });
});
