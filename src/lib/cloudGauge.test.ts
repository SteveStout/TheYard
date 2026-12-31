import { describe, expect, it } from 'vitest';
import {
  GAUGE_SWEEP,
  LABEL_GAP,
  gaugeAngle,
  gaugeArc,
  gaugeLabels,
  holdLine,
  sparkFigure,
  sparkLevel,
  sparksFor,
} from './cloudGauge';

describe('the dial as the approved canvas draws it', () => {
  it('opens at the bottom: from seven o’clock round three quarters to five', () => {
    expect(gaugeAngle(0)).toBe(135);
    expect(gaugeAngle(100)).toBe(135 + GAUGE_SWEEP);
    expect(gaugeAngle(150)).toBe(405);
    expect(gaugeAngle(-5)).toBe(135);
    // Past half the ring the arc is the large one.
    expect(gaugeArc(100, 100, 50, 0, 75)).toContain(' 0 1 1 ');
    expect(gaugeArc(100, 100, 50, 0, 20)).toContain(' 0 0 1 ');
  });

  it('names each threshold on the dial, on the side its tick is on, with no row of chips', () => {
    const labels = gaugeLabels({ amber: 60, red: 80, p95: 18 }, 170, 100, 64, 190);
    expect(labels.map((l) => l.text)).toEqual(['amber 60 %', 'red 80 %', 'p95 18 %']);
    // Amber at sixty and red at eighty sit on the right half of the ring; the 95th at eighteen on the left.
    expect(labels.map((l) => l.anchor)).toEqual(['start', 'start', 'end']);
    expect(labels[2].textX).toBeLessThan(170 - 64);
    expect(labels[0].textX).toBeGreaterThan(170 + 64);
    for (const label of labels) expect(label.leader.startsWith('M ')).toBe(true);
  });

  it('names a temperature’s lines in degrees, its red line max, with no p95 and no per cent sign', () => {
    const labels = gaugeLabels(
      { amber: 86, red: 100, p95: null, low: null, unit: '°C' },
      170,
      100,
      64,
      190
    );
    expect(labels.map((l) => l.text)).toEqual(['amber 86°', 'max 100°']);
    expect(labels.map((l) => l.key)).toEqual(['amber', 'red']);
    // With no unit the words are today's.
    expect(
      gaugeLabels({ amber: 90, red: 100, p95: 20 }, 170, 100, 64, 190).map((l) => l.text)
    ).toEqual(['amber 90 %', 'red 100 %', 'p95 20 %']);
  });

  it('pushes two labels on one side apart, so amber 70 and the 95th at 75 never touch', () => {
    const labels = gaugeLabels({ amber: 70, red: 85, p95: 75 }, 170, 100, 64, 190);
    const right = labels
      .filter((l) => l.anchor === 'start')
      .map((l) => l.textY)
      .sort((a, b) => a - b);
    expect(right).toHaveLength(3);
    for (let i = 1; i < right.length; i += 1)
      expect(right[i] - right[i - 1]).toBeGreaterThanOrEqual(LABEL_GAP);
    for (const y of right) expect(y).toBeLessThanOrEqual(190);
  });

  it('prints a level past the ring’s end as it is, with its tick pinned to the end', () => {
    const labels = gaugeLabels({ amber: 200, red: 400, p95: null }, 170, 100, 64, 190);
    expect(labels.map((l) => l.text)).toEqual(['amber 200 %', 'red 400 %']);
    expect(Math.abs(labels[1].textY - labels[0].textY)).toBeGreaterThanOrEqual(LABEL_GAP);
  });

  it('says how a dial’s colour is held in one quiet line, and nothing when it is not held', () => {
    expect(
      holdLine([
        { label: 'CPU amber 60 %', tone: 'amber' },
        { label: 'held 15 min', tone: 'held' },
      ])
    ).toBe('a dial changes colour only after 15 min past its line');
    expect(holdLine([{ label: 'CPU amber 60 %', tone: 'amber' }])).toBe('');
  });
});

describe('which hour sits under which dial', () => {
  const spark = (name: string) => ({ name, values: [1, 2] });

  it('puts a dial’s own sparkline under it, and keeps every other one for the row below', () => {
    const cosmos = sparksFor(
      [{ name: 'RU/s, right now' }, { name: 'Storage' }],
      [spark('RU/s, 60 min'), spark('Normalized RU, 60 min')]
    );
    expect(cosmos.byDial.map((s) => s?.name)).toEqual(['RU/s, 60 min', undefined]);
    expect(cosmos.rest.map((s) => s.name)).toEqual(['Normalized RU, 60 min']);
  });

  it('drops no sparkline when a card sends three', () => {
    const share = sparksFor(
      [{ name: 'Transactions this hour' }, { name: 'Used of the quota' }],
      [spark('Listings, 60 min'), spark('Reads, 60 min'), spark('Writes, 60 min')]
    );
    expect(share.byDial).toEqual([undefined, undefined]);
    expect(share.rest).toHaveLength(3);
  });

  it('matches a dial named by more words than its sparkline', () => {
    const plan = sparksFor(
      [{ name: 'CPU, right now' }, { name: 'Sampling kept' }],
      [spark('CPU, 60 min'), spark('Sampling, 60 h')]
    );
    expect(plan.byDial.map((s) => s?.name)).toEqual(['CPU, 60 min', 'Sampling, 60 h']);
    expect(plan.rest).toEqual([]);
  });
});

describe('a line in the dial’s own words', () => {
  it('prints the words in place of the percent and keeps the tick where the line is', () => {
    const own = gaugeLabels(
      { amber: 55.6, red: 100, p95: null, amber_text: 'amber 1 GB', red_text: 'red 1.8 GB' },
      170,
      100,
      64,
      190
    );
    const plain = gaugeLabels({ amber: 55.6, red: 100, p95: null }, 170, 100, 64, 190);
    expect(own.map((l) => l.text)).toEqual(['amber 1 GB', 'red 1.8 GB']);
    expect(own.map((l) => l.tick)).toEqual(plain.map((l) => l.tick));
    expect(
      gaugeLabels(
        { amber: 50, red: 20, p95: null, amber_text: 'amber <50 %', red_text: 'red <20 %' },
        170,
        100,
        64,
        190
      ).map((l) => l.text)
    ).toEqual(['amber <50 %', 'red <20 %']);
  });

  it('draws one mark for a cap and none for a dial with no line', () => {
    expect(
      gaugeLabels(
        { amber: 100, red: null, p95: null, amber_text: 'cap 10' },
        170,
        100,
        64,
        190
      ).map((l) => [l.key, l.text])
    ).toEqual([['amber', 'cap 10']]);
    expect(gaugeLabels({ amber: null, red: null, p95: null }, 170, 100, 64, 190)).toEqual([]);
  });
});

describe('a sparkline of counts', () => {
  it('prints a count as a whole number with separators and a percent with its sign', () => {
    expect(sparkFigure(3120217, true)).toBe('3,120,217');
    expect(sparkFigure(91.4, true)).toBe('91');
    expect(sparkFigure(42.4, false)).toBe('42 %');
    expect(sparkFigure(42.4, undefined)).toBe('42 %');
    expect(sparkFigure(null, true)).toBe('');
  });

  it('scales a count to the highest value in the spark from a floor of 0, and a percent to 100', () => {
    const counts = [null, 1_000_000, 3_000_000, 1_500_000];
    expect(sparkLevel(3_000_000, counts, true)).toBe(1);
    expect(sparkLevel(1_500_000, counts, true)).toBe(0.5);
    expect(sparkLevel(0, [0, 0], true)).toBe(0);
    expect(sparkLevel(3_000_000, counts, false)).toBe(1);
    expect(sparkLevel(40, [40], false)).toBe(0.4);
  });
});
