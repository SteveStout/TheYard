/**
 * Does:      Names the blog's older decks, whose every slide carries a baked strip across its top (ADR: Every LinkedIn
 *            post is also a blog post, the addendum on the grid card's title band): a blank band over a gold rule
 *            that ends at row 31 of 400 ("strip"), or on the four oldest a teal band with the site's address and the
 *            slide count over the same rule ("teal-band"). The six newest decks, and every deck drawn after them, have
 *            no strip, so the list does not grow. An Every post card crops the strip off its picture for a deck named
 *            here.
 * Does not:  Crop anything (BlogSlideCard.module.css does, on the card's data-strip) or read the slides: the API's card
 *            carries no deck style and the cover's size does not tell, so the list was read once from all 268 slides.
 * Used by:   BlogSlideCard.tsx, blogStrip.test.ts.
 */

/** What a deck carries across the top of every slide. */
export type StripKind = 'strip' | 'teal-band';

/** The decks with a baked strip, by slug, newest first. */
export const STRIP_DECKS: Readonly<Record<string, StripKind>> = {
  'claude-writes-my-code-the-other-eight-steps-come-with-receipts': 'strip',
  'amazon-said-400-tokens-a-second-independent-testers-measured-164': 'strip',
  'two-of-my-ai-coding-sessions-fought-over-one-version-number-for-100-minutes': 'strip',
  'mathematicians-grade-ai-proofs-before-they-trust-them': 'strip',
  'my-dads-advice-dont-own-a-kitchen-if-you-cant-cook': 'strip',
  'my-dads-pc-went-three-years-without-a-patch': 'strip',
  'why-my-own-site-doesnt-run-blue-green-deploys': 'strip',
  'the-thanksgiving-outage-that-took-30-minutes-to-fix': 'strip',
  'every-new-client-could-have-needed-its-own-database-none-did': 'strip',
  'a-net-11-checklist-found-three-things-in-my-code-before-i-changed-a-line': 'strip',
  'who-lets-ai-approve-their-pull-requests': 'strip',
  'i-write-the-spec-for-the-build-and-the-demo-for-the-room': 'strip',
  'read-the-query-behind-the-dial': 'strip',
  'microsoft-ignite-2026-all-in-on-ai-light-on-everything-else': 'strip',
  'onion-architecture-for-beginners': 'strip',
  'cqrs-for-beginners': 'strip',
  'lee-markum-told-me-to-blog': 'strip',
  'ais-instinct-was-to-escalate-mine-was-to-look': 'strip',
  'quality-on-both-ends': 'strip',
  'i-plan-with-claude-fable-and-let-other-sessions-write-the-code': 'strip',
  'my-resume-came-back-as-a-job': 'strip',
  'scammers-read-the-job-market-too': 'strip',
  'a-25-dollar-day-from-a-file-share': 'strip',
  'my-linux-server-runs-on-one-ethernet-cable-and-an-hdmi-dummy-plug': 'teal-band',
  'my-first-linux-server-is-my-old-gaming-pc': 'teal-band',
  'the-spec-has-to-run': 'teal-band',
  'solid-in-five-real-files': 'teal-band',
};

/** The strip a post's deck carries across its top; none for a deck drawn whole. */
export function stripOf(slug: string): StripKind | undefined {
  return Object.hasOwn(STRIP_DECKS, slug) ? STRIP_DECKS[slug] : undefined;
}
