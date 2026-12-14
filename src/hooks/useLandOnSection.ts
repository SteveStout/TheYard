/**
 * Does:      Lands a sales page on the section its first address named (…#verified, …&r=<code>#verified,
 *            /?view=review#case-storee): once the page is drawn, when the waiting anchor (pendingAnchor.ts, read before
 *            the address bar is rewritten without it) names an element of the page, it scrolls that element to the top
 *            at once, with the room the section's scroll-margin-top leaves clear, holds it there while the page above
 *            it finishes drawing, and clears the anchor. Before this a
 *            tagged address that named a section opened at the top, because only documents landed on it.
 * Does not:  Put the hash or the code back in the address, move when the address opened a document (?doc=, which
 *            useLiveBlocks.tsx lands on), or reach inside an open dialog.
 * Used by:   Landing.tsx, ReviewPage.tsx.
 */
import { useEffect } from 'react';
import { landOnSection, pendingAnchor } from '../library/pendingAnchor';
import { viewSearch } from '../lib/viewAddress';

/** Whether the first address opened a document, read once as the module loads, before the address bar is rewritten. */
const OPENED_A_DOCUMENT =
  typeof window !== 'undefined' &&
  new URLSearchParams(viewSearch(window.location.pathname, window.location.search)).has('doc');

/** How long the landing holds the section in place while the page above it is still drawing. */
const HOLD_MS = 4000;

/** What a reader does to move the page themselves, which ends the hold at once. */
const MOVES = ['wheel', 'touchstart', 'pointerdown', 'keydown'] as const;

/**
 * Scrolls to the element the first address's hash named, once, after the first draw. It waits one frame because the
 * app's own effect (useNavigation.ts), which runs after a page's, opens every view at the top. Then it holds the
 * section at the top while what is above it still grows (the head's voices and photos arrive after the first draw,
 * and on a phone they pushed it 160 px down), for HOLD_MS or until the reader moves the page.
 */
export function useLandOnSection(): void {
  useEffect(() => {
    const waiting = pendingAnchor();
    if (waiting === '' || OPENED_A_DOCUMENT) return;
    let release = () => {};
    const frame = requestAnimationFrame(() => {
      const target = document.getElementById(waiting);
      if (target === null || target.closest('dialog, [role="dialog"]') !== null) return;
      const land = () => target.scrollIntoView({ behavior: 'auto', block: 'start' });
      land();
      landOnSection('');
      const growing = new ResizeObserver(land);
      growing.observe(document.body);
      const stop = window.setTimeout(() => release(), HOLD_MS);
      release = () => {
        growing.disconnect();
        window.clearTimeout(stop);
        for (const move of MOVES) window.removeEventListener(move, release);
      };
      for (const move of MOVES) window.addEventListener(move, release, { passive: true });
    });
    return () => {
      cancelAnimationFrame(frame);
      release();
    };
  }, []);
}
