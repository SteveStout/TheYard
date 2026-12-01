import { describe, expect, it } from 'vitest';
import { dollars, percentOf, plural, secondsOf, shortDay, sparkPoints, thousands } from './foreman';

describe('the Foreman card writes its figures as the mockup does', () => {
  it('writes thousands with commas, seconds to one decimal and a cost to three', () => {
    expect(thousands(18240)).toBe('18,240');
    expect(thousands(7)).toBe('7');
    expect(secondsOf(5900)).toBe('5.9');
    expect(secondsOf(120)).toBe('0.1');
    expect(dollars(0.0123)).toBe('0.012');
    expect(dollars(0)).toBe('0.000');
  });

  it('makes a word plural unless the count is one', () => {
    expect(plural(1, 'sentence')).toBe('1 sentence');
    expect(plural(2, 'sentence')).toBe('2 sentences');
    expect(plural(0, 'night')).toBe('0 nights');
    expect(plural(1, 'model turn')).toBe('1 model turn');
  });

  it('writes a day as the mockup does and leaves anything else alone', () => {
    expect(shortDay('2026-11-28')).toBe('28 Nov');
    expect(shortDay('2026-01-05')).toBe('5 Jan');
    expect(shortDay('yesterday')).toBe('yesterday');
    expect(shortDay('2026-13-01')).toBe('2026-13-01');
  });

  it('gives the ring a whole percent and nothing of nothing as 0', () => {
    expect(percentOf(11, 12)).toBe(92);
    expect(percentOf(0, 0)).toBe(0);
  });
});

describe('the cost line', () => {
  it('draws nothing for no nights and a flat line for one', () => {
    expect(sparkPoints([])).toBe('');
    expect(sparkPoints([0.02])).toBe('0,12 100,12');
  });

  it('spreads the nights across the box, the dearest near the top', () => {
    expect(sparkPoints([0.01, 0.03, 0.02])).toBe('0,22 50,2 100,12');
  });

  it('keeps equal nights in the middle', () => {
    expect(sparkPoints([0.02, 0.02])).toBe('0,12 100,12');
  });
});
