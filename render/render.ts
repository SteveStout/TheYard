/**
 * Does:      Answers one page request for the rendering service: reads what the address needs from the API, draws the site
 *            with it, and streams the page, the frame first. One function behind any door: App Service's Node server today,
 *            a Cloudflare Worker later.
 * Does not:  Listen for requests (server.mjs does), read a store, or answer anything but a page: assets and /api are the API's.
 * Used by:   entry.ts, render.test.ts.
 */
import { drawForTheService, firstLoadElement } from '../src/app/entry-server';
import { loadFirst } from './loaders';
import { headFor, withHead, type PostHead } from './heads';
import { blogPostFrom } from '../src/app/firstAddress';
import { RECOMMENDATION_PLACES, recommendationsAnswerFrom } from '../src/lib/recommendations';
import type { HookPost } from '../src/hooks/useFirstLoad';
import {
  keptDoc,
  keptLatest,
  keptPost,
  NOT_FOUND,
  servedPages,
  withLatest,
  type ServedPage,
} from './page';
import { isUnknownAddress, movedTo, NO_INDEX, otherBuildPage, ROBOTS_HEADER } from './pageAnswer';
import { docKeyForSlug } from '../src/library/addresses';
import { DOCS } from '../src/library/documents';
import { inlineScriptHashes, pageNonce, securityHeaders } from './security';
import { viewSearch } from '../src/lib/viewAddress';

// #region the-renderer
/** The build this service was made from; it draws only for an API running the same one. */
export type OwnBuild = { version: string; commit: string };

/** What the page says about how it was made, on a header a probe or a reader can see. */
export const RENDERED_HEADER = 'X-Yard-Rendered';

/** One page request: the address, the request's headers, the API that address is read from, and the site's store. */
export type Render = (
  url: string,
  headers: Headers,
  apiOrigin: string,
  store?: string | null
) => Promise<Response>;

/**
 * The renderer, made once per process.
 *
 * It draws only when the API runs the build it was made from. The page it
 * draws into is the API's own index.html, which names the API's bundle, and
 * React in that bundle takes the markup over only if this service drew it from
 * the same code; a service a version behind would draw markup the bundle throws
 * away. So until the two agree, during a roll, it sends the API's page with the
 * address's own head and the browser draws, as the site did before this service
 * existed (pageAnswer.ts, otherBuildPage).
 *
 * Every failure ends the same way: the API's page, as it is. A read that is
 * slow or fails leaves that view to the browser (loaders.ts); a component that
 * throws while drawing leaves the page to the browser. The one answer that is
 * not a page is an API that does not answer at all, which nothing here can draw
 * around: a 503 that says so.
 * @param own the build this service was made from
 * @param deadlineMs how long the API reads may take before the page is drawn without them
 */
export function createRenderer(
  own: OwnBuild,
  deadlineMs = 2_500,
  read: typeof fetch = fetch
): Render {
  const pageAt = servedPages(read);
  const postAt = keptPost(read);
  const docAt = keptDoc(read);
  const latestAt = keptLatest(read);
  // The API's page changes only with a roll, so its inline scripts' hashes are worked out once for each page read.
  const hashed = new WeakMap<ServedPage, Promise<string[]>>();
  const hashesOf = (page: ServedPage) => {
    if (!hashed.has(page)) hashed.set(page, inlineScriptHashes(page.html));
    return hashed.get(page)!;
  };
  return async (url, headers, apiOrigin, store = null) => {
    // An old blog address moves to its path before anything is read: it needs no read, and no build has to agree.
    const moved = movedTo(new URL(url).pathname, new URL(url).search);
    if (moved) {
      return new Response(null, {
        status: 301,
        headers: { Location: moved, 'Cache-Control': 'no-cache', [RENDERED_HEADER]: 'moved' },
      });
    }
    const asked = performance.now();
    const page = await pageAt(apiOrigin);
    // The page's own read is all a header can name: the reads behind the drawing finish after the headers have gone.
    const timing = `shell;dur=${Math.round((performance.now() - asked) * 10) / 10}`;
    if (!page) {
      return new Response('The API is not answering, so there is no page to send.', {
        status: 503,
        headers: {
          'Content-Type': 'text/plain; charset=utf-8',
          [RENDERED_HEADER]: 'no-api',
          'Retry-After': '10',
        },
      });
    }
    // The views' query: a /blog path reads as the blog's query, so it draws what its query twin draws (viewAddress.ts).
    const at = new URL(url);
    const search = viewSearch(at.pathname, at.search);
    const cookie = headers.get('cookie');
    const sameBuild = page.version === own.version && page.commit === own.commit;
    // The first load starts now, beside the read of a named post for the page's head, never after it.
    const loading = sameBuild
      ? loadFirst(search, cookie, apiOrigin, deadlineMs, read, store)
      : null;
    const latest = latestAt(apiOrigin);
    const named = blogPostFrom(new URLSearchParams(search));
    const docSlugAsked = new URLSearchParams(search).get('doc');
    const key = docKeyForSlug(docSlugAsked);
    // A document's head is read beside the first load too: its H1 and first paragraph name the page (heads.ts).
    const reading = key && docSlugAsked ? docAt(apiOrigin, docSlugAsked, DOCS[key].url) : null;
    const postRead = named ? await postAt(apiOrigin, named) : null;
    const posts = postRead !== null && postRead !== NOT_FOUND ? [postRead] : [];
    const doc = reading ? await reading : null;
    if (!loading) {
      // Another build draws nothing here, and never says 404: a renderer a build behind does not know what is new.
      const head = headFor(search, posts, RECOMMENDATION_PLACES, doc);
      return asServed(
        otherBuildPage(page, search, head),
        `other-build ${page.version}`,
        securityHeaders(await hashesOf(page), null)
      );
    }
    const head = headFor(search, posts, await recommendationsCount(search, loading), doc);
    // An address no page has answers 404 and is kept out of the index; its body is still the page the app draws.
    const unknown = isUnknownAddress(search, postRead);
    const headed = head ? { ...page, before: withHead(page.before, head) } : page;
    // The no-JavaScript summary lists the newest posts, so a crawler's first read carries them (withLatest).
    const shell = { ...headed, after: withLatest(headed.after, await latest) };
    // The post an address names goes into the first load from the posts already read for its head, so its hook is
    // drawn here and the browser asks for nothing to show it (ADR-132).
    const post = postFor(search, posts);
    const load = loading.then((first) => (post ? { ...first, post } : first));
    // A nonce for this page alone: React writes it on any script it streams, and the policy lets only it through.
    const nonce = pageNonce();
    return new Response(streamPage(shell, load, nonce), {
      status: unknown ? 404 : 200,
      headers: {
        ...(unknown ? { [ROBOTS_HEADER]: NO_INDEX } : {}),
        ...pageHeaders(cookie),
        ...securityHeaders(await hashesOf(page), nonce),
        'Server-Timing': timing,
      },
    });
  };
}

/**
 * How many recommendations the page's head names: on ?view=recommendations, the count of the answer the page is drawn
 * from; when that read has not answered, and on every other address, the build's own count of data/recommendations.json.
 */
export async function recommendationsCount(
  search: string,
  loading: Promise<{ recommendations?: unknown }>
): Promise<number> {
  if (new URLSearchParams(search).get('view') !== 'recommendations') return RECOMMENDATION_PLACES;
  return (
    recommendationsAnswerFrom((await loading).recommendations ?? null)?.count ??
    RECOMMENDATION_PLACES
  );
}

/** The post a /blog/<slug> address names, as its hook draws it, or null when the address names none the blog has. */
export function postFor(search: string, posts: readonly PostHead[]): HookPost | null {
  const slug = blogPostFrom(new URLSearchParams(search));
  const post = slug === null ? undefined : posts.find((each) => each.slug === slug);
  return post
    ? { slug: post.slug, title: post.title, summary: post.summary, image: post.image ?? null }
    : null;
}

// #region edge-copy
/** The cookie a session travels in, as the API names it (api/TheYard.Api/Shared/Auth/Tokens.cs); CacheHeaderTests holds the two names together. */
export const SESSION_COOKIE = 'theyard_session';

/**
 * How long the edge may answer an anonymous page from its own copy: ten
 * seconds fresh, then twenty more while it fetches a new one behind the
 * visitor. The browser is told nothing new and still asks every time; the
 * edge alone reads this header, as it does for the catalogue's two reads.
 */
export const EDGE_RULE = 'public, max-age=10, stale-while-revalidate=20';

/**
 * What the edge keys its copy on: the whole query, because each view is one,
 * and the session cookie, so a request that carries a session never meets a
 * copy drawn for nobody. The same header goes on every page, kept or not,
 * because the edge reads the first one it sees for an address and ignores the rest.
 */
export const EDGE_VARY = `query,cookie=${SESSION_COOKIE}`;

/**
 * The headers on a drawn page. A request with no Cookie header at all is
 * everybody's: its page is the same for every such visitor and the edge may
 * keep it. A request with any cookie is somebody's, and its page is answered
 * fresh and never stored anywhere shared, whatever the cookie turns out to be.
 * @param cookie the request's Cookie header, or null when it sent none
 */
export function pageHeaders(cookie: string | null): Record<string, string> {
  const anonymous = cookie === null;
  return {
    'Content-Type': 'text/html; charset=utf-8',
    'Cache-Control': anonymous ? 'no-cache' : 'private, no-cache',
    Vary: 'Cookie',
    'Netlify-CDN-Cache-Control': anonymous ? EDGE_RULE : 'private, no-store',
    'Netlify-Vary': EDGE_VARY,
    [RENDERED_HEADER]: 'drawn',
  };
}
// #endregion edge-copy

/** The page as the API serves it, but for what otherBuildPage writes: what the browser draws from nothing. */
function asServed(html: string, why: string, security: Record<string, string> = {}): Response {
  return new Response(html, {
    status: 200,
    headers: {
      'Content-Type': 'text/html; charset=utf-8',
      'Cache-Control': 'no-cache',
      [RENDERED_HEADER]: why,
      ...security,
    },
  });
}
// #endregion the-renderer

// #region the-stream
/**
 * The page in the order a browser can use it. Everything above #root goes at
 * once, before any read has answered, so the browser starts on the stylesheet,
 * the font and the bundle while the API is asked; then #root with the drawing;
 * then the first load the browser's React starts from; then the rest of the page.
 * A draw that fails before its frame is ready leaves #root empty with no first
 * load, and the browser draws it from nothing, as it did before.
 */
function streamPage(
  page: ServedPage,
  load: Promise<Awaited<ReturnType<typeof loadFirst>>>,
  nonce: string
) {
  const text = new TextEncoder();
  return new ReadableStream<Uint8Array>({
    async start(out) {
      out.enqueue(text.encode(page.before));
      let opened = false;
      try {
        const first = await load;
        const drawing = await drawForTheService(
          first,
          (error) => console.error('draw:', error),
          nonce
        );
        out.enqueue(text.encode('\n    <div id="root" data-drawn="server">'));
        opened = true;
        const reader = drawing.getReader();
        for (let part = await reader.read(); !part.done; part = await reader.read()) {
          out.enqueue(part.value);
        }
        out.enqueue(text.encode(`</div>\n    ${firstLoadElement(first)}\n    `));
      } catch (error) {
        console.error('page:', error);
        // With no first load beside it, the browser clears whatever was drawn and draws the page itself (mount.tsx).
        out.enqueue(text.encode(opened ? '</div>\n    ' : '\n    <div id="root"></div>\n    '));
      }
      out.enqueue(text.encode(page.after));
      out.close();
    },
  });
}
// #endregion the-stream
