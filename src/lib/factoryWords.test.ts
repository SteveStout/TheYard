import { describe, expect, it } from 'vitest';
import type { FactoryEntry, FactoryView } from './factory';
import {
  artOf,
  bandLine,
  clockOf,
  countLine,
  dayClockOf,
  dayCount,
  failedWords,
  lengthOf,
  longDayOf,
  reviewBadge,
  shipLine,
  stagesDone,
  stagesOf,
  stampOf,
  stoppedDayLine,
  stripWords,
  testsLine,
  unlistedDayLine,
  unlistedLine,
} from './factoryWords';

const entry = (over: Partial<FactoryEntry> = {}): FactoryEntry => ({
  key: 'abc123def456',
  title: 'Example search page',
  area: 'Search',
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
  model: 'Claude Opus 5.5',
  queued_at: null,
  started_at: '2026-12-29T19:06:00Z',
  finished_at: null,
  step: 2,
  steps: 6,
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
  figures: { today: 6, week: 30, tests: 8417, stopped: 2 },
  cards: [],
  versions: 30,
  unlisted_today: 3,
  days: [],
  last_listed: null,
  ...over,
});

describe('the factory in words', () => {
  it("states every time on Central's clock", () => {
    expect(clockOf('2026-12-29T20:56:00Z')).toBe('2:56 PM');
    expect(dayClockOf('2026-12-29T20:56:00Z')).toBe('Tue 2:56 PM');
    expect(stampOf('2026-12-29T19:06:00Z')).toBe('Dec 29, 1:06 p.m. CST');
    expect(longDayOf('2026-12-29T15:06:00Z')).toBe('Tuesday 29 December, 9:06 a.m.');
  });

  it('says a length in hours and minutes, never a countdown', () => {
    expect(lengthOf(112 * 60000)).toBe('1 h 52 min');
    expect(lengthOf(42 * 60000)).toBe('42 min');
    expect(lengthOf(10000)).toBe('under a minute');
    expect(lengthOf(-5)).toBe('under a minute');
  });

  it('gives Tests the Docs drawing, and Admin and Other the head', () => {
    expect(artOf('Tests')).toBe('docs');
    expect(artOf('Docs')).toBe('docs');
    expect(artOf('Admin')).toBe('head');
    expect(artOf('Other')).toBe('head');
    expect(artOf('Speed')).toBe('speed');
  });

  it("words CodeRabbit's three answers", () => {
    expect(reviewBadge('reviewed')).toEqual({ words: 'CodeRabbit reviewed', tone: 'ok' });
    expect(reviewBadge('rate_limited').words).toBe('Rate limited');
    expect(reviewBadge(null).words).toBe('Not reviewed by CodeRabbit');
    expect(reviewBadge('not_reviewed', true).words).toBe('Not reviewed');
  });

  it("writes a card's footer: live time, else lines, else the suite; then tests, else just landed", () => {
    expect(shipLine(entry({ live_seconds: 2535, lines: 483 }))).toBe('Pushed to live in 42 min');
    expect(shipLine(entry({ lines: 1437 }))).toBe('1,437 lines changed');
    expect(shipLine(entry())).toBe('Passed the full test suite');
    expect(testsLine(entry({ tests: 8417 }), false)).toBe('8,417 tests passing');
    expect(testsLine(entry(), true)).toBe('just landed');
  });

  it('marks the four stages by where the lane is', () => {
    expect(stagesOf(entry()).map((stage) => stage.mark)).toEqual(['done', 'now', 'next', 'next']);
    expect(stagesOf(entry({ state: 'gate' })).map((stage) => stage.mark)).toEqual([
      'done',
      'done',
      'now',
      'next',
    ]);
    const stopped = stagesOf(entry({ state: 'stopped', failed: ['browser'] }));
    expect(stopped[2]).toMatchObject({ mark: 'stop' });
    expect(stopped[2].note).toContain('The browser job failed.');
    const live = entry({
      state: 'live',
      version: '1.0.5.422',
      tests: 8417,
      review: 'rate_limited',
    });
    expect(stagesDone(live)).toBe(4);
    expect(stagesOf(live)[3].note).toBe('Version 1.0.5.422');
    expect(stagesOf(live)[2].note).toBe(
      '8,417 tests passing. CodeRabbit was rate limited and did not review it.'
    );
  });

  it('names the failed jobs, or says a check failed when the red is not in the data yet', () => {
    expect(failedWords({ failed: [] })).toBe('A check in the gate failed.');
    expect(failedWords({ failed: ['dotnet', 'browser'] })).toBe('The dotnet, browser jobs failed.');
  });

  it("writes the band's line with the running time bold, read at the clock it is handed", () => {
    const parts = bandLine(entry(), Date.parse('2026-12-29T20:58:00Z'));
    expect(parts.map((part) => part.text).join(' · ')).toBe(
      'Claude Opus 5.5 · started 1:06 PM · 1 h 52 min · step 2 of 6 of its plan'
    );
    expect(parts.filter((part) => part.bold).map((part) => part.text)).toEqual(['1 h 52 min']);
  });

  it('writes the count, unlisted and day lines', () => {
    expect(countLine(6, view())).toBe('6 of 30 versions shown · as of 2:58 PM Central');
    expect(unlistedLine(3)).toBe('3 more versions shipped today that are not listed here.');
    expect(unlistedLine(1)).toBe('1 more version shipped today that is not listed here.');
    expect(unlistedLine(0)).toBe('Nothing else shipped today.');
    expect(dayCount(3, 1)).toBe('3 versions · 1 run stopped');
    expect(dayCount(1, 0)).toBe('1 version');
    expect(unlistedDayLine(6)).toBe('6 more versions shipped, not listed here.');
    expect(stoppedDayLine(1)).toBe(
      '1 gate run on unlisted work was stopped. Nothing shipped from it.'
    );
  });

  it('says on the home strip that it is building, else what shipped last', () => {
    expect(stripWords(null)).toBeNull();
    expect(stripWords(view({ running: [entry()] }))).toEqual({
      rest: '. It is building this site right now.',
      go: 'Watch →',
    });
    const last = entry({ state: 'live', version: '1.0.5.424', landed_at: '2026-12-29T20:56:00Z' });
    expect(stripWords(view({ last_listed: last }))?.rest).toBe(
      '. Last shipped 1.0.5.424 at 2:56 PM.'
    );
    expect(stripWords(view({ running: [entry()], quiet: true, last_listed: last }))?.go).toBe(
      'See it →'
    );
  });
});
