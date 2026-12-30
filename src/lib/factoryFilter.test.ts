import { describe, expect, it } from 'vitest';
import type { FactoryEntry } from './factory';
import { emptyLine, filterFactory, NO_FACTORY_FILTER } from './factoryFilter';

const entry = (key: string, over: Partial<FactoryEntry>): FactoryEntry => ({
  key,
  title: `Example ${key}`,
  area: 'Search',
  note: null,
  state: 'live',
  version: `1.0.5.${key}`,
  landed_at: null,
  review: 'reviewed',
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

const cards = [
  entry('1', { landed_at: '2026-12-28T10:00:00Z', area: 'Blog', tests: 10, live_seconds: 900 }),
  entry('2', {
    landed_at: '2026-12-29T10:00:00Z',
    review: 'not_reviewed',
    tests: 30,
    live_seconds: 2400,
  }),
  entry('3', { landed_at: '2026-12-27T10:00:00Z', review: 'rate_limited', tests: 20 }),
];
const running = [
  entry('9', { state: 'building', version: null, started_at: '2026-12-29T12:00:00Z' }),
];

const keys = (list: FactoryEntry[]) => list.map((each) => each.key);

describe('the Live tab filter', () => {
  it('lists every status under Any status, a running lane with the shipped versions, newest first', () => {
    expect(keys(filterFactory(cards, running, NO_FACTORY_FILTER))).toEqual(['9', '2', '1', '3']);
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, status: 'live' }))).toEqual([
      '2',
      '1',
      '3',
    ]);
  });

  it('says why Stopped by the gate is empty, and where stopped runs are counted', () => {
    expect(emptyLine({ ...NO_FACTORY_FILTER, status: 'stopped' })).toBe(
      'No listed lane is stopped right now. Stopped runs are counted in History.'
    );
    expect(emptyLine(NO_FACTORY_FILTER)).toBe('No listed version matches these filters.');
  });

  it('lists a running lane as a card only when Building is chosen', () => {
    expect(
      keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, status: 'building' }))
    ).toEqual(['9']);
    expect(
      keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, status: 'stopped' }))
    ).toEqual([]);
  });

  it('filters by area and review, and searches title and version', () => {
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, area: 'Blog' }))).toEqual([
      '1',
    ]);
    expect(
      keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, review: 'rate_limited' }))
    ).toEqual(['3']);
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, q: '1.0.5.2' }))).toEqual([
      '2',
    ]);
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, q: 'EXAMPLE 3' }))).toEqual([
      '3',
    ]);
  });

  it('sorts oldest first, by most tests, and by fastest to live', () => {
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, sort: 'old' }))).toEqual([
      '3',
      '1',
      '2',
      '9',
    ]);
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, sort: 'tests' }))).toEqual([
      '2',
      '3',
      '1',
      '9',
    ]);
    expect(keys(filterFactory(cards, running, { ...NO_FACTORY_FILTER, sort: 'fast' }))).toEqual([
      '1',
      '2',
      '9',
      '3',
    ]);
  });
});
