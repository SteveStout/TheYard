/**
 * Does:      Lands a sales page on the section its first address named (…#verified, …&r=<code>#verified,
 *            /?view=review#case-storee): once the page is drawn, when the waiting anchor (pendingAnchor.ts, read before
 *            the address bar is rewritten without it) names an element of the page, it scrolls that element to the top
 *            at once, with the room the section's scroll-margin-top leaves clear, and clears the anchor. Before this a
 *            tagged address that named a section opened at the top, because only documents landed on it.
 * Does not:  Put the hash or the code back in the address, move when the address opened a document (?doc=, which
 *            useLiveBlocks.tsx lands on), or reach inside an open dialog.
 * Used by:   Landing.tsx, ReviewPage.tsx.
 */
import { useEffect } from 'react';
import { landOnSection, pendingAnchor } from '../library/pendingAnchor';

/** Whether the first address opened a document, read once as the module loads, before the address bar is rewritten. */
const OPENED_A_DOCUMENT =
  typeof window !== 'undefined' && new URLSearchParams(window.location.search).has('doc');

/**
 * Scrolls to the element the first address's hash named, once, after the first draw. It waits one frame because the
 * app's own effect (useNavigation.ts), which runs after a page's, opens every view at the top.
 */
export function useLandOnSection(): void {
  useEffect(() => {
    const waiting = pendingAnchor();
    if (waiting === '' || OPENED_A_DOCUMENT) return;
    const frame = requestAnimationFrame(() => {
      const target = document.getElementById(waiting);
      if (target === null || target.closest('dialog, [role="dialog"]') !== null) return;
      target.scrollIntoView({ behavior: 'auto', block: 'start' });
      landOnSection('');
    });
    return () => cancelAnimationFrame(frame);
  }, []);
}
