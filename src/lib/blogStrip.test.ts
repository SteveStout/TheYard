import { describe, expect, it } from 'vitest';
import { STRIP_DECKS, stripOf } from './blogStrip';

// The decks as read from all 33 posts and all 268 slide thumbnails: 27 carry the baked strip (4 of them under a teal
// band), the 6 newest carry none.
const MODERN = [
  'stop-looking-for-a-unicorn-give-a-junior-developer-a-chance',
  'ai-made-the-learning-curve-shorter-now-every-developer-has-to-go-wider',
  'my-home-server-ran-out-of-space-i-compressed-instead-of-buying-more-storage',
  'we-traded-honest-reviews-both-our-sites-got-better',
  'dark-factories-turn-the-lights-off-i-keep-mine-on',
  'ai-is-sanding-the-friction-out-of-work',
];

describe('the decks with a baked strip', () => {
  it('names 27 decks: 23 with the blank strip and 4 with the teal band over it', () => {
    const kinds = Object.values(STRIP_DECKS);
    expect(kinds).toHaveLength(27);
    expect(kinds.filter((kind) => kind === 'strip')).toHaveLength(23);
    expect(Object.keys(STRIP_DECKS).filter((slug) => STRIP_DECKS[slug] === 'teal-band')).toEqual([
      'my-linux-server-runs-on-one-ethernet-cable-and-an-hdmi-dummy-plug',
      'my-first-linux-server-is-my-old-gaming-pc',
      'the-spec-has-to-run',
      'solid-in-five-real-files',
    ]);
    expect(stripOf('claude-writes-my-code-the-other-eight-steps-come-with-receipts')).toBe('strip');
    expect(stripOf('solid-in-five-real-files')).toBe('teal-band');
  });

  it('names no deck drawn whole, and nothing for a slug it does not know', () => {
    for (const slug of MODERN) expect(stripOf(slug)).toBeUndefined();
    expect(stripOf('a-post-written-tomorrow')).toBeUndefined();
    expect(stripOf('constructor')).toBeUndefined();
    expect(stripOf('toString')).toBeUndefined();
  });
});
