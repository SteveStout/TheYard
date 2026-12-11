import { describe, expect, it } from 'vitest';
import {
  countWords,
  doorLine,
  WHAT_THIS_IS,
  WHAT_THIS_IS_DOORS,
  type WhatThisIsCounts,
} from './whatThisIs';

const NONE: WhatThisIsCounts = { recommendations: '', posts: '', records: '', vehicles: '' };
const ALL: WhatThisIsCounts = {
  recommendations: '13',
  posts: '29',
  records: '157',
  vehicles: '100,000',
};

/** A door's line as the page reads it, its runs joined. */
const read = (key: string, counts: WhatThisIsCounts) =>
  doorLine(WHAT_THIS_IS_DOORS.find((door) => door.key === key)!.line, counts)
    .map((part) => part.text)
    .join('');

describe('what this is, the block on both sales pages’ first screen', () => {
  it('says the lead the redraw prints, word for word, opening with its bold label', () => {
    expect(`${WHAT_THIS_IS.label} ${WHAT_THIS_IS.lead}`).toBe(
      'What this is: my portfolio. The Yard is a demo car auction I built and run on Azure to show how I work. The vehicles are sample data and nothing here is for sale.'
    );
  });

  it('has the six doors in the picture’s order, each where it says, only the code leaving the site', () => {
    expect(
      WHAT_THIS_IS_DOORS.map((door) => [door.key, door.label, door.href, door.outside])
    ).toEqual([
      ['review', 'Resume and recommendations', '/?view=review', false],
      ['blog', 'Blog', '/?view=blog', false],
      ['code', 'The code', 'https://github.com/SteveStout/TheYard', true],
      ['auction', 'Car auction demo', '/?view=inventory', false],
      ['azure', 'Azure management demo', '/?view=admin', false],
      ['built', 'How it is built', '/?doc=built-with-ai', false],
    ]);
  });

  it('types no count: every number in a line is a token the page fills', () => {
    for (const door of WHAT_THIS_IS_DOORS) expect(door.line).not.toMatch(/\d/);
    expect(WHAT_THIS_IS.lead).not.toMatch(/\d/);
  });

  it('fills each count from the page’s answers, marked apart so the page draws it on its own', () => {
    expect(read('review', ALL)).toBe('the two-minute read, 13 recommendations by name');
    expect(read('blog', ALL)).toBe('29 engineering posts, with the code');
    expect(read('code', ALL)).toBe('on GitHub, 157 decisions recorded');
    expect(read('auction', ALL)).toBe('100,000 sample vehicles, live bids');
    expect(doorLine(WHAT_THIS_IS_DOORS[0]!.line, ALL)).toEqual([
      { text: 'the two-minute read, ', count: false },
      { text: '13', count: true },
      { text: ' recommendations by name', count: false },
    ]);
    expect(doorLine(WHAT_THIS_IS_DOORS[1]!.line, ALL)[0]).toEqual({ text: '29', count: true });
  });

  it('reads as a sentence with each answer withheld in turn: no 0, no dash, no gap where a number lands', () => {
    for (const missing of Object.keys(NONE) as (keyof WhatThisIsCounts)[]) {
      const counts = { ...ALL, [missing]: '' };
      for (const door of WHAT_THIS_IS_DOORS) {
        const line = read(door.key, counts);
        expect(line).not.toMatch(/ {2}|^ | $|\{|(^|\s)[-–](\s|$)|\b0\b/);
      }
    }
    expect(read('review', NONE)).toBe('the two-minute read, recommendations by name');
    expect(read('blog', NONE)).toBe('engineering posts, with the code');
    expect(read('code', NONE)).toBe('on GitHub, decisions recorded');
    expect(read('auction', NONE)).toBe('sample vehicles, live bids');
  });

  it('leaves a line with no count as one run', () => {
    expect(doorLine('uptime, speed, cost, errors, live', ALL)).toEqual([
      { text: 'uptime, speed, cost, errors, live', count: false },
    ]);
  });

  it('writes a count in words only once it is read and more than none', () => {
    const words = (count: number) => count.toLocaleString('en-US');
    expect(countWords(null, words)).toBe('');
    expect(countWords(0, words)).toBe('');
    expect(countWords(100000, words)).toBe('100,000');
  });
});
