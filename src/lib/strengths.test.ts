import { viewSearch } from './viewAddress';
import { describe, expect, it } from 'vitest';
import file from '../../data/recommendations.json';
import { docKeyForSlug } from '../library/addresses';
import { RECORDS } from '../library/records';
import { DIAGRAMS } from '../library/sections';
import { REVIEW_CASES } from './reviewCases';
import { CARD_SLUGS } from './workbench';
import {
  BUILD_COUNTS,
  doorAnchor,
  strengths,
  STRENGTHS_LEDE,
  type Strength,
  type StrengthCounts,
} from './strengths';

/** The views the app routes by ?view=, the ones a door may name. */
const VIEWS = ['inventory', 'admin', 'account', 'blog', 'review', 'recommendations'];

/** True when the site opens the address: a view (at a case card's anchor), an Admin card, a document or a diagram. */
function opens(address: string): boolean {
  if (DIAGRAMS.some((diagram) => diagram.href === address)) return true;
  // The blog's own address is its path (ADR: Posts live at /blog/slug), read as the views read it.
  if (address.startsWith('/blog'))
    return viewSearch(address.split('?')[0], '').startsWith('view=blog');
  if (!address.startsWith('/?')) return false;
  const [query, anchor] = address.slice(2).split('#');
  const params = new URLSearchParams(query);
  const view = params.get('view');
  const doc = params.get('doc');
  if (doc !== null) return view === null && anchor === undefined && docKeyForSlug(doc) !== null;
  if (view === null || !VIEWS.includes(view)) return false;
  if (anchor !== undefined && !(view === 'review' && REVIEW_CASES.some((one) => one.id === anchor)))
    return false;
  const card = params.get('card');
  return card === null || (view === 'admin' && (CARD_SLUGS as readonly string[]).includes(card));
}

const COUNTS: StrengthCounts = {
  measures: 15,
  versions: 313,
  releases: 234,
  recommendations: 13,
  records: 151,
  posts: 25,
};

describe('the Strengths section (ADR-142, the addendum on Strengths)', () => {
  it('has ten strengths, each with a key of its own, in the picture’s order', () => {
    const ten = strengths(COUNTS);
    // levelanchor1208: the first a manager reads are the ones that say what level he works at.
    expect(ten.map((one) => one.key)).toEqual([
      'simplify',
      'people',
      'decisions',
      'aicode',
      'production',
      'devinfra',
      'data',
      'resourceful',
      'fromnothing',
      'writing',
    ]);
    expect(ten).toHaveLength(10);
    expect(new Set(ten.map((one) => one.key)).size).toBe(10);
    expect(ten.map((one) => one.name)).toEqual([
      'Simplifies messy systems',
      'Builds people up',
      'Owns decisions',
      'Keeps AI-written code honest',
      'Keeps production alive',
      'Marries dev and infrastructure',
      'Designs data that holds up',
      'Resourceful',
      'Takes ideas to production',
      'Writes clearly',
    ]);
  });

  it('fills every live number from its count, word for word as the picture has it', () => {
    expect(strengths(COUNTS).map((one) => one.proof)).toEqual([
      'Four ASP.NET applications onto one .NET 10 platform on Azure, and a release cycle 50% shorter.',
      'Hired and mentored a four-person team. 13 colleagues recommend me by name.',
      '151 decision records, each with its tradeoff and the call I made.',
      '15 quality numbers that may only improve: 234 releases in a row with none worse.',
      '200+ releases on a live financial platform, and none took it down. Sole engineer for the first three years.',
      'Blue-green releases at Conway that flipped in about 5 seconds with nobody signed out, and Azure Front Door at two employers.',
      'White-label clients on one shared database, the isolation built into the data, and no cross-client issues.',
      "$30,000+ cut from Azure and vendor spend at Conway. This site's Azure bill is public, resource by resource.",
      'This site: designed, built and run solo, with 313 versions measured through one gate.',
      '25 posts on real engineering problems, in plain words.',
    ]);
  });

  it('reads the build’s numbers from their sources, never typed', () => {
    expect(BUILD_COUNTS.recommendations).toBe(file.recommendations.length);
    expect(BUILD_COUNTS.records).toBe(Object.keys(RECORDS).length);
    expect(BUILD_COUNTS.measures).toBeGreaterThan(0);
    expect(BUILD_COUNTS.versions).toBeGreaterThan(0);
  });

  it('says a proof without its number while the source has none, never a zero or a gap', () => {
    const before = strengths({ ...COUNTS, posts: null, releases: null });
    const of = (list: Strength[], key: Strength['key']) => list.find((one) => one.key === key)!;
    expect(of(before, 'writing').proof).toBe('Posts on real engineering problems, in plain words.');
    expect(of(before, 'aicode').proof).toBe('15 quality numbers that may only improve.');
    expect(of(strengths({ ...COUNTS, posts: 0 }), 'writing').proof).toBe(
      'Posts on real engineering problems, in plain words.'
    );
    for (const one of before) expect(one.proof).not.toMatch(/\{|\b0 |null|undefined/);
  });

  it('opens only addresses this site serves, the same on every page', () => {
    const doors = strengths(COUNTS).map((one) => one.href);
    for (const href of doors) expect(opens(href), href).toBe(true);
    expect(doors).toEqual([
      '/?view=review#case-storee',
      '/?view=recommendations',
      '/?doc=adr-records',
      '/?doc=quality',
      '/?view=review#case-conway',
      '/api/docs/diagrams/cloud-infrastructure',
      '/?view=review#case-conway',
      '/?view=admin&card=spend',
      '/?doc=built-with-ai',
      '/blog',
    ]);
    // The check itself refuses what is not served.
    expect(opens('/?view=review#case-nowhere')).toBe(false);
    expect(opens('/?doc=adr-nothing')).toBe(false);
    expect(opens('/api/docs/diagrams/nothing')).toBe(false);
  });

  it('names the anchor a door scrolls to on the page it is on, and none for a door to another page', () => {
    expect(doorAnchor('/?view=review#case-conway')).toBe('case-conway');
    expect(doorAnchor('/?doc=quality')).toBeNull();
  });

  it('never says the old downtime words or Conway’s old years, and says his first three', () => {
    const words = [
      STRENGTHS_LEDE,
      ...strengths(COUNTS).flatMap((one) => [one.name, one.proof, one.door]),
    ].join('\n');
    // The old words are built from their halves, as oneWording.test.ts builds them, so this file is not a hit.
    const old = new RegExp(
      [
        ['zero', 'downtime'].join('[ -]'),
        ['no', 'downtime'].join(' '),
        ['last', 'three'].join(' '),
        '\u2014',
      ].join('|'),
      'i'
    );
    expect(words).not.toMatch(old);
    expect(strengths(COUNTS).find((one) => one.key === 'production')!.proof).toContain(
      'first three years'
    );
  });
});
