import { describe, expect, it } from 'vitest';
import { styleSheet as tokens } from './styleSheet';
import { ICON } from './icons';

// Every component's source, and the shell's, read as text by the bundler: this
// project carries no Node types on purpose (vite.config.ts), so the files come
// in the way the token sheets do above rather than through node:fs. The app
// shell (src/app) is in the list because its Header.tsx draws the phone's
// hamburger itself (1.0.3.10: the sweep read its stroke at 2 while every icon
// was on the token, and this test had not been looking at the file), and the
// document library (src/library) because DocDialog.tsx draws its close button.
// Every component has a folder of its own, grouped by section (ADR: One folder
// per component), so the pattern reads every folder under components, the
// Admin tab's cards with the rest.
const components = import.meta.glob(
  ['../components/**/*.tsx', '../app/**/*.tsx', '../library/**/*.tsx'],
  {
    query: '?raw',
    import: 'default',
    eager: true,
  }
) as Record<string, string>;

// The component sheets, for the strokes a sheet writes rather than a component.
const sheets = import.meta.glob(['../components/**/*.module.css', '../library/**/*.module.css'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;

/**
 * A drawing is not an icon: the fallback car in VehicleImage is a picture at its
 * own size, and Ring.tsx is a gauge, scaled by its size prop from src/lib/ring.ts.
 * The review route's lot tile draws the same kind of car at the picture's size, and
 * its tick is a filled disc with a bold glyph, like the tests card's pass mark. The resume button's PDF page is a
 * small picture of a document in three colours, drawn at the picture's size.
 */
const DRAWINGS = ['VehicleImage.tsx', 'Ring.tsx', 'LotTile.tsx', 'TickDisc.tsx', 'PdfMark.tsx'];

/**
 * The strokes a sheet may write in a number of its own, by selector, each a
 * drawing rather than an icon (1.0.3.10): a chart's axis, grid, line and
 * readout and the sparkline on the Admin tab, the pass and
 * fail marks on its tests card (a filled disc with a bold glyph, drawn at 16
 * and 44 px from one 24-unit viewBox, so its strokes scale with the mark and
 * the icon stroke would read as a hairline at the small size), and the
 * watermark. Anything else a sheet strokes is on --icon-stroke.
 */
const DRAWN_IN_CSS: Record<string, string[]> = {
  // The factory card's picture of its area on a 320 by 180 grid, scaled with the card: a drawing, not an icon.
  'FactoryArt.module.css': ['.stroke'],
  // The nightly card's strip of thirty days: a hollow cell is a day with no run. A drawing, not an icon.
  'CloudProcesses.module.css': ['.skip'],
  // The Admin charts: an axis, its unit, the readout's rule and box, a line; and
  // the Mark VII grammar (the tweaks pass, B2): graduations, the plot's bracket
  // ticks, and the callout's leader, dot and halo. Drawings, not icons.
  'charts.module.css': [
    '.axis',
    '.axisUnit',
    '.readoutRule',
    '.readoutBox',
    '.line',
    '.markTick',
    '.markTickMajor',
    '.plotBracket',
    '.calloutLine',
    '.calloutDot',
    '.calloutText',
  ],
  // The sparkline on the workbench's stat strip.
  'stat-strip.module.css': ['.spark'],
  // The pass and fail marks on the tests card.
  'TestsCard.module.css': ['.resultMark path', '.resultDisc'],
  // The activity chart's stacked bands (1.0.3.12): the two-pixel gap in the card's ground
  // between bands, and the halo round a band's name; and the crosshair (1.0.3.14), a
  // hairline down the day and a ringed dot on each band. Drawings, not icons.
  'ActivityCard.module.css': ['.bandEdge', '.bandLabel', '.crosshair line', '.crossDot'],
  // The cost card (ADR: What Azure charges): the ringed dot on the newest day, and the
  // hairline of the card's ground between the donut's slices. Drawings, not icons.
  'SpendCard.module.css': ['.newest', '.arc', '.spikeLine'],
  'Ring.module.css': ['.tick', '.tickMajor'],
  // The Cloud infrastructure frame (ADR: The App Service plan, read every minute; ADR: One frame for
  // every resource, the addendum on how a card draws time): the sparkline, each panel's grid, its
  // amber and red lines, events, deploys and series line, the time axis's baseline, its counted
  // ticks and the "now" mark; the dial's threshold ticks and leader lines, track and arc; and the
  // readout's uptime ring. Drawings, not icons.
  'CardShell.module.css': ['.spark path'],
  'CloudChart.module.css': [
    '.grid',
    '.redLine',
    '.amberLine',
    '.event',
    '.deploy line',
    '.line',
    '.baseline',
    '.countTick line',
    '.changeTick line',
    '.nowMark line',
  ],
  'CloudDial.module.css': ['.tick', '.leader', '.track', '.arc'],
  // The working lock (ADR: One working lock for the whole site): the ring's glass, track and
  // graduations, the gold sweep and the teal arc. A drawing, not an icon.
  'WorkingLock.module.css': ['.glass', '.track', '.ticks', '.sweep', '.inner'],
  'CloudReadout.module.css': ['.track', '.fill'],
  // The first screen's latency scale (ADR: One reading for the first screen): the axis, its
  // graduations every five milliseconds, the teal fill to the reading and the marker on it.
  // An instrument's scale, drawn at the weights a scale is read at, not an icon.
  'PulseBand.module.css': ['.axis', '.minor', '.major', '.fill', '.marker'],
  'Watermark.module.css': ['.rows'],
  // Memory against traffic (ADR: Memory follows traffic): each scatter's frame and the straight
  // line through its dots. Drawings, not icons.
  'FollowsCard.module.css': ['.frame', '.trend'],
  // The review route's quality spark (ADR: The review route gives a reason before it asks, the addendum on one unit):
  // its floor, the line before and after the ratchet and the ratchet's dashed mark. A chart's line, not an icon.
  'PathTile.module.css': ['.sparkBase', '.sparkBefore', '.sparkAfter', '.sparkMark'],
  // The resume button's PDF page (ADR: The review route gives a reason before it asks, the addendum on the resume
  // button): the page's edge and its folded corner. A picture of a document, not an icon.
  'PdfMark.module.css': ['.page', '.fold'],
  // The Quality page's charts (ADR-130, the addendum on the page as its picture): the gridlines, the axis, the line,
  // the floor, the dots and the callouts' leaders; and a held tile's dotted bar. Drawings, not icons.
  'QualityChart.module.css': ['.grid', '.axis', '.line', '.small .line', '.floor', '.dot', '.lead'],
  'QualityTiles.module.css': ['.prose :global(.quality-bar-held)'],
};

describe('the icons', () => {
  it('are the sizes and the stroke the token sheet names', () => {
    expect(tokens).toContain(`--icon-sm: ${ICON.sm}px;`);
    expect(tokens).toContain(`--icon-md: ${ICON.md}px;`);
    expect(tokens).toContain(`--icon-stroke: ${ICON.stroke};`);
  });

  it('are never drawn at a number a component wrote itself', () => {
    const written: string[] = [];
    for (const [path, source] of Object.entries(components)) {
      const file = path.split('/').pop() ?? path;
      if (DRAWINGS.includes(file)) continue;
      for (const match of source.matchAll(/<svg[^>]*\swidth="(\d+)"/g)) {
        written.push(`${file}: width="${match[1]}"`);
      }
      for (const match of source.matchAll(/strokeWidth="([\d.]+)"/g)) {
        written.push(`${file}: strokeWidth="${match[1]}"`);
      }
    }
    expect(Object.keys(components).length).toBeGreaterThan(10);
    expect(Object.keys(components).some((path) => path.endsWith('/app/Header.tsx'))).toBe(true);
    expect(written).toEqual([]);
  });

  it('are never stroked at a number a sheet wrote itself, unless the rule is a declared drawing', () => {
    const written: string[] = [];
    for (const [path, source] of Object.entries(sheets)) {
      const file = path.split('/').pop() ?? path;
      const declared = DRAWN_IN_CSS[file] ?? [];
      for (const rule of source.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
        const stroke = /stroke-width\s*:\s*([^;]+);/.exec(rule[2]);
        if (!stroke) continue;
        if (stroke[1].trim() === 'var(--icon-stroke)') continue;
        const selector =
          rule[1]
            .split('*/')
            .pop()
            ?.trim()
            .split(/\s*,\s*/)
            .join(', ') ?? '';
        if (declared.includes(selector)) continue;
        written.push(`${file} ${selector}: stroke-width ${stroke[1].trim()}`);
      }
    }
    expect(Object.keys(sheets).length).toBeGreaterThan(10);
    expect(written).toEqual([]);
  });

  it('declares only drawings that exist', () => {
    for (const [file, selectors] of Object.entries(DRAWN_IN_CSS)) {
      const source = Object.entries(sheets).find(([path]) => path.endsWith('/' + file))?.[1] ?? '';
      expect(source, file).not.toBe('');
      for (const selector of selectors) {
        expect(source, `${file} ${selector}`).toContain(`${selector} {`);
      }
    }
  });
});
