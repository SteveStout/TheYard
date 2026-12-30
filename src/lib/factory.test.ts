import { describe, expect, it } from 'vitest';
import {
  factoryAnswerFrom,
  factoryBusy,
  factoryClock,
  factoryStaleIn,
  factoryUrl,
  placeOf,
  queryOf,
  unlistedAtWork,
  type FactoryAnswer,
  type FactoryView,
} from './factory';
import { pageQueryFrom, readFirstAddress } from '../app/firstAddress';

describe('the factory address', () => {
  it('reads the tab, the window and the lane, and falls back to the Live tab of 7 days', () => {
    expect(placeOf('')).toEqual({
      tab: 'live',
      window: '7d',
      lane: null,
      release: null,
      run: null,
    });
    expect(placeOf('?tab=history&window=30d')).toEqual({
      tab: 'history',
      window: '30d',
      lane: null,
      release: null,
      run: null,
    });
    expect(placeOf('tab=gates').tab).toBe('gates');
    expect(placeOf('release=1.0.5.429').release).toBe('1.0.5.429');
    expect(placeOf('release=1.0.5').release).toBeNull();
    expect(placeOf('run=52686692456').run).toBe('52686692456');
    expect(placeOf('run=12a').run).toBeNull();
    expect(placeOf('window=forever&tab=nope')).toEqual({
      tab: 'live',
      window: '7d',
      lane: null,
      release: null,
      run: null,
    });
    expect(placeOf('lane=1.0.5.422').lane).toBe('1.0.5.422');
    expect(placeOf('lane=832b13a0ab3b').lane).toBe('832b13a0ab3b');
    expect(placeOf('lane=<script>').lane).toBeNull();
  });

  it('writes a place back as the shortest address, and a lane alone', () => {
    expect(queryOf({ tab: 'live', window: '7d', lane: null, release: null, run: null })).toBe('');
    expect(queryOf({ tab: 'history', window: '7d', lane: null, release: null, run: null })).toBe(
      'tab=history'
    );
    const none = { lane: null, release: null, run: null };
    expect(queryOf({ tab: 'history', window: 'all', ...none })).toBe('tab=history&window=all');
    expect(queryOf({ tab: 'history', window: 'all', ...none, lane: 'abc123' })).toBe('lane=abc123');
    expect(queryOf({ tab: 'gates', window: '7d', ...none })).toBe('tab=gates');
    expect(queryOf({ tab: 'live', window: '7d', ...none, release: '1.0.5.429' })).toBe(
      'release=1.0.5.429'
    );
    expect(queryOf({ tab: 'live', window: '7d', ...none, run: '52686692456' })).toBe(
      'run=52686692456'
    );
  });

  it('asks the API for the window and the lane', () => {
    expect(factoryUrl({ window: '7d', lane: null })).toBe('/api/factory?window=7d');
    expect(factoryUrl({ window: 'all', lane: 'abc123' })).toBe(
      '/api/factory?window=all&lane=abc123'
    );
    // The In progress tag's read, which every page makes, asks for the busy part alone.
    expect(factoryUrl({ window: '7d', lane: null }, true)).toBe('/api/factory?window=7d&part=busy');
  });

  it('keeps only its own parts of an address, and opens no inventory under the factory', () => {
    const params = new URLSearchParams('view=factory&tab=history&window=30d&make=Ford&q=x');
    expect(pageQueryFrom(params)).toBe('tab=history&window=30d');
    const first = readFirstAddress('view=factory&lane=1.0.5.422&sort=price');
    expect(first.factory).toBe(true);
    expect(first.inventory).toBe(false);
    expect(first.pageQuery).toBe('lane=1.0.5.422');
  });

  it('draws only from an answer with the shape the page needs', () => {
    expect(factoryAnswerFrom(null)).toBeNull();
    expect(factoryAnswerFrom({ view: { cards: [] } })).toBeNull();
    const whole = { view: { cards: [], running: [], days: [], figures: {} }, lane: null };
    expect(factoryAnswerFrom(whole)).toBe(whole);
  });
});

/** An answer the server built at 21:00:00 UTC from a reading taken 40 seconds before, received at `received`. */
const answer = (over: Partial<FactoryView>, received: number): FactoryAnswer => ({
  view: {
    window: '7d',
    as_of: '2026-12-29T21:00:00Z',
    reading_at: '2026-12-29T20:59:20Z',
    quiet: false,
    private_running: 0,
    running: [],
    figures: { today: 0, week: 0, tests: null, stopped: 0 },
    cards: [],
    versions: 0,
    unlisted_today: 0,
    days: [],
    last_listed: null,
    theyard_running: 1,
    ...over,
  },
  lane: null,
  received_ms: received,
});

describe('the factory clock and the In progress tag', () => {
  // The visitor's clock runs four minutes fast: it read the answer at what it calls 21:04:00.
  const fast = Date.parse('2026-12-29T21:04:00Z');

  it('judges freshness from the server, never from a visitor whose clock is four minutes fast', () => {
    const read = answer({}, fast);
    expect(factoryClock(read, fast)).toEqual({
      serverNow: Date.parse('2026-12-29T21:00:00Z'),
      quiet: false,
    });
    expect(factoryClock(read, fast + 90_000).serverNow).toBe(Date.parse('2026-12-29T21:01:30Z'));
    expect(factoryClock(read, fast + 141_000).quiet).toBe(true);
    expect(factoryStaleIn(read, fast)).toBe(140_000);
    expect(factoryStaleIn(read, fast + 200_000)).toBe(0);
  });

  it('shows the tag only while a lane building this site is at work and the reading is under three minutes old', () => {
    expect(factoryBusy(answer({}, fast), fast)).toBe(true);
    expect(factoryBusy(answer({ theyard_running: 0, private_running: 2 }, fast), fast)).toBe(false);
    expect(factoryBusy(answer({ theyard_running: undefined }, fast), fast)).toBe(false);
    expect(factoryBusy(answer({ reading_at: '2026-12-29T20:56:59Z' }, fast), fast)).toBe(false);
    expect(factoryBusy(answer({ quiet: true }, fast), fast)).toBe(false);
    expect(factoryBusy(answer({}, fast), fast + 200_000)).toBe(false);
    expect(factoryBusy(null, fast)).toBe(false);
  });

  it('counts the unlisted site lanes at work from the same count', () => {
    expect(unlistedAtWork(answer({ theyard_running: 3, private_running: 9 }, fast).view)).toBe(3);
    expect(unlistedAtWork(answer({ theyard_running: 0, private_running: 9 }, fast).view)).toBe(0);
  });
});
