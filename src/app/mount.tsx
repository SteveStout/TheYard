/**
 * Does:      Puts the site on the page: takes over a page the build or the rendering service already drew, or draws any
 *            other page from nothing.
 * Does not:  Decide what the site shows; App.tsx does that.
 * Used by:   main.tsx.
 */
import { createRoot, hydrateRoot } from 'react-dom/client';
import { browserSearch } from './firstAddress';
import { readFirstLoad } from './firstLoad';
import { loadLateViewsFor } from './lateViews';
import { TheYard } from './TheYard';

// #region mount
/**
 * Finds the element index.html holds for the site and puts the site in it.
 *
 * Two kinds of page arrive already drawn. The rendering service draws the page
 * for any address and writes what it read beside it (ADR: A rendering service
 * beside the API); React takes that over with hydrateRoot from the same answers.
 * The build draws the landing page into index.html (ADR: The landing page
 * rendered at build time); on the bare address React takes that over the same
 * way. Every other address on a page the service did not draw opens on another
 * view, so the drawn landing page is not what it wants; index.html keeps it
 * hidden there, and this clears it and draws the view from nothing with
 * createRoot, as the site always did.
 * @param elementId the id of that element, "root" in index.html
 */
export function mountTheYard(elementId: string): void {
  // A missing element would leave a blank page with no reason given; throwing names the problem.
  const root = document.getElementById(elementId);
  if (!root) throw new Error(`Missing #${elementId} element`);

  // A view whose code is fetched apart (lateViews.tsx) arrives before the draw, so a page the rendering service drew is
  // taken over with the same markup; home, the blog and the list name none and draw at once.
  const waiting = loadLateViewsFor(browserSearch());
  if (waiting === null) draw(root);
  // A fetch that failed draws anyway: the view's own hold then tries again, as a click on it would.
  else
    void waiting.then(
      () => draw(root),
      () => draw(root)
    );
}

/** Draws the site into its element, taking over what is drawn there when it was drawn for this address. */
function draw(root: HTMLElement): void {
  const drawn = root.getAttribute('data-drawn');
  root.removeAttribute('data-drawn');
  const firstLoad = drawn === 'server' ? readFirstLoad() : null;
  // The views' query, the path read with it (a post at /blog/<slug>), is what the service drew from.
  if (firstLoad && firstLoad.search === browserSearch()) {
    hydrateRoot(root, <TheYard firstLoad={firstLoad} />);
    return;
  }
  if (drawn === 'landing' && browserSearch() === '') {
    hydrateRoot(root, <TheYard />);
    return;
  }
  root.replaceChildren();
  createRoot(root).render(<TheYard />);
}
// #endregion mount
