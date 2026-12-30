/**
 * Does:      Reads the address the page opened on into the views it names: the filters, the sort, the vehicle, the Admin
 *            card, the document, the blog, the review route, About Steven, the software factory and the reset token.
 * Does not:  Keep any of them or write the address bar (useAddressBar.ts does both).
 * Used by:   App.tsx, mount.tsx, lateViews.tsx, useAddressBar.ts, loaders.ts, render.ts, heads.ts, pageAnswer.ts,
 *            firstAddress.test.ts, pageAnswer.test.ts, viewAddress.test.ts, factory.test.ts.
 */
import { filtersFromSearchParams, opensInventory } from '../lib/inventory';
import { cardFromAddress, pinFromAddress } from '../lib/workbench';
import { docKeyForSlug } from '../library/addresses';
import { FILTER_PARTS } from '../lib/blogFilter';
import { viewSearch } from '../lib/viewAddress';
import { FACTORY_PARTS } from '../lib/factory';

// #region first-address
/**
 * The address the page opened on, read once. In the browser that is the
 * address bar. On the rendering service there is no window, so the service
 * hands over the query the request named (ADR: A rendering service beside the
 * API), and the build's landing page is the address with no query.
 * @param search the query, with or without its leading "?"
 */
export function readFirstAddress(search: string) {
  const params = new URLSearchParams(search);
  const card = cardFromAddress(params.get('card'));
  const inventory = inventoryPart(params);
  return {
    /** Filters live in it (?make=Ford&status=live). */
    ...filtersFromSearchParams(inventory),
    /** A tile click is GET navigation: ?vehicle={id} deep-links the detail view. */
    vehicleId: params.get('vehicle'),
    /** A password reset link's token: the address bar loses it on the first render. */
    resetToken: params.get('reset'),
    /** ?doc=adr-lockout opens that record. A name that matches no record opens nothing; ?doc=author is the About page. */
    docKey: aboutAsked(params) ? null : docKeyForSlug(params.get('doc')),
    /** Home is the landing page; an address naming the inventory, a filter, a sort or a vehicle opens the list. */
    inventory: opensInventory(inventory),
    admin: params.get('view') === 'admin',
    account: params.get('view') === 'account',
    /** The blog, ?view=blog, and one post on it, ?view=blog&post=solid-in-five-real-files. */
    blog: params.get('view') === 'blog',
    blogPost: blogPostFrom(params),
    /**
     * The open page's own parts of the address: the blog's list filter (?topic=, ?q=, ...) or the slide a post opens on
     * (?slide=3), or the review route's first screen (?for=ai).
     */
    pageQuery: pageQueryFrom(params),
    /** The review route, ?view=review (ADR: Ten minutes, seven stops). */
    review: params.get('view') === 'review',
    /** The recommendations page, ?view=recommendations (ADR: The recommendations have a page). */
    recommendations: params.get('view') === 'recommendations',
    /** The stack page, ?view=stack (ADR: The stack has a page of its own). */
    stack: params.get('view') === 'stack',
    /** The software factory, ?view=factory, its History tab and a lane's page (ADR: The software factory is a page of its own). */
    factory: params.get('view') === 'factory',
    /** About Steven, ?view=about, and the window's old address, ?doc=author, which lands on it. */
    about: aboutAsked(params),
    /** The Admin card an address names (?view=admin&card=timing&pin=errors), resolved once. */
    card,
    pin: pinFromAddress(params.get('pin')),
  };
}

/**
 * Whether the address asks for About Steven: ?view=about, or ?doc=author, the address the window had, so a link already
 * sent opens the page (ADR: The sidebar, the addendum on About Steven as a page).
 */
export function aboutAsked(params: URLSearchParams): boolean {
  return params.get('view') === 'about' || params.get('doc') === 'author';
}

/**
 * The open page's own parts of the address, as a query: on the blog its list filter and a post's slide, on the review
 * route the first screen it was sent for (ADR: The review route gives a reason before it asks), on the factory its tab,
 * window and lane; "" anywhere else.
 */
export function pageQueryFrom(params: URLSearchParams): string {
  const own = new URLSearchParams();
  const view = params.get('view');
  const parts =
    view === 'blog'
      ? [...FILTER_PARTS, 'slide']
      : view === 'review'
        ? ['for']
        : view === 'factory'
          ? FACTORY_PARTS
          : [];
  for (const part of parts) {
    const value = params.get(part);
    if (value !== null && value !== '') own.set(part, value);
  }
  return own.toString();
}

/**
 * The inventory's part of an address: all of it, but nothing on the blog's page, whose q and sort are the blog's own
 * (?view=blog&q=onion&sort=read), so a blog address never filters the vehicles or opens the inventory under the blog;
 * nor on the factory's, whose parts are its own too.
 */
export function inventoryPart(params: URLSearchParams): URLSearchParams {
  const view = params.get('view');
  return view === 'blog' || view === 'factory' ? new URLSearchParams() : params;
}

/** The post a ?view=blog&post= address names, when its slug is one; null otherwise. */
export function blogPostFrom(params: URLSearchParams): string | null {
  const post = params.get('post');
  return params.get('view') === 'blog' && post !== null && /^[a-z0-9]+(-[a-z0-9]+)*$/.test(post)
    ? post
    : null;
}

/** The query the page opened on, as the views read it (viewSearch): the address bar's path and query in a browser, nothing where there is no window. */
export function browserSearch(): string {
  return typeof window === 'undefined'
    ? ''
    : viewSearch(window.location.pathname, window.location.search);
}
// #endregion first-address
