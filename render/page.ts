/**
 * Does:      Reads the page the API serves (index.html, built with the bundle it names) and the build the API runs, keeps
 *            them for a few seconds, and cuts the page at #root, where a drawn page goes; and keeps the published
 *            posts' titles, summaries, days and tags the same way, for a post's link preview, and each document's
 *            title and first paragraph, for its page's head; and the newest three posts, which the no-JavaScript
 *            summary lists (withLatest).
 * Does not:  Draw anything (render.ts does) or read a store: it asks the API what any browser can ask it.
 * Used by:   render.ts, render.test.ts.
 */

import type { BlogImage } from '../src/lib/blog';
import type { PostHead } from './heads';
import { docHeadFrom, type DocHead } from './docHead';

// #region the-page
/** The page the API serves, cut where #root's drawing goes, with the build that served it. */
export type ServedPage = {
  /** The whole page as the API serves it: what a visitor gets when nothing is drawn here. */
  html: string;
  /** Everything up to #root, sent at once so the browser starts on the stylesheet and the bundle. */
  before: string;
  /** Everything after #root, sent after the drawing and the first load. */
  after: string;
  /** The build the API reports, which this service must match before it draws (render.ts). */
  version: string;
  commit: string;
};

/** The page marks where #root starts and ends with these two comments (index.html). */
export const ROOT_START = '<!-- #region root -->';
export const ROOT_END = '<!-- #endregion root -->';

/**
 * Cuts the served page at #root. The page's own marks say where; a page
 * without them (an older build) cannot be cut, and is served as it is.
 * @param html the page the API served
 */
export function cutAtRoot(html: string): { before: string; after: string } | null {
  const start = html.indexOf(ROOT_START);
  const end = html.indexOf(ROOT_END);
  if (start < 0 || end < start) return null;
  return { before: html.slice(0, start + ROOT_START.length), after: html.slice(end) };
}

/** How long a read of the page and the build is kept: a roll is seen within this long. */
const KEEP_MS = 15_000;

/** How long a read that failed is kept, so an API that is back is drawn for again at once. */
const KEEP_FAILED_MS = 2_000;

/** The agent on every read this service makes, so the Site activity card counts them as the site's own. */
export const SELF_READ = 'TheYard-SelfRead/1 (render)';

/**
 * The page and the build at one API origin, read at most once every fifteen
 * seconds per origin. The page is read from the API itself rather than built
 * into this service, so the bundle it names is always the bundle that API
 * serves: a roll of the API changes the page here within fifteen seconds. Null
 * when the API does not answer, or answers without the marks.
 */
export function servedPages(read: typeof fetch = fetch) {
  const kept = new Map<string, { at: number; page: Promise<ServedPage | null> }>();
  return (apiOrigin: string): Promise<ServedPage | null> => {
    const hit = kept.get(apiOrigin);
    if (hit && Date.now() - hit.at < KEEP_MS) return hit.page;
    const page = readServedPage(read, apiOrigin);
    const entry = { at: Date.now(), page };
    kept.set(apiOrigin, entry);
    void page.then((answer) => {
      if (answer === null) entry.at = Date.now() - KEEP_MS + KEEP_FAILED_MS;
    });
    return page;
  };
}

/** What the API answered a post's read with when it said the blog has no such post: a 404, and nothing else. */
export const NOT_FOUND = 'not-found';

/** A post's read: the post, NOT_FOUND when the API answered 404, or null when the read missed. */
export type PostRead = PostHead | typeof NOT_FOUND | null;

/**
 * The post an address names, as its head and its hook need it (its title, summary and first image), read from its own
 * route at one API origin at most once every fifteen seconds, so a post's link preview carries its own title (ADR:
 * The public face) and its hook draws on the first screen with no read in the browser (ADR-132). NOT_FOUND when the
 * API answered 404, the one answer that says the blog has no such post; null when the read missed (a timeout, an
 * error, any other status), which says nothing about the post: the head then keeps the post's own address.
 */
export function keptPost(read: typeof fetch = fetch) {
  const kept = new Map<string, { at: number; post: Promise<PostRead> }>();
  return (apiOrigin: string, slug: string): Promise<PostRead> => {
    const key = `${apiOrigin} ${slug}`;
    const hit = kept.get(key);
    kept.delete(key); // set again below, so the Map's order is the order the posts were last asked in
    if (hit && Date.now() - hit.at < KEEP_MS) {
      kept.set(key, hit);
      return hit.post;
    }
    if (kept.size >= KEPT_POSTS) kept.delete(kept.keys().next().value!);
    const post = read(`${apiOrigin}/api/blog/posts/${encodeURIComponent(slug)}`, {
      headers: { 'User-Agent': SELF_READ },
      signal: AbortSignal.timeout(2_000),
    })
      .then((r) => (r.status === 404 ? NOT_FOUND : r.ok ? r.json() : null))
      .then(
        (
          body:
            | (PostHead & { images?: BlogImage[]; published_at?: string; tags?: string[] })
            | typeof NOT_FOUND
            | null
        ) =>
          body === NOT_FOUND
            ? NOT_FOUND
            : body
              ? {
                  slug: body.slug,
                  title: body.title,
                  summary: body.summary,
                  image: body.images?.[0] ?? null,
                  publishedAt: body.published_at,
                  tags: body.tags ?? [],
                }
              : null
      )
      .catch(() => null);
    kept.set(key, { at: Date.now(), post });
    return post;
  };
}

/**
 * The head of the document an address names, its H1 and first paragraph, read from its own route at one API origin at
 * most once every fifteen seconds, so a document's page carries its own title and description (ADR: Search engines
 * are told about every post, the addendum on the documents). Null when the API does not answer or has no such
 * document: the head then names the catalogue's title.
 */
export function keptDoc(read: typeof fetch = fetch) {
  const kept = new Map<string, { at: number; head: Promise<DocHead | null> }>();
  return (apiOrigin: string, slug: string, url: string): Promise<DocHead | null> => {
    const key = `${apiOrigin} ${slug}`;
    const hit = kept.get(key);
    if (hit && Date.now() - hit.at < KEEP_MS) return hit.head;
    const head = read(`${apiOrigin}${url}`, {
      headers: { 'User-Agent': SELF_READ },
      signal: AbortSignal.timeout(2_000),
    })
      .then((r) => (r.ok ? r.text() : null))
      .then((markdown) => (markdown === null ? null : docHeadFrom(slug, markdown)))
      .catch(() => null);
    kept.set(key, { at: Date.now(), head });
    return head;
  };
}

/** One post as the no-JavaScript summary lists it. */
export type LatestLink = { slug: string; title: string };

/** How many of the newest posts the no-JavaScript summary lists. */
export const LATEST_LINKS = 3;

/** How long the newest posts are kept: a post saved by the operator is in the summary within a minute. */
const KEEP_LATEST_MS = 60_000;

/** Where the newest posts go in the no-JavaScript summary (index.html, inside its list). */
export const LATEST_MARK = '<!-- latest-posts -->';

/**
 * The newest three posts at one API origin, read from the blog's first page at most once a minute an origin, so the
 * summary a crawler reads without JavaScript links the newest writing with no release (ADR: Search engines are told
 * about every post, the addendum on the feed and the ping). Empty when the blog does not answer.
 */
export function keptLatest(read: typeof fetch = fetch) {
  const kept = new Map<string, { at: number; posts: Promise<LatestLink[]> }>();
  return (apiOrigin: string): Promise<LatestLink[]> => {
    const hit = kept.get(apiOrigin);
    if (hit && Date.now() - hit.at < KEEP_LATEST_MS) return hit.posts;
    const posts = read(`${apiOrigin}/api/blog/posts`, {
      headers: { 'User-Agent': SELF_READ },
      signal: AbortSignal.timeout(2_000),
    })
      .then((r) => (r.ok ? r.json() : null))
      .then((body: { cards?: LatestLink[] } | null) =>
        (body?.cards ?? []).slice(0, LATEST_LINKS).map(({ slug, title }) => ({ slug, title }))
      )
      .catch(() => [] as LatestLink[]);
    const entry = { at: Date.now(), posts };
    kept.set(apiOrigin, entry);
    void posts.then((found) => {
      if (found.length === 0) entry.at = Date.now() - KEEP_LATEST_MS + KEEP_FAILED_MS;
    });
    return posts;
  };
}

/**
 * The page after #root with the newest posts in the no-JavaScript summary's list, each its title linked to its
 * canonical path; the page as it is when it has no mark or there are no posts. A browser that runs JavaScript never
 * shows the summary, so the drawn page is unchanged.
 * @param after the page after #root
 * @param posts the newest posts, newest first
 */
export function withLatest(after: string, posts: LatestLink[]): string {
  if (posts.length === 0 || !after.includes(LATEST_MARK)) return after;
  const items = posts
    .map(
      (post) =>
        `<li><a href="/?view=blog&amp;post=${encodeURIComponent(post.slug)}">${escapeHtml(post.title)}</a></li>`
    )
    .join('');
  return after.replace(LATEST_MARK, items);
}

function escapeHtml(text: string): string {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

/** The most posts the service keeps a head for at once: every post a burst of shared links names, and a stop on made-up ones. */
export const KEPT_POSTS = 64;

async function readServedPage(read: typeof fetch, apiOrigin: string): Promise<ServedPage | null> {
  try {
    const headers = { 'User-Agent': SELF_READ };
    const signal = AbortSignal.timeout(10_000);
    const [build, html] = await Promise.all([
      read(`${apiOrigin}/api/version`, { headers, signal }).then((r) => (r.ok ? r.json() : null)),
      read(`${apiOrigin}/`, { headers, signal }).then((r) => (r.ok ? r.text() : null)),
    ]);
    const cut = html ? cutAtRoot(html) : null;
    if (!build || !html || !cut) return null;
    return { html, ...cut, version: String(build.version), commit: String(build.commit) };
  } catch {
    return null;
  }
}
// #endregion the-page
