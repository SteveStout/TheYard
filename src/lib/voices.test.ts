import { describe, expect, it } from 'vitest';
import file from '../../data/recommendations.json';
import type { Recommendation } from './recommendations';
import { READ_IN_FULL, restOf, VOICES, voiceOf } from './voices';

/** Every source file under src, as text, so the test can say no one's words are typed into one. */
const sources = import.meta.glob('../**/*.{ts,tsx}', {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;

const entries = file.recommendations;

describe('the named voices (ADR: The review route gives a reason before it asks, the addendum on named voices)', () => {
  it('names who speaks where, and each name is one the answer holds', () => {
    expect(VOICES).toEqual({
      band: [
        'Drew Dell',
        'Sarah Sebestyen',
        'Meagan Colley',
        'Sean Whitesell',
        'Micah Johnson',
        'Anthony Fortner',
      ],
      hero: ['Henry Crans', 'Khushbu Shah'],
      home: ['Cliff True', 'Sanders Crosby', 'Drew Dell', 'Anthony Fortner'],
      about: [
        'Henry Crans',
        'Sarah Sebestyen',
        'Meagan Colley',
        'Sean Whitesell',
        'Khushbu Shah',
        'Anthony Fortner',
      ],
    });
    for (const name of Object.values(VOICES).flat())
      expect(voiceOf(entries, name)?.name, name).toBe(name);
    expect(READ_IN_FULL).toBe('Read it in full');
  });

  it('says no voice twice on the home page: nobody in the head is in What colleagues say', () => {
    const head: readonly string[] = VOICES.hero;
    expect(VOICES.home.filter((name) => head.includes(name))).toEqual([]);
  });

  it('says no voice twice on the review route: the head is home’s two, and neither is in the band', () => {
    const head: readonly string[] = VOICES.hero;
    expect(VOICES.band.filter((name) => head.includes(name))).toEqual([]);
    expect(new Set(VOICES.band).size).toBe(VOICES.band.length);
    expect(new Set(VOICES.about).size).toBe(VOICES.about.length);
  });

  it('gives Henry Crans the first sentence of his own words, character for character, as his line (levelanchor1208)', () => {
    const henry = entries.find((entry) => entry.name === VOICES.hero[0])!;
    const first = henry.paragraphs[0].slice(0, henry.paragraphs[0].indexOf('. ') + 1);
    expect(henry.pull).toBe(first);
    expect(henry.pull).toMatch(/the Lead Engineer/);
  });

  it('gives the rest of a recommendation only when its pull opens or ends it, as one run of the writer’s own words', () => {
    const made = (paragraphs: string[], pull: string): Recommendation => ({
      name: 'A Writer',
      title: 'Engineer',
      profile: 'https://www.linkedin.com/in/a-writer',
      relationship: 'Worked together',
      when: 'May 2024',
      paragraphs,
      pull,
    });
    expect(restOf(made(['One line. Two more words.', 'A third.'], 'One line.'))).toBe(
      'Two more words. A third.'
    );
    expect(restOf(made(['Before it.', 'The end line.'], 'The end line.'))).toBe('Before it.');
    expect(restOf(made(['Before. The middle. After.'], 'The middle.'))).toBeNull();
    expect(restOf(made(['Nothing here matches.'], 'Not in it.'))).toBeNull();
    expect(restOf(made(['The whole of it.'], 'The whole of it.'))).toBeNull();
  });

  it('for each name in the head, the pull and the rest together are the whole recommendation, character for character', () => {
    for (const name of VOICES.hero) {
      const entry = voiceOf(entries, name)!;
      const whole = entry.paragraphs.join(' ');
      const rest = restOf(entry);
      expect(rest, name).not.toBeNull();
      const joined = whole.startsWith(entry.pull)
        ? `${entry.pull} ${rest}`
        : `${rest} ${entry.pull}`;
      expect(joined, name).toBe(whole);
    }
  });

  it('finds nothing before the answer or for a name the answer does not hold, so the place closes up', () => {
    expect(voiceOf(null, 'Henry Crans')).toBeNull();
    expect(voiceOf(entries, 'Nobody Here')).toBeNull();
  });

  it('types nobody’s words: no source file holds a line the answer gives', () => {
    expect(Object.keys(sources).length).toBeGreaterThan(100);
    for (const entry of entries)
      for (const [path, text] of Object.entries(sources))
        expect(text.includes(entry.pull), `${entry.name}'s line is typed in ${path}`).toBe(false);
  });
});
