import { describe, expect, it } from 'vitest';
import type { BlogImage } from './blog';
import {
  IN_THE_SLIDES,
  IN_THIS_POST,
  headingsOf,
  plainText,
  postSections,
  slideLine,
} from './postSections';

// A post's panel lists what is in it beside the cover (ADR: Square on a desk): its sections from the body's h3s, or
// its slides when it has fewer than three.
const body = (count: number, extra = '') =>
  Array.from({ length: count }, (_, n) => `<p>Words.</p><h3>Section ${n + 1}</h3>`).join('') +
  extra;

const slides = (count: number): BlogImage[] =>
  Array.from({ length: count }, (_, n) => ({
    position: n + 1,
    url: `/s${n + 1}.webp`,
    thumb_url: `/s${n + 1}-320.webp`,
    alt_text: `Slide ${n + 1}: The point of slide ${n + 1}. More words: after it`,
    width: 1080,
    height: 1350,
  }));

describe("a post's sections", () => {
  it('lists every heading of a post with seven, in order, as rows that scroll to them', () => {
    const sections = postSections(body(7), slides(9));
    expect(sections.label).toBe(IN_THIS_POST);
    expect(sections.rows.map((row) => row.text)).toEqual(
      Array.from({ length: 7 }, (_, n) => `Section ${n + 1}`)
    );
    expect(sections.rows.every((row, n) => row.kind === 'heading' && row.index === n)).toBe(true);
    expect(sections.more).toBe(0);
  });

  it('shows eight of seventeen and says how many more the post holds', () => {
    const sections = postSections(body(17), slides(9));
    expect(sections.rows).toHaveLength(8);
    expect(sections.rows[7].text).toBe('Section 8');
    expect(sections.more).toBe(9);
  });

  it('shows all nine when there are nine', () => {
    const sections = postSections(body(9), slides(1));
    expect(sections.rows).toHaveLength(9);
    expect(sections.more).toBe(0);
  });

  it('leaves References out, at any case', () => {
    expect(headingsOf(body(3, '<h3>References</h3><h3 id="x">REFERENCES</h3>'))).toEqual([
      'Section 1',
      'Section 2',
      'Section 3',
    ]);
  });

  it('decodes a heading the way a reader sees it: entities, tags and spaces', () => {
    expect(plainText('AI &amp; the <em>shop</em>&#39;s  &rsquo;work&#x2019;  &nbsp;')).toBe(
      "AI & the shop's \u2019work\u2019"
    );
    expect(plainText('An &unknown; entity')).toBe('An &unknown; entity');
    expect(headingsOf('<h3 class="a">Tests &amp; gates</h3>')).toEqual(['Tests & gates']);
  });

  it('lists the slides after the first for a post with two headings', () => {
    const sections = postSections(body(2), slides(4));
    expect(sections.label).toBe(IN_THE_SLIDES);
    expect(sections.rows).toEqual([
      { kind: 'slide', text: 'The point of slide 2', position: 2 },
      { kind: 'slide', text: 'The point of slide 3', position: 3 },
      { kind: 'slide', text: 'The point of slide 4', position: 4 },
    ]);
  });

  it('lists the slides for a post with no headings, and nothing for a post with one slide', () => {
    expect(postSections('<p>Only words.</p>', slides(3)).rows).toHaveLength(2);
    expect(postSections('<p>Only words.</p>', slides(1)).rows).toEqual([]);
    expect(postSections('', []).rows).toEqual([]);
  });

  it("cuts a slide's alt text at its first full stop or colon, keeping a version's dots", () => {
    expect(slideLine('Slide 3: Rule 87: four misses')).toBe('Rule 87');
    expect(slideLine('Version 1.0.5 shipped. Then more')).toBe('Version 1.0.5 shipped');
    expect(slideLine('No stop at all')).toBe('No stop at all');
  });
});
