/**
 * Does:      Says what a Cloud infrastructure card's chart key prints (ADR-080, the addendum on the series key): what the
 *            legend still says once the chart labels its own lines, and the time axis's marks in words, each chip with
 *            a sample of the mark it names, so no chip names a colour in words. Plain functions over the server's chart.
 * Does not:  Draw anything (CloudChart.tsx does), split a chart into panels or place a tick (cloudChart.ts does), or
 *            decide a tone or a line (the server does). No React in here.
 * Used by:   src/components/admin/CloudChart/CloudChart.tsx.
 */
import type { SeriesShape } from './seriesKey';
import { type Chart, isWide, ticksOf } from './cloudChart';

/**
 * One chip under the chart: its words, and when it names a mark the chart draws, a sample of that mark (its shape and
 * the token the mark is drawn in), so no chip names a colour in words.
 */
export type KeyChip = { text: string; shape?: SeriesShape; colour?: string };

/** The tokens the chart's marks are drawn in (CloudChart.module.css): the rolls, Azure's events and tallies, the changes, the lines. */
const MARK = {
  roll: 'var(--color-gold-bar-dark)',
  red: 'var(--color-danger)',
  amber: 'var(--color-warning)',
  grey: 'var(--color-text-muted)',
};

/**
 * What the legend still says once the chart names its own series, labels its own lines and keys its own marks:
 * every chip of the server's legend but the colour of a series ("teal CPU", "cpu teal"), the dashed line ("dashed 80
 * %"), the roll ("gold deploys ...") and the red mark of an Azure event, a capped hour or a throttle, each now on the
 * chart. A level ("amber 70 %", "red 90 %") carries a sample of its dashed line.
 */
export function legendRest(legend: string): KeyChip[] {
  return legend
    .split(' · ')
    .map((part) => part.trim())
    .filter((part) => part.length > 0)
    .filter(
      (part) =>
        !/^(teal|green|gold|dashed) /.test(part) &&
        !/^[^:]{1,40} (teal|gold|green)$/.test(part) &&
        !/^red (Azure restart|event|429s|capped hour)$/.test(part)
    )
    .map((part) =>
      /^amber [\d.]+ %$/.test(part)
        ? { text: part, shape: 'dash', colour: MARK.amber }
        : /^red [\d.]+ %$/.test(part)
          ? { text: part, shape: 'dash', colour: MARK.red }
          : { text: part }
    );
}

/** The time axis's marks in words, each with a sample of the mark, in the order the chart draws them. */
export function markKey(chart: Chart, window: string): KeyChip[] {
  const keys: KeyChip[] = [];
  const ticks = ticksOf(chart.marks, window);
  if (ticks.some((t) => t.kind === 'deploy'))
    keys.push({
      text: 'the rolls within an hour of each other, counted; the day view shades each roll',
      shape: 'dot',
      colour: MARK.roll,
    });
  if (!isWide(window) && chart.marks.some((m) => m.kind === 'deploy'))
    keys.push({ text: 'a roll, shaded while it runs', shape: 'rule', colour: MARK.roll });
  if (ticks.some((t) => t.kind === 'change'))
    keys.push({
      text: 'an app’s settings written, counted, hover for each',
      shape: 'tick',
      colour: MARK.grey,
    });
  if (ticks.some((t) => t.kind === 'count'))
    keys.push({ text: 'a tally in that bucket, hover for it', shape: 'tick', colour: MARK.red });
  const events = chart.marks.filter((m) => m.kind === 'event').length;
  keys.push({
    text:
      events === 0
        ? 'a restart or maintenance, at full height: none in this window'
        : `a restart or maintenance, at full height: ${events}`,
    shape: 'dots',
    colour: MARK.red,
  });
  return keys;
}
