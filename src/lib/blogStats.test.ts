import { describe, expect, it } from 'vitest';
import { picturesLine, sourceShares } from './blogStats';

// The Admin tab's Blog analytics card (ADR: Every LinkedIn post is also a blog post): where the month's reads came from
// and the pictures kept. Its words live apart from blog.ts, since the blog's own pages show no source.
describe('where readers came from', () => {
  it('gives each source a whole share of the reads, largest first, and nothing for no reads', () => {
    expect(
      sourceShares([
        { source: 'direct', reads: 7 },
        { source: 'linkedin', reads: 64 },
        { source: 'search', reads: 11 },
        { source: 'ref', reads: 18 },
      ])
    ).toEqual([
      { source: 'linkedin', label: 'LinkedIn', reads: 64, share: 64 },
      { source: 'ref', label: 'Tagged links', reads: 18, share: 18 },
      { source: 'search', label: 'Search', reads: 11, share: 11 },
      { source: 'direct', label: 'Direct', reads: 7, share: 7 },
    ]);
    expect(sourceShares([{ source: 'direct', reads: 0 }])).toEqual([]);
  });
});

describe('the pictures line', () => {
  it('counts the kept pictures and their size, and says when the listing was not read', () => {
    expect(picturesLine({ count: 0, bytes: 0, source: 'memory' })).toBe('0 pictures kept, 0 KB.');
    expect(picturesLine({ count: 1, bytes: 212_000, source: 'the blog container' })).toBe(
      '1 picture kept, 212 KB.'
    );
    expect(picturesLine({ count: 9, bytes: 2_450_000, source: 'the blog container' })).toBe(
      '9 pictures kept, 2.5 MB.'
    );
    expect(picturesLine({ count: null, bytes: 0, source: 'the listing answered 403' })).toBe(
      'Pictures: not read (the listing answered 403).'
    );
  });
});
