/**
 * Does:      The head a link preview reads for the pages a reader is sent to (ADR: The public face): home (any address
 *            with no view and no doc, a tagged one too), the review route (and its mirror at for=ai), the blog, one post,
 *            About Steven, the recommendations and Quality each get their own title, description and address in every
 *            tag an unfurler reads, in the pages' own words. Every other address keeps the head the build wrote.
 * Does not:  Read anything itself (the renderer hands it the posts it keeps and the recommendations' count), or touch
 *            the picture: the preview card stays the one the build draws.
 */

/** The address every canonical link is written against. */
export const SITE = 'https://theyard.stevenstout.biz';

import type { BlogImage } from '../src/lib/blog';

/** What a post lends its preview, and its hook's first image (ADR-132). */
export type PostHead = { slug: string; title: string; summary: string; image?: BlogImage | null };

/** One page's head: its title, a description of 160 characters or fewer, and its own address. */
export type Head = { title: string; description: string; path: string };

/** Home, in the hero's own words; a tagged link (/?r=abc123) is home too. */
const HOME: Head = {
  title: 'Built with AI. Gated so quality never slides.',
  description:
    'Lead / Staff .NET engineer, remote. One engineer, an AI agent and a gate that checks quality on every release. Every result public, the worst days included.',
  path: '/',
};

/** The review route's head; its title is the preview card's headline too (docs/images/og.mjs reads it here). */
const REVIEW: Head = {
  title: 'Production .NET that stays up. Built with AI, measured on every version.',
  description:
    '200+ production releases, none took the platform down. I build with AI and measure quality on every version. See the proof on the running system in two minutes.',
  path: '/?view=review',
};

/** The mirror, reached only by a link sent for outreach about AI (ADR: The review route gives a reason before it asks). */
const REVIEW_AI: Head = {
  title: 'Shipping with AI without losing quality',
  description:
    'Claude writes most of the code and I decide what ships. Every push goes through one gate. See what this version had to pass, on the running system.',
  path: '/?view=review&for=ai',
};

const BLOG: Head = {
  title: 'Blog',
  description:
    'Everything I post on LinkedIn, kept here in full with the code and the live pages it talks about.',
  path: '/?view=blog',
};

const AUTHOR: Head = {
  title: 'About Steven',
  description:
    'Lead / Staff .NET engineer. St. Louis area, Central time, fully remote for seven years.',
  path: '/?view=about',
};

const QUALITY: Head = {
  title: 'Quality you can watch',
  description:
    'AI made me fast. For two weeks in October it also let the code slip where no test was looking, so I built a ratchet.',
  path: '/?doc=quality',
};

/** The recommendations page, titled as its H1 is, with the count the renderer hands in. */
const recommendationsHead = (count: number): Head => ({
  title: `${count} people who worked with Steven`,
  description:
    "In their own words, from LinkedIn. Each one is on the writer's own LinkedIn page and on Steven's, so nothing on this page has to be taken on trust.",
  path: '/?view=recommendations',
});

/** Cut at a word so the description stays inside what unfurlers show. */
function clip(text: string, limit = 160): string {
  if (text.length <= limit) return text;
  const cut = text.slice(0, limit - 3);
  return `${cut.slice(0, cut.lastIndexOf(' '))}...`;
}

/**
 * The head for an address, or null when the build's own head is right for it.
 * @param search the address's query, with or without its "?"
 * @param posts the published posts the renderer keeps
 * @param recommendations how many recommendations the page draws: the renderer's own read, else the build's count
 */
export function headFor(
  search: string,
  posts: readonly PostHead[],
  recommendations: number
): Head | null {
  const query = new URLSearchParams(search.replace(/^\?/, ''));
  const view = query.get('view');
  const doc = query.get('doc');
  if (view === 'review') return query.get('for') === 'ai' ? REVIEW_AI : REVIEW;
  if (view === 'blog') {
    const post = posts.find((each) => each.slug === query.get('post'));
    return post
      ? {
          title: post.title,
          description: clip(post.summary),
          path: `/?view=blog&post=${encodeURIComponent(post.slug)}`,
        }
      : BLOG;
  }
  if (view === 'about' || doc === 'author') return AUTHOR;
  if (doc === 'quality') return QUALITY;
  if (view === 'recommendations') return recommendationsHead(recommendations);
  return view === null && doc === null ? HOME : null;
}

const attribute = (text: string) =>
  text.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

/**
 * The page's head with this page's title, description and address in place of the build's, in the title and in
 * every description, address and title tag an unfurler reads.
 * @param html the page as the API serves it, or the part of it above #root
 * @param head this page's head
 */
export function withHead(html: string, head: Head): string {
  const title = attribute(`${head.title} | Steven Stout`);
  const description = attribute(head.description);
  const address = attribute(SITE + head.path);
  return html
    .replace(/<title>[^<]*<\/title>/, () => `<title>${title}</title>`)
    .replace(
      /(<meta\s+name="description"\s+content=")[^"]*(")/,
      (_, open: string, close: string) => open + description + close
    )
    .replace(
      /(<link rel="canonical" href=")[^"]*(")/,
      (_, open: string, close: string) => open + address + close
    )
    .replace(
      /(<meta property="og:url" content=")[^"]*(")/,
      (_, open: string, close: string) => open + address + close
    )
    .replace(
      /(<meta property="og:title" content=")[^"]*(")/,
      (_, open: string, close: string) => open + title + close
    )
    .replace(
      /(<meta\s+property="og:description"\s+content=")[^"]*(")/,
      (_, open: string, close: string) => open + description + close
    )
    .replace(
      /(<meta name="twitter:title" content=")[^"]*(")/,
      (_, open: string, close: string) => open + title + close
    )
    .replace(
      /(<meta\s+name="twitter:description"\s+content=")[^"]*(")/,
      (_, open: string, close: string) => open + description + close
    );
}
