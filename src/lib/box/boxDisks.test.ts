import { describe, expect, it } from 'vitest';
import { cellHook, dayPanel, DRIVE_COLOUR, driveColour, type CloudDayTile } from './boxDisks';
import { LIVE_BOX } from './boxLive';
import { NOT_DRAWN } from '../seriesKey';
import { gaugeLabels } from '../cloudGauge';
import { railGlance } from '../cloud';
import { nowLabel } from '../cloudChart';

const tile: CloudDayTile = {
  key: 'disks',
  title: 'Disks, live, the last 24 hours',
  figures: '/ 37.3 % · media drive 8.1 %',
  lines: [
    { name: '/ (SSD array)', values: [37, 37.3] },
    { name: 'media drive (20 TB)', values: [null, 0, 100] },
  ],
  span: '24 h',
  legend: '/ (SSD array) · media drive (20 TB)',
  source: 'kept minutes',
};

const drives: CloudDayTile = {
  ...tile,
  lines: [{ name: '/ (RAID 0, 6 disks, 2.7 TiB)', values: [42, 42.3] }],
  drives: [
    {
      key: 'root',
      short: '/',
      label: '/ (RAID 0, 6 disks, 2.7 TiB)',
      figure: '42.3 %',
      not_drawn: null,
    },
    {
      key: 'media',
      short: 'media drive',
      label: 'media drive',
      figure: 'not reported',
      not_drawn: 'media drive not drawn: the box has not reported /mnt/mediastore',
    },
  ],
};

describe('the disks at the front of the box card', () => {
  it('lays the day tile out as one more live panel, every line on 0 to 100 %, a missing bucket a break', () => {
    const panel = dayPanel(tile);
    expect(panel.key).toBe('disks');
    expect(panel.figures).toBe('/ 37.3 % · media drive 8.1 %');
    expect(panel.top).toBe('100 %');
    expect(panel.span).toBe('24 h');
    expect(panel.legend).toBe('/ (SSD array) · media drive (20 TB)');
    expect(panel.lines.map((l) => l.name)).toEqual(['/ (SSD array)', 'media drive (20 TB)']);
    expect(panel.lines[0].path).toBe(`M 0.0 56.7 L ${LIVE_BOX.width}.0 56.4`);
    expect(panel.lines[1].path).toBe(`M 150.0 ${LIVE_BOX.height}.0 L 300.0 0.0`);
  });

  it('gives each drawn drive its one colour, its figure on the title line and its long label in the key, a drive not drawn an open grey chip and why', () => {
    const panel = dayPanel(drives);
    expect(panel.lines.map((l) => [l.id, l.colour])).toEqual([['root', DRIVE_COLOUR.root]]);
    expect(panel.figureEntries?.map((e) => [e.id, e.name, e.colour, e.shape])).toEqual([
      ['root', '/ 42.3 %', DRIVE_COLOUR.root, undefined],
      ['media', 'media drive not reported', NOT_DRAWN.colour, 'open'],
    ]);
    expect(panel.keyEntries?.map((e) => e.name)).toEqual([
      '/ (RAID 0, 6 disks, 2.7 TiB)',
      'media drive not drawn: the box has not reported /mnt/mediastore',
    ]);
    expect(DRIVE_COLOUR.root).not.toBe(DRIVE_COLOUR.media);
    expect([driveColour('root'), driveColour('media')]).toEqual([
      'var(--color-series-1)',
      'var(--color-series-2)',
    ]);
  });

  it('finds the hook on one cell of a row table and nothing elsewhere', () => {
    const hooks = [{ row: 2, column: 5, hook: 'disk-state-media' }];
    expect(cellHook(hooks, 2, 5)).toBe('disk-state-media');
    expect(cellHook(hooks, 2, 4)).toBeUndefined();
    expect(cellHook(undefined, 2, 5)).toBeUndefined();
  });

  it('names the keeper low line on the dial as one amber tick, and no low line draws none', () => {
    const low = gaugeLabels({ amber: null, red: null, p95: null, low: 92.8 }, 170, 100, 64, 190);
    expect(low.map((l) => [l.key, l.text])).toEqual([['low', 'low 93 %']]);
    expect(
      gaugeLabels({ amber: 80, red: 90, p95: null }, 170, 100, 64, 190).map((l) => l.key)
    ).toEqual(['amber', 'red']);
  });

  it('gives the rail the title a card names its figures by, and none for a card that names none', () => {
    expect(
      railGlance({
        tone: 'red',
        headline: '37 % · 8 %',
        rail_title: 'WickedAwsome disks: / 37 %, media drive 8 %',
      })
    ).toEqual({
      tone: 'red',
      headline: '37 % · 8 %',
      title: 'WickedAwsome disks: / 37 %, media drive 8 %',
    });
    expect(railGlance({ tone: 'fine', headline: '5 %' }).title).toBeUndefined();
  });

  it('says when a drive’s history starts in place of a figure while it has none, and its figure once it has one', () => {
    const empty = {
      name: 'disk media drive space used',
      points: [{ at_ms: 1, value: null }],
      empty: 'history starts when agent 6 reports',
    };
    expect(nowLabel(empty)).toBe('history starts when agent 6 reports');
    expect(nowLabel({ ...empty, points: [{ at_ms: 1, value: 8.1 }] })).toBe('now 8 %');
    expect(nowLabel({ name: 'cpu', points: [] })).toBe('');
  });
});
