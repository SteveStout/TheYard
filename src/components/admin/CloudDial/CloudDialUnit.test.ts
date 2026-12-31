import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { CloudDial as Dial } from '../../../lib/cloud';
import { CloudDial } from './CloudDial';

/**
 * A temperature dial (ADR: The box reports itself, the addendum "the temperatures on dials and in the chart") reads in
 * degrees everywhere it prints: its big figure and the line in the ring from the server, its lines named on it, the high
 * dot's title and the label read aloud. No per cent sign anywhere on it.
 */
const temp: Dial = {
  name: 'CPU temperature',
  percent: 67,
  big: '67 °C',
  absolute: '30-day high 91°',
  amber: 86,
  red: 100,
  p95: null,
  peak: 91,
  tone: 'good',
  evidence: 'Amber is the sensor’s own high mark; max is its critical mark.',
  key: 'cpu',
  unit: '°C',
};

describe('a temperature dial', () => {
  it('prints degrees and never a per cent sign', () => {
    const markup = renderToStaticMarkup(
      createElement(CloudDial, { dial: temp, testId: 'cloud-dial-temp-cpu' })
    );
    expect(markup).not.toContain('%');
    expect(markup).toContain('amber 86°');
    expect(markup).toContain('max 100°');
    expect(markup).toContain('30-day high: 91 °C');
    expect(markup).toContain(
      'aria-label="CPU temperature: 67 °C, 30-day high 91°; amber 86°, max 100°"'
    );
  });

  it('keeps the per cent words on a dial with no unit', () => {
    const markup = renderToStaticMarkup(
      createElement(CloudDial, { dial: { ...temp, unit: null, big: '67 %' }, testId: 'x' })
    );
    expect(markup).toContain('red 100 %');
    expect(markup).toContain('Peak over 30 days: 91 %');
  });
});

describe('a dial that names its lines in its own words', () => {
  it('prints them on the ring and in the label read aloud, and draws no mark where it has no line', () => {
    const cap: Dial = {
      ...temp,
      name: 'First emails today',
      percent: 80,
      big: '8 of 10',
      absolute: 'the daily cap',
      amber: 100,
      red: null,
      peak: null,
      unit: null,
      amber_text: 'cap 10',
      evidence: '9 cold follow-ups also went today, outside the cap. 17 emails in all.',
    };
    const markup = renderToStaticMarkup(createElement(CloudDial, { dial: cap, testId: 'x' }));
    expect(markup).toContain('>cap 10<');
    expect(markup).not.toContain('amber 100');
    expect(markup).toContain('aria-label="First emails today: 8 of 10, the daily cap; cap 10"');
    expect(markup).toContain('9 cold follow-ups also went today');
    const bare = renderToStaticMarkup(
      createElement(CloudDial, { dial: { ...cap, amber: null, amber_text: null }, testId: 'y' })
    );
    expect(bare).not.toContain('data-testid="dial-threshold"');
  });
});
