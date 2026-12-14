import { describe, expect, it } from 'vitest';
import { docKeyForSlug } from '../library/addresses';
import {
  ALL_RECORDS,
  allRecordsLabel,
  CALL_LIST,
  CALLS,
  CALLS_ID,
  callHref,
  docAddress,
} from './reviewCalls';
import { BUILD_COUNTS } from './strengths';

/** The pages the doors open, read as text the way oneWording.test.ts reads docs/author (a glob, not an import). */
const PAGES = import.meta.glob(
  [
    '../../docs/decisions/ADR-095-blue-green-measured-and-held.md',
    '../../docs/decisions/ADR-103-the-store-does-the-work.md',
    '../../docs/incidents/INC-001-the-share-that-billed-for-looking.md',
  ],
  { query: '?raw', import: 'default', eager: true }
) as Record<string, string>;
const adr095 = PAGES['../../docs/decisions/ADR-095-blue-green-measured-and-held.md']!;
const adr103 = PAGES['../../docs/decisions/ADR-103-the-store-does-the-work.md']!;
const inc001 = PAGES['../../docs/incidents/INC-001-the-share-that-billed-for-looking.md']!;

/** The post bodies the repository holds, by slug, read as the Blog post run reads them. */
const POSTS = Object.fromEntries(
  Object.entries(
    import.meta.glob('../../data/blog/*.md', { query: '?raw', import: 'default', eager: true })
  ).map(([path, body]) => [path.slice(path.lastIndexOf('/') + 1, -'.md'.length), body as string])
);

/** True when the site opens the address: a post the repository holds, or a document the site serves. */
function opens(address: string): boolean {
  const post = /^\/blog\/([^/?#]+)$/.exec(address);
  if (post) return decodeURIComponent(post[1]) in POSTS;
  const params = new URLSearchParams(address.slice(2));
  if (!address.startsWith('/?')) return false;
  if (params.get('view') === 'blog')
    return params.get('post') !== null && params.get('post')! in POSTS;
  return params.get('view') === null && docKeyForSlug(params.get('doc')) !== null;
}

describe('the Five calls card (ADR-142, the addendum "the calls behind the work")', () => {
  it('has five calls with five keys, in the picture’s order', () => {
    expect(CALL_LIST.map((call) => call.key)).toEqual([
      'keyvault',
      'onedatabase',
      'aicatch',
      'bluegreen',
      'ownmiss',
    ]);
    expect(CALLS_ID).toBe('calls');
  });

  it('says every word the picture does', () => {
    expect(CALLS).toEqual({
      eyebrow: 'The calls behind the work',
      title: 'Five calls, each one click from its proof',
      lede: 'What shipped is above. These are five decisions behind it: two at Conway and three on this site.',
    });
    expect(CALL_LIST.map((call) => [call.name, call.line, call.door])).toEqual([
      [
        'Wrote the fix down before the outage',
        'At Conway, I traced a Thanksgiving failure to a Key Vault security change and sent the team the fix. When it reached production, it took 30 minutes.',
        'Read the post',
      ],
      [
        'Kept one database for every client',
        'At Conway, every new white-label client could have needed its own database. I kept one, the isolation built into the data, and no cross-client issues.',
        'Read the post',
      ],
      [
        'Caught what the AI missed',
        "On this site, the AI's first design held 100,000 vehicles in memory. I moved the work into the database, and memory fell from 82 per cent to 68.",
        'Read the decision record',
      ],
      [
        'Priced blue-green, then held it',
        'On this site, blue-green priced out at $13 to $56 a month. I measured the deploys first, shipped the $0 fix, and wrote down what would bring it back.',
        'Read the decision record',
      ],
      [
        'Wrote up my own miss',
        'On this site, a file share cost $49.29 in four days and no dashboard went red. I published what happened and put an alarm on the meter.',
        'Read the incident',
      ],
    ]);
  });

  it('opens only addresses this site serves, each the proof the picture names', () => {
    const doors = CALL_LIST.map((call) => callHref(call.proof));
    expect(doors).toEqual([
      '/blog/the-thanksgiving-outage-that-took-30-minutes-to-fix',
      '/blog/every-new-client-could-have-needed-its-own-database-none-did',
      '/?doc=adr-the-store-does-the-work',
      '/?doc=adr-blue-green-measured-and-held',
      '/?doc=inc-001-the-share-that-billed-for-looking',
    ]);
    expect(docAddress(ALL_RECORDS)).toBe('/?doc=adr-records');
    for (const href of [...doors, docAddress(ALL_RECORDS)]) expect(opens(href), href).toBe(true);
    // The check itself refuses what is not served.
    expect(opens('/?view=blog&post=no-such-post')).toBe(false);
    expect(opens('/?doc=adr-nothing')).toBe(false);
  });

  it('counts the records from the build, the number Strengths 03 prints', () => {
    expect(BUILD_COUNTS.records).toBeGreaterThan(100);
    expect(allRecordsLabel()).toBe(`All ${BUILD_COUNTS.records} decision records`);
    expect(allRecordsLabel(7)).toBe('All 7 decision records');
  });

  it('never says the budget, the retired word, the other employer, a year or a promise it never broke', () => {
    const words = JSON.stringify({ CALLS, CALL_LIST, all: allRecordsLabel() }).toLowerCase();
    // The promises are built from their halves, as oneWording.test.ts builds them, so this file is not a hit.
    const promises = [
      ['no', 'downtime'],
      ['zero', 'downtime'],
      ['no', 'outages'],
    ].map((halves) => halves.join(' '));
    for (const banned of ['$70', 'postmortem', 'storee', ...promises])
      expect(words, banned).not.toContain(banned);
    expect(words).not.toMatch(/\b(19|20)\d\d\b/);
  });

  it('puts each number on the page its door opens', () => {
    expect(adr103).toContain('82 per cent');
    expect(adr103).toContain('68 per cent');
    for (const price of ['$13', '$56', '$0']) expect(adr095, price).toContain(price);
    expect(inc001).toContain('$49.29');
    expect(POSTS['the-thanksgiving-outage-that-took-30-minutes-to-fix']).toContain('30 minutes');
    expect(POSTS['every-new-client-could-have-needed-its-own-database-none-did']).toBeDefined();
  });
});
