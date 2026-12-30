import { describe, expect, it } from 'vitest';
import { factoryAnswerFrom, factoryUrl, placeOf, queryOf } from './factory';
import { pageQueryFrom, readFirstAddress } from '../app/firstAddress';

describe('the factory address', () => {
  it('reads the tab, the window and the lane, and falls back to the Live tab of 7 days', () => {
    expect(placeOf('')).toEqual({ tab: 'live', window: '7d', lane: null });
    expect(placeOf('?tab=history&window=30d')).toEqual({
      tab: 'history',
      window: '30d',
      lane: null,
    });
    expect(placeOf('window=forever&tab=nope')).toEqual({ tab: 'live', window: '7d', lane: null });
    expect(placeOf('lane=1.0.5.422').lane).toBe('1.0.5.422');
    expect(placeOf('lane=832b13a0ab3b').lane).toBe('832b13a0ab3b');
    expect(placeOf('lane=<script>').lane).toBeNull();
  });

  it('writes a place back as the shortest address, and a lane alone', () => {
    expect(queryOf({ tab: 'live', window: '7d', lane: null })).toBe('');
    expect(queryOf({ tab: 'history', window: '7d', lane: null })).toBe('tab=history');
    expect(queryOf({ tab: 'history', window: 'all', lane: null })).toBe('tab=history&window=all');
    expect(queryOf({ tab: 'history', window: 'all', lane: 'abc123' })).toBe('lane=abc123');
  });

  it('asks the API for the window and the lane', () => {
    expect(factoryUrl({ window: '7d', lane: null })).toBe('/api/factory?window=7d');
    expect(factoryUrl({ window: 'all', lane: 'abc123' })).toBe(
      '/api/factory?window=all&lane=abc123'
    );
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
