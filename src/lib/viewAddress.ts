/**
 * Does:      Reads the address as the views read it (ADR: Search engines are told about every post, the addendum on one
 *            address for one page): the path and the query together into the one query every view, the rendering
 *            service and the first load compare, so the blog at /blog and a post at /blog/<slug> read as their query;
 *            and writes a view's query back as an address.
 * Does not:  Read or write the address bar itself (useAddressBar.ts does), or import anything from React.
 * Used by:   firstAddress.ts, useAddressBar.ts, useBlogReport.ts, useLandOnSection.ts, render.ts, viewAddress.test.ts,
 *            strengths.test.ts.
 */

/** The blog's own path, and a post's under it: one segment, whatever it holds, so a made-up one is a 404 and not home. */
const BLOG_PATH = /^\/blog(?:\/([^/]+))?\/?$/;

/** A path segment as the reader typed it, decoded; as it is when it does not decode. */
function decoded(segment: string): string {
  try {
    return decodeURIComponent(segment);
  } catch {
    return segment;
  }
}

/**
 * The address's query as the views read it, with no "?": the query itself, and on a /blog path the view and the post
 * the path names in front of it, so /blog/<slug>?slide=3 reads as view=blog&post=<slug>&slide=3, the query its old
 * address carried.
 * @param pathname the address's path
 * @param search the address's query, with or without its "?"
 */
export function viewSearch(pathname: string, search: string): string {
  const query = search.replace(/^\?/, '');
  const blog = BLOG_PATH.exec(pathname);
  if (!blog) return query;
  const named = new URLSearchParams({ view: 'blog' });
  if (blog[1] !== undefined) named.set('post', decoded(blog[1]));
  return query ? `${named}&${query}` : named.toString();
}

/**
 * The address a view's query is written at: the blog and a post at their paths, /blog and /blog/<slug>, with the rest
 * of the query after them; any other view's query at the site's root, and the root alone for home, so a page opened at
 * a path never keeps the path under another view's query.
 * @param query the views' query, with no "?"
 */
export function addressOf(query: string): string {
  const params = new URLSearchParams(query);
  if (params.get('view') !== 'blog') return query ? `/?${query}` : '/';
  // The blog's own address is its path (ADR: Posts live at /blog/slug): view and post become the path.
  const post = params.get('post');
  const rest = new URLSearchParams(
    [...params].filter(([part]) => part !== 'view' && part !== 'post')
  );
  const path = post ? `/blog/${encodeURIComponent(post)}` : '/blog';
  return rest.size > 0 ? `${path}?${rest}` : path;
}
