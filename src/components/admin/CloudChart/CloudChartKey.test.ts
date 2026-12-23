import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { sharedColour } from '../../../lib/seriesKey';
import { CloudProcesses } from '../CloudProcesses';
import { CloudChart } from './CloudChart';

/**
 * The series key in the shared frame's chart (ADR-080, the addendum on the series key): a chip before each panel's
 * name, a key in place of the joined name where lines share a panel, teal then gold, grouped with a note past four, each
 * chip the colour its line is drawn in; the mark chips carry a sample and no colour word; the strips have one key.
 */
const points = (value: number) => [
  { at_ms: 0, value },
  { at_ms: 3_600_000, value: value + 1 },
];

const chart = (names: string[], legend = 'cpu teal · amber 70 % · red 90 %') => ({
  title: 'Leads and passed, 24 hours',
  series: names.map((name, i) => ({ name, points: points(i * 10) })),
  marks: [],
  red_line: 90,
  legend,
  start_ms: 0,
  bands: [],
});

const draw = (names: string[]) =>
  renderToStaticMarkup(
    createElement(CloudChart, {
      chart: chart(names),
      endMs: 3_600_000,
      toolbar: null,
    } as unknown as Parameters<typeof CloudChart>[0])
  );

describe('the shared frame’s chart keys its lines', () => {
  it('keys two lines that share a panel teal then gold, each chip its own line’s colour', () => {
    const html = draw(['leads', 'passed']);
    const chips = [...html.matchAll(/data-series="(\w+)"><i[^>]*style="--sk-c:([^"]+)"/g)].map(
      (m) => [m[1], m[2]]
    );
    expect(chips).toEqual([
      ['leads', sharedColour(0)],
      ['passed', sharedColour(1)],
    ]);
    for (const [name, colour] of chips)
      expect(html).toContain(`style="--series-colour:${colour}" data-series="${name}"`);
    expect(html).not.toContain('data-mock="shared-colour-note"');
  });

  it('groups six lines into four colours and says so', () => {
    const html = draw(['a', 'b', 'c', 'd', 'e', 'f']);
    expect(html).toContain('6 lines share 4 colours, so a chip names its group');
    expect(html).toContain('>a · e<');
  });

  it('puts a chip before a lone panel’s name, and keys the marks by a sample, never a colour word', () => {
    const html = draw(['cpu']);
    expect(html).toMatch(/data-mock="series-key" data-series="cpu"><i/);
    expect(html).not.toMatch(/cpu teal/);
    expect(html.match(/data-mock="key-chip"/g)?.length).toBe(3);
    expect(html).toMatch(
      /data-mock="key-chip"><i[^>]*data-shape="dash"[^>]*--sk-c:var\(--color-warning\)[^>]*><\/i>amber 70 %/
    );
  });

  it('puts the open grey chip of a line not drawn before a panel with nothing read, never a series colour', () => {
    const html = draw([]);
    expect(html).toMatch(
      /data-mock="series-key" data-series=""><i[^>]*data-shape="open"[^>]*--sk-c:var\(--color-text-muted\)/
    );
    expect(html).not.toMatch(/--sk-c:var\(--color-(accent|series)/);
  });
});

describe('the nightly strips', () => {
  it('have one key above the processes, a chip a cell the strips draw, from the cell’s own class', () => {
    const process = {
      key: 'jobs',
      name: 'jobs',
      tone: 'good',
      switches: [],
      description: '',
      schedule: '',
      figures: [],
      strip: ['ok', 'late', 'skip'],
      all_href: null,
    };
    const html = renderToStaticMarkup(
      createElement(CloudProcesses, { processes: [process] } as unknown as Parameters<
        typeof CloudProcesses
      >[0])
    );
    const key = html.slice(html.indexOf('data-mock="series-key"'), html.indexOf('</ul>'));
    expect([...key.matchAll(/data-series="(\w+)"/g)].map((m) => m[1])).toEqual([
      'ok',
      'late',
      'skip',
    ]);
    expect(key).toContain('data-shape="open"');
  });
});
