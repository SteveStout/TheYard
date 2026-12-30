import { describe, expect, it } from 'vitest';
import { HISTORY_NOTE_PX, LINE_LABEL_GAP, historyNote, labelPush } from './cloudPanelNotes';

/** Tuesday 29 December 2026, 14:00 UTC. */
const TUE = Date.UTC(2026, 11, 29, 14);

describe('a panel’s two labels', () => {
  it('move apart by half the shortfall each when closer than they print, and stay put otherwise', () => {
    // A panel 104 px tall plots 94 px: the GPUs' 75 and 80 sit 4.7 px apart, the memory's 85 and 95 9.4 px apart.
    const y = (level: number) => 6 + 94 - (level / 100) * 94;
    const push = labelPush(y(75), y(80));
    expect(push).toBeCloseTo((LINE_LABEL_GAP - 4.7) / 2, 5);
    expect(y(75) + push - (y(80) - push)).toBeCloseTo(LINE_LABEL_GAP, 5);
    expect(labelPush(y(85), y(95))).toBe(0);
  });
});

describe('the history note', () => {
  const series = (empty: string | null, values: (number | null)[]) => ({
    name: 'GPU hot (bottom) temperature',
    empty,
    points: values.map((value, i) => ({ at_ms: TUE + i * 60_000, value })),
  });
  // The first point with a value sits at x = left + offset.
  const at = (offset: number) => (atMs: number) => (atMs === TUE + 60_000 ? 58 + offset : 58);

  it('names the UTC day of the first reading when the span before it holds the note', () => {
    expect(historyNote([series('later', [null, 49])], at(HISTORY_NOTE_PX), 58)).toBe(
      'history starts Tue 29'
    );
  });

  it('is not drawn one pixel short, without the series’ own words, with no reading, or on a shared panel', () => {
    expect(historyNote([series('later', [null, 49])], at(129), 58)).toBeNull();
    expect(historyNote([series(null, [null, 49])], at(200), 58)).toBeNull();
    expect(historyNote([series('later', [null, null])], at(200), 58)).toBeNull();
    expect(
      historyNote([series('later', [null, 49]), series('later', [null, 49])], at(200), 58)
    ).toBeNull();
  });
});
