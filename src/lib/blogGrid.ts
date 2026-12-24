/**
 * Does:      Holds what the blog's Every post grid decides before its slides start (ADR: Every LinkedIn post is also a
 *            blog post, the addendum on the grid): whether the slides move at all (never with reduced motion or data
 *            saver), the key the visit keeps Pause slides under, a card's deck (every slide's 320 px cut, the cover
 *            first) and the pictures' sizes by the grid's columns.
 * Does not:  Run the slides (slideDeck.ts does, loaded once the grid is seen) or draw a card (BlogSlideCard does).
 * Used by:   BlogSlideCard.tsx, useSlideBoard.ts, blogGrid.test.ts.
 */
import type { BlogCard } from './blog';
import { DESK, PHONE, WIDEST } from './breakpoints';

/** The visit's choice, in sessionStorage: "paused" or "playing". */
export const SLIDES_KEY = 'blog-slides';

/** Whether the slides move: never for a reader who asked for less motion or less data. */
export function slidesMove(reducedMotion: boolean, saveData: boolean): boolean {
  return !reducedMotion && !saveData;
}

/** Whether the visit paused the slides, from what it kept. */
export function slidesPaused(kept: string | null): boolean {
  return kept === 'paused';
}

/** A card's deck: every slide's 320 px cut, the cover first; the cover alone when the list names none, none with no cover. */
export function deckOf(card: BlogCard): string[] {
  if (card.slide_thumbs?.length) return card.slide_thumbs;
  return card.cover ? [card.cover.thumb_url] : [];
}

/**
 * A grid picture's drawn width, by the grid's columns: one across on a phone, three across on a desk (385 px at the
 * page's widest), two between.
 */
export const GRID_SIZES = `${PHONE} 92vw, ${WIDEST} 385px, ${DESK} 30vw, 45vw`;
