/**
 * Does:      Says what a page request answers around its drawing (ADR: Search engines are told about every post, the
 *            addendum on one address for one page): 404 with noindex for an address no page has, the page sent while
 *            the API runs another build, with the address's own head and, off home, nothing in #root, the site and
 *            the page a request's path names (/site/<name>/blog/<slug>), the robots header that path earns, and where
 *            an old blog address now lives.
 * Does not:  Draw, read the API, or choose a head (heads.ts does); the body of a 404 stays the page the app draws.
 * Used by:   render.ts, entry.ts, pageAnswer.test.ts.
 */
import { blogPostFrom } from '../src/app/firstAddress';
import { docKeyForSlug } from '../src/library/addresses';
import { withHead, type Head } from './heads';
import { NOT_FOUND, type PostRead, type ServedPage } from './page';

// #region unknown-addresses
/** Every view the client reads from ?view= (firstAddress.ts, and inventory.ts's opensInventory); any other is no page. */
export const VIEWS: ReadonlySet<string> = new Set([
  'about',
  'account',
  'admin',
  'blog',
  'factory',
  'inventory',
  'recommendations',
  'review',
  'stack',
]);

/** The header that keeps an answer out of a search engine's index, and its one value here. */
export const ROBOTS_HEADER = 'X-Robots-Tag';
export const NO_INDEX = 'noindex';

/** A part of the query that is there and says something: an empty ?view= names nothing, so it asks for nothing. */
function named(query: URLSearchParams, part: string): string | null {
  const value = query.get(part);
  return value === null || value === '' ? null : value;
}

/**
 * Whether an address names a page the site does not have: a view the client does not read, a document the catalogue
 * does not know (?doc=author is About Steven's old address), or on the blog a post that is not a slug or that the API
 * answered 404 for. A post read that missed is not an answer about the post, so it is never one of these.
 * @param search the address's query, with or without its "?"
 * @param post what the read of the post the address names answered, or null when it names none or the read missed
 */
export function isUnknownAddress(search: string, post: PostRead): boolean {
  const query = new URLSearchParams(search.replace(/^\?/, ''));
  const view = named(query, 'view');
  const doc = named(query, 'doc');
  if (view !== null && !VIEWS.has(view)) return true;
  if (doc !== null && doc !== 'author' && docKeyForSlug(doc) === null) return true;
  if (view !== 'blog' || named(query, 'post') === null) return false;
  return blogPostFrom(query) === null || post === NOT_FOUND;
}
// #endregion unknown-addresses

// #region other-build
/** Home, as heads.ts reads it: no view and no document, whatever else the query carries (a tagged home is home). */
export function isHome(search: string): boolean {
  const query = new URLSearchParams(search.replace(/^\?/, ''));
  return query.get('view') === null && query.get('doc') === null;
}

/**
 * The page sent while the API runs another build, which the browser draws. Home is the API's page as it is, with the
 * landing the build drew. Any other address gets its own head, written as a drawn page's is, and an empty #root, so a
 * crawler never reads home's words under another page's address; a person sees no change, because index.html hides
 * that landing off home and mount.tsx clears it.
 * @param page the API's page
 * @param search the address's query
 * @param head the address's head, or null when the build's head is right for it
 */
export function otherBuildPage(page: ServedPage, search: string, head: Head | null): string {
  if (isHome(search)) return page.html;
  const before = head ? withHead(page.before, head) : page.before;
  return `${before}\n    <div id="root"></div>\n    ${page.after}`;
}
// #endregion other-build

// #region page-paths
/** The paths a page is asked on: the bare one or /site/<name>, each alone or with /blog, or /blog/ and one segment. */
const PAGE_PATH = /^(?:\/site\/([a-z]+))?(\/blog(?:\/[^/]+)?)?\/?$/;

/**
 * The site a page path names and the page's own path under it, or null when the path is no page of this service's:
 * /site/sql/blog/<slug> is the sql site's /blog/<slug>, and the bare /blog forms are the first site's, the browser
 * suite's one-machine door. /blog/images/<name> has two segments and is never a page: the API serves the pictures.
 * @param pathname the request's path
 */
export function pagePath(pathname: string): { site: string | null; path: string } | null {
  const match = PAGE_PATH.exec(pathname);
  return match ? { site: match[1] ?? null, path: match[2] ?? '/' } : null;
}
// #endregion page-paths

// #region moved
/**
 * Where an old blog address now lives, or null when it is not one: /?view=blog moves to /blog and
 * /?view=blog&post=<slug> to /blog/<slug>, by a 301 (ADR: Posts live at /blog/slug). The Location is a path, so each
 * site's name keeps its own host; view and post leave the query and every other part stays, in its order, so a tagged
 * link's r= reaches the page that reports it. A post value that is not a slug moves nowhere: it is answer 404's.
 * @param pathname the page's own path
 * @param search the address's query, with or without its "?"
 */
export function movedTo(pathname: string, search: string): string | null {
  const query = new URLSearchParams(search.replace(/^\?/, ''));
  if (pathname !== '/' || query.get('view') !== 'blog') return null;
  const post = named(query, 'post');
  const slug = blogPostFrom(query);
  if (post !== null && slug === null) return null;
  const rest = new URLSearchParams(
    [...query].filter(([part]) => part !== 'view' && part !== 'post')
  );
  const path = slug === null ? '/blog' : `/blog/${slug}`;
  return rest.size > 0 ? `${path}?${rest}` : path;
}
// #endregion moved

// #region robots
/**
 * The robots header a page earns by the path it was asked on (server.mjs): none for the main site, the first name in
 * YARD_SITES, asked by its own path /site/<name>; noindex for every other site, which is not the one a search engine
 * should list, and for the bare path, which only a visit to this service's own address asks: the edge always names
 * the site.
 * @param site the site the path names, or null for the bare path
 * @param main the first name in YARD_SITES
 */
export function robotsFor(site: string | null, main: string | undefined): string | null {
  return site !== null && site === main ? null : NO_INDEX;
}
// #endregion robots
