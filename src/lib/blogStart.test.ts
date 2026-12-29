import { describe, expect, it } from 'vitest';
import { START_HERE } from './blogStart';

// Start here (ADR: Every LinkedIn post is also a blog post, the addendum on the five blog changes): three picks for a
// hiring manager, in this order, each a real address name and the post's own title.
describe("the blog's Start here", () => {
  it('holds the three picks in order, each with its reason', () => {
    expect(START_HERE.map((pick) => pick.why)).toEqual([
      'How I ship with AI',
      'How I design',
      'How I handle an outage',
    ]);
    expect(START_HERE.map((pick) => pick.slug)).toEqual([
      'claude-writes-my-code-the-other-eight-steps-come-with-receipts',
      'every-new-client-could-have-needed-its-own-database-none-did',
      'the-thanksgiving-outage-that-took-30-minutes-to-fix',
    ]);
  });

  it('names each post by an address name a post can have and a title with no stray space', () => {
    for (const pick of START_HERE) {
      expect(pick.slug).toMatch(/^[a-z0-9]+(-[a-z0-9]+)*$/);
      expect(pick.title).toBe(pick.title.trim());
      expect(pick.title.length).toBeGreaterThan(0);
    }
  });
});
