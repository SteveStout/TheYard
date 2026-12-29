/**
 * Does:      Holds the blog's "Start here" (ADR: Every LinkedIn post is also a blog post, the addendum on the five blog
 *            changes): three posts picked for a hiring manager, in order, each with the reason it is picked and its
 *            title as published, so the page draws the box on the server with no read and nothing moves after.
 * Does not:  Read a post (a pick opens its own address, which reads it) or draw anything; no React in here.
 * Used by:   BlogStartHere.tsx, blogStart.test.ts.
 */

/** One pick: the post's address name, why it is picked, and its title as the post has it. */
export type StartPick = { slug: string; why: string; title: string };

/** The three picks, in the order they are read. A title here is the post's own, word for word. */
export const START_HERE: readonly StartPick[] = [
  {
    slug: 'claude-writes-my-code-the-other-eight-steps-come-with-receipts',
    why: 'How I ship with AI',
    title: 'Claude writes my code. The other eight steps come with receipts.',
  },
  {
    slug: 'every-new-client-could-have-needed-its-own-database-none-did',
    why: 'How I design',
    title: 'Every new client could have needed its own database. None did.',
  },
  {
    slug: 'the-thanksgiving-outage-that-took-30-minutes-to-fix',
    why: 'How I handle an outage',
    title: 'The Thanksgiving outage that took 30 minutes to fix',
  },
];
