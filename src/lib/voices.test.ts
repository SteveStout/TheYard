import { describe, expect, it } from 'vitest';
import file from '../../data/recommendations.json';
import { READ_IN_FULL, VOICES, voiceOf } from './voices';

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
