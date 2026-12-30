import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { Chart, ChartSeries } from '../../../lib/cloudChart';
import { CloudPanel, seriesLook } from './CloudPanel';

/**
 * The temperature panels (ADR: The box reports itself, the addendum "the temperatures on dials and in the chart"): each
 * reads in degrees on the same 0 to 100 scale, names its red line max, wears its part's load colour, moves its two labels
 * apart when they would print on top of each other, and says inside its frame when a young history starts.
 */
const TUE = Date.UTC(2026, 11, 29, 0);
const HOUR = 3_600_000;

const load = (name: string): ChartSeries => ({
  name,
  points: [{ at_ms: TUE, value: 40 }],
  amber: 70,
  red: 90,
});

const temp = (name: string, shade: string, first: number): ChartSeries => ({
  name,
  points: Array.from({ length: 24 }, (_, i) => ({
    at_ms: TUE + i * HOUR,
    value: i < first ? null : 50,
  })),
  amber: 75,
  red: 80,
  marks: false,
  unit: '°C',
  shade,
  empty: 'history starts with the next kept minute',
});

const chart = (): Chart => ({
  title: 't',
  series: [
    load('cpu'),
    load('memory'),
    load('GPU hot (bottom) load'),
    load('GPU steady (top) load'),
    temp('CPU temperature', 'first', 0),
    temp('GPU hot (bottom) temperature', 'third', 12),
    temp('GPU steady (top) temperature', 'fourth', 12),
  ],
  marks: [{ at_ms: TUE + HOUR, kind: 'deploy', title: 'Deployed 1.0.5.1' }],
  red_line: 90,
  legend: '',
  start_ms: TUE,
  bands: [],
});

/** One panel drawn 600 px wide over the day, 104 tall as a panel of many is. */
function draw(series: ChartSeries, width = 600): string {
  const c = chart();
  const x = (at: number) => 58 + ((at - TUE) / (24 * HOUR)) * (width - 66);
  return renderToStaticMarkup(
    createElement(CloudPanel, {
      chart: c,
      panel: {
        name: series.name,
        series: [series],
        amber: series.amber ?? null,
        red: series.red ?? null,
      },
      window: '24h',
      width,
      height: 104,
      x,
      endMs: TUE + 24 * HOUR,
    })
  );
}

const textY = (markup: string, words: string) =>
  Number(new RegExp(`y="([\\d.]+)"[^>]*>${words}<`).exec(markup)?.[1]);

describe('a temperature panel', () => {
  it('reads in degrees: the floor, the label read aloud, and max for its red line', () => {
    const markup = draw(chart().series[5]);
    expect(markup).toContain('>0 °C<');
    expect(markup).toContain('aria-label="GPU hot (bottom) temperature, amber 75 °C, max 80 °C"');
    expect(markup).toContain('>max 80<');
    expect(markup).not.toContain('%');
    // No roll on it: a deploy does not move the box's heat.
    expect(markup).not.toContain('Deployed');
  });

  it('moves the GPUs’ 75 and 80 labels to 9 px apart and leaves the memory’s 85 and 95 where they are', () => {
    const gpu = draw(chart().series[5]);
    expect(textY(gpu, 'amber 75') - textY(gpu, 'max 80')).toBeCloseTo(9, 5);
    const memory = draw({ ...load('memory'), amber: 85, red: 95 });
    expect(textY(memory, 'amber 85') - textY(memory, 'red 95')).toBeCloseTo(9.4, 5);
  });

  it('says inside its frame when its history starts, while the history is younger than the window', () => {
    expect(draw(chart().series[5])).toContain('data-mock="history-starts">history starts Tue 29<');
    expect(draw(chart().series[4])).not.toContain('history-starts');
  });

  it('wears its part’s load colour whatever its place in the chart', () => {
    const c = chart();
    expect(seriesLook(c, c.series[4])).toEqual(seriesLook(c, c.series[0]));
    expect(seriesLook(c, c.series[5])).toEqual(seriesLook(c, c.series[2]));
    expect(seriesLook(c, c.series[6])).toEqual(seriesLook(c, c.series[3]));
    expect(seriesLook(c, c.series[5])).not.toEqual(seriesLook(c, c.series[1]));
  });
});
