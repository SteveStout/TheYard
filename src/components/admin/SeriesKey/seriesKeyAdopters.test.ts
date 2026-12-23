import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { CostReport } from '../../../lib/spend';
import { RING_FILL } from '../../shared/Ring';
import { AdminHourAtAGlance } from '../AdminHourAtAGlance';
import { MachineChart } from '../charts/charts';
import { SpendSpike } from '../SpendCard/SpendSpike';
import ringSheet from '../../shared/Ring/Ring.module.css?raw';

/**
 * The drawings that moved onto the one series key (ADR-080, the addendum on the series key): the machine chart's
 * legend, the hour ring's two rows, and the spend card's spike chart. Each key names what its drawing draws, a chip
 * an entry, and a chip by a token carries the token its arc is drawn in.
 */
const slots = (values: number[]) =>
  values.map((value, index) => ({
    at: `2026-12-23T06:${String(index).padStart(2, '0')}:00Z`,
    value,
  }));

describe('the drawings on the one series key', () => {
  it('keys a machine chart of two lines with one chip a line, each named by its line', () => {
    const html = renderToStaticMarkup(
      createElement(MachineChart, {
        testId: 'chart',
        label: 'a chart',
        tones: ['first', 'second'],
        series: [
          { key: 'p50', name: 'Typical', points: slots([1, 2]) },
          { key: 'p95', name: 'Ninety-fifth', points: slots([3, 4]) },
        ],
      })
    );
    expect(html).toMatch(/<ul[^>]*data-mock="series-key"[^>]*data-testid="chart-legend"/);
    expect([...html.matchAll(/<li data-series="([^"]+)"/g)].map((m) => m[1])).toEqual([
      'p50',
      'p95',
    ]);
    expect(html.match(/data-mock="series-swatch"/g)?.length).toBe(2);
    expect(html).not.toMatch(/\b(teal|gold)\b/);
  });

  it('draws the ring’s two arcs in the tokens its key’s chips carry', () => {
    const rule = (name: string) =>
      new RegExp(`\\.${name}\\s*\\{[^}]*stroke:\\s*([^;]+);`).exec(ringSheet)?.[1];
    expect(rule('first')).toBe(RING_FILL.first);
    expect(rule('second')).toBe(RING_FILL.second);
    expect(RING_FILL.first).not.toBe(RING_FILL.second);
  });

  it('puts the inner arc’s chip on the typical answer and the outer arc’s on the ninety-fifth, and none on a count', () => {
    const html = renderToStaticMarkup(
      createElement(AdminHourAtAGlance, {
        beside: false,
        glance: {
          ring: { p95: 300, p50: 80, max: 400 },
          inside: '80',
          label: 'the hour',
          stretch: '',
          rows: [
            ['Typical answer', '80 ms'],
            ['Ninety-fifth', '300 ms'],
            ['Requests', '1,204'],
          ],
        },
      })
    );
    const chips = [...html.matchAll(/data-mock="series-swatch"[^>]*style="--sk-c:([^"]+)"/g)].map(
      (m) => m[1]
    );
    expect(chips).toEqual([RING_FILL.second, RING_FILL.first]);
  });

  it('keys the spike chart: a day’s cost, today so far, and the spike line as a dash', () => {
    const day = (iso: string, cost: number, partial = false) => ({
      day: iso,
      cost,
      partial,
      median: 1,
      days: 7,
      multiple: cost,
      biggest: null,
      biggest_cost: 0,
    });
    const html = renderToStaticMarkup(
      createElement(SpendSpike, {
        report: {
          spike_days: [day('2026-12-22', 1.2), day('2026-12-23', 0.4, true)],
        } as unknown as CostReport,
      })
    );
    const key = html.slice(html.indexOf('data-mock="series-key"'));
    expect([...key.matchAll(/<li data-series="([^"]+)"/g)].map((m) => m[1])).toEqual([
      'day',
      'today',
      'line',
    ]);
    expect(key).toMatch(/data-shape="dash"/);
  });
});
