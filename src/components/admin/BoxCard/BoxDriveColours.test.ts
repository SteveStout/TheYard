import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { dayPanel, driveColour, type CloudSizeTile } from '../../../lib/box/boxDisks';
import { CloudPanel } from '../CloudChart/CloudPanel';
import { BoxSizeTile } from './BoxSizeTile';

/**
 * One colour a drive on the box's card (ADR: The box reports itself, the addendum on the drives' sizes): the percent
 * tile's line and chips, the size tile's chip and bar, and the history panel's line are each drawn from the drive's one
 * colour, and the two drives never share one.
 */
const sizes: CloudSizeTile = {
  key: 'disk-sizes',
  title: 'Disk space, used of total',
  total: '2.8 of 20.9 TiB in all',
  scale: 'one scale, 18.2 TiB wide',
  rows: [
    {
      key: 'root',
      label: '/ (RAID 0, 6 disks, 2.7 TiB)',
      words: '1.2 of 2.7 TiB used',
      used: 43,
      length: 14.8,
    },
    {
      key: 'media',
      label: 'media drive (18.2 TiB, sold as 20 TB)',
      words: '1.6 of 18.2 TiB used',
      used: 9,
      length: 100,
    },
  ],
  source: 'df',
};

const history = (drive: string) => {
  const series = {
    name: `disk ${drive}`,
    points: [
      { at_ms: 0, value: 40 },
      { at_ms: 60_000, value: 41 },
    ],
    drive,
    marks: false,
  };
  const chart = {
    title: 't',
    series: [series],
    marks: [],
    red_line: 90,
    legend: '',
    start_ms: 0,
    bands: [],
  };
  return renderToStaticMarkup(
    createElement(CloudPanel, {
      chart,
      panel: { name: series.name, series: [series], amber: null, red: null },
      window: '24h',
      width: 300,
      height: 100,
      x: (at: number) => at / 1000,
      endMs: 60_000,
    } as unknown as Parameters<typeof CloudPanel>[0])
  );
};

describe('one colour a drive on the box card', () => {
  it('draws each drive’s tile line, chips, size bar and history line in the drive’s own colour', () => {
    const tile = renderToStaticMarkup(createElement(BoxSizeTile, { tile: sizes }));
    for (const key of ['root', 'media']) {
      const colour = driveColour(key);
      const day = dayPanel({
        key: 'disks',
        title: 'Disks',
        figures: '',
        span: '24 h',
        legend: '',
        source: '',
        lines: [
          { name: '/', values: [1] },
          { name: 'media', values: [1] },
        ],
        drives: [
          { key: 'root', short: '/', label: '/', figure: '1 %', not_drawn: null },
          {
            key: 'media',
            short: 'media drive',
            label: 'media drive',
            figure: '1 %',
            not_drawn: null,
          },
        ],
      });
      expect(day.lines.find((l) => l.id === key)?.colour).toBe(colour);
      expect(day.figureEntries?.find((e) => e.id === key)?.colour).toBe(colour);
      expect(day.keyEntries?.find((e) => e.id === key)?.colour).toBe(colour);
      expect(tile).toContain(`data-mock="disk-size-${key}" style="--sk-c:${colour}"`);
      expect(tile).toMatch(
        new RegExp(`data-series="${key}"><i[^>]*style="--sk-c:${colour.replace(/[()]/g, '\\$&')}"`)
      );
      expect(history(key)).toContain(`style="--series-colour:${colour}" data-series="${key}"`);
    }
    expect(driveColour('root')).not.toBe(driveColour('media'));
  });

  it('draws a size row with no bar for a drive not reported', () => {
    const html = renderToStaticMarkup(
      createElement(BoxSizeTile, {
        tile: {
          ...sizes,
          rows: [
            sizes.rows[0],
            {
              key: 'media',
              label: 'media drive',
              words: 'not reported yet',
              used: null,
              length: null,
            },
          ],
        },
      })
    );
    expect(html.match(/width:\d/g)?.length).toBe(2);
    expect(html).toContain('not reported yet');
  });
});
