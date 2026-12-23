import { describe, expect, it } from 'vitest';
import {
  coloursOf,
  groupByColour,
  NOT_DRAWN,
  SHARED_ORDER,
  sharedColour,
  sharedNote,
} from './seriesKey';

/** The one series key's rules (ADR-080, the addendum on the series key): grouping by colour, the shared order, the note. */
const cores = Array.from({ length: 16 }, (_, i) => ({
  id: `CPU${i + 1}`,
  name: `CPU${i + 1}`,
  tone: `series${(i % 4) + 1}`,
}));

describe('the series key', () => {
  it('groups entries that share a colour into one a colour, in the order each colour first appears', () => {
    const grouped = groupByColour(cores);
    expect(grouped.map((g) => g.name)).toEqual([
      'CPU1 · CPU5 · CPU9 · CPU13',
      'CPU2 · CPU6 · CPU10 · CPU14',
      'CPU3 · CPU7 · CPU11 · CPU15',
      'CPU4 · CPU8 · CPU12 · CPU16',
    ]);
    expect(grouped.map((g) => g.tone)).toEqual(['series1', 'series2', 'series3', 'series4']);
  });

  it('keeps an entry a colour as it is, and tells a token from a class', () => {
    const two = [
      { id: 'root', name: '/', colour: 'var(--color-series-1)' },
      { id: 'media', name: 'media drive', colour: 'var(--color-series-2)' },
    ];
    expect(groupByColour(two)).toEqual(two.map((e) => ({ ...e, figure: undefined })));
    expect(coloursOf([...two, { id: 'x', name: 'x', tone: 'var(--color-series-1)' }])).toBe(3);
  });

  it('counts the note’s numbers, and has none when every entry has a colour of its own', () => {
    expect(sharedNote(cores, 'cores', true)).toBe(
      '16 cores share 4 colours, so a chip names its group of 4'
    );
    expect(sharedNote(cores.slice(0, 6), 'lines')).toBe(
      '6 lines share 4 colours, so a chip names its group'
    );
    expect(sharedNote(cores.slice(0, 4), 'lines')).toBeNull();
  });

  it('gives lines that share a panel the colours furthest apart first, teal then gold, and repeats past four', () => {
    expect(SHARED_ORDER[0]).toBe('var(--color-accent)');
    expect(SHARED_ORDER[1]).toBe('var(--color-gold-bar-dark)');
    expect(sharedColour(4)).toBe(sharedColour(0));
  });

  it('never groups two series nothing is drawn for: each keeps its own open grey chip and its name', () => {
    const unread = [
      { id: 'root', name: '/ not drawn: waiting', ...NOT_DRAWN },
      { id: 'media', name: 'media drive not drawn: waiting', ...NOT_DRAWN },
    ];
    expect(groupByColour(unread).map((e) => [e.id, e.name, e.shape])).toEqual([
      ['root', '/ not drawn: waiting', 'open'],
      ['media', 'media drive not drawn: waiting', 'open'],
    ]);
    expect(NOT_DRAWN.colour).toBe('var(--color-text-muted)');
  });
});
