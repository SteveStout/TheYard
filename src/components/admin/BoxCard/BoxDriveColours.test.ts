import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { type CloudDayTile, dayPanel, driveColour } from '../../../lib/box/boxDisks';
import { NOT_DRAWN } from '../../../lib/seriesKey';
import { CloudPanel } from '../CloudChart/CloudPanel';

/**
 * One colour a drive on the box's card (ADR: The box reports itself, the addendum on the drives' sizes): the percent
 * tile's line and chips and the history panel's line are each drawn from the drive's one colour, and the two drives
 * never share one.
 */
const tile = (mediaNotDrawn: string | null): CloudDayTile => ({
  key: 'disks',
  title: 'Disks',
  figures: '',
  span: '24 h',
  legend: '',
  source: '',
  lines:
    mediaNotDrawn === null
      ? [
          { name: '/', values: [1] },
          { name: 'media', values: [1] },
        ]
      : [{ name: '/', values: [1] }],
  drives: [
    {
      key: 'root',
      short: '/',
      label: '/ (RAID 0, 6 disks, 2.7 TiB)',
      figure: '1 %',
      not_drawn: null,
    },
    {
      key: 'media',
      short: 'media drive',
      label: 'media drive (18.2 TiB, sold as 20 TB)',
      figure: mediaNotDrawn === null ? '9 %' : 'not reported',
      not_drawn: mediaNotDrawn,
    },
  ],
});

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
  it('draws each drive’s tile line, chips and history line in the drive’s own colour', () => {
    const day = dayPanel(tile(null));
    for (const key of ['root', 'media']) {
      const colour = driveColour(key);
      expect(day.lines.find((l) => l.id === key)?.colour).toBe(colour);
      expect(day.figureEntries?.find((e) => e.id === key)?.colour).toBe(colour);
      expect(day.keyEntries?.find((e) => e.id === key)?.colour).toBe(colour);
      expect(history(key)).toContain(`style="--series-colour:${colour}" data-series="${key}"`);
    }
    expect(driveColour('root')).not.toBe(driveColour('media'));
  });

  it('names each drive with its total in the percent tile’s key, and a drive not drawn by why beside an open grey chip', () => {
    expect(dayPanel(tile(null)).keyEntries?.map((e) => e.name)).toEqual([
      '/ (RAID 0, 6 disks, 2.7 TiB)',
      'media drive (18.2 TiB, sold as 20 TB)',
    ]);
    const unread = dayPanel(tile('media drive: not reported by agent 5'));
    expect(unread.lines.map((l) => l.id)).toEqual(['root']);
    expect(unread.keyEntries?.[1]).toEqual({
      id: 'media',
      name: 'media drive: not reported by agent 5',
      ...NOT_DRAWN,
    });
  });
});
