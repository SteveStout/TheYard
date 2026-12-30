/**
 * Does:      The head a link preview and a search engine read for the pages a reader is sent to (ADR: The public face):
 *            home (any address with no view and no doc, a tagged one too), the review route (and its mirror at for=ai),
 *            the blog, one post as an article, About Steven, the recommendations, the stack, Quality and every other
 *            document each get their own title, description and address in every tag an unfurler reads, in the pages'
 *            own words (ADR: Search engines are told about every post, the addendum on the documents). Every other
 *            address keeps the head the build wrote.
 *            A post whose read missed keeps its own address with the blog's words; no content address ever names another.
 * Does not:  Read anything itself (the renderer hands it the posts and the document it keeps and the recommendations'
 *            count), or touch the picture: the preview card stays the one the build draws.
 */

/** The address every canonical link is written against. */
export const SITE = 'https://theyard.stevenstout.biz';

import type { BlogImage } from '../src/lib/blog';
import { DOCS, type DocKey } from '../src/library/documents';
import { docKeyForSlug } from '../src/library/addresses';
import { blogPostFrom } from '../src/app/firstAddress';
import { clipUnder, type DocHead } from './docHead';

/** What a post lends its preview, its hook's first image (ADR-132), and what it lends its article tags. */
export type PostHead = {
  slug: string;
  title: string;
  summary: string;
  image?: BlogImage | null;
  /** When it was published, as the API writes it: an ISO 8601 instant. */
  publishedAt?: string;
  /** Its tags as the blog's store keeps them (blogtags1128): the article's keywords. */
  tags?: readonly string[];
};

/** A post's article facts: when it was published and changed, its keywords, and its cover's full-size address. */
export type Article = {
  published: string;
  modified: string;
  tags: readonly string[];
  cover?: string;
};

/**
 * One page's head: its title, a description of 160 characters or fewer, and its own address. A page whose tab says
 * something else than its preview names it in documentTitle; a post is an article.
 */
export type Head = {
  title: string;
  description: string;
  path: string;
  documentTitle?: string;
  article?: Article;
};

/** Home, in the hero's own words; a tagged link (/?r=abc123) is home too. Its tab carries the words a search is made of. */
const HOME: Head = {
  title: 'Built with AI. Gated so quality never slides.',
  description:
    "Steven Stout's portfolio: Staff .NET engineer and technical lead, St. Louis area, remote. C#, ASP.NET Core, Azure, React, built with AI behind a quality gate.",
  path: '/',
  documentTitle: 'Steven Stout, Staff Software Engineer (.NET, C#, Azure, React)',
};

/** The review route's head; its title is the preview card's headline too (docs/images/og.mjs reads it here). */
const REVIEW: Head = {
  title: 'Production .NET that stays up. Built with AI, measured on every version.',
  description:
    'Staff .NET engineer and technical lead. 200+ production releases, none took the platform down. See the proof on the running system in two minutes.',
  path: '/?view=review',
};

/** The mirror, reached only by a link sent for outreach about AI (ADR: The review route gives a reason before it asks). */
const REVIEW_AI: Head = {
  title: 'Shipping with AI without losing quality',
  description:
    'Claude writes most of the code and I decide what ships. Every push goes through one gate. See what this version had to pass, on the running system.',
  path: '/?view=review&for=ai',
};

/** The blog index; its tab names the topics a search is made of, and the page's own lede (BLOG_LEDE) stays his. */
const BLOG: Head = {
  title: 'Blog',
  description:
    'Steven Stout on .NET, C#, Azure, software architecture and building with AI: every LinkedIn post in full, with the code and live pages behind it.',
  path: '/blog',
  documentTitle: 'Blog on .NET, Azure and building with AI | Steven Stout',
};

const AUTHOR: Head = {
  title: 'About Steven',
  description: 'Staff .NET engineer. St. Louis area, Central time, fully remote for seven years.',
  path: '/?view=about',
};

const QUALITY: Head = {
  title: 'Quality you can watch',
  description:
    'AI made me fast. For two weeks in October it also let the code slip where no test was looking, so I built a ratchet.',
  path: '/?doc=quality',
};

/** The stack page, titled as the sidebar names it, with its one line and what the table lists. */
const STACK: Head = {
  title: 'Tech stack',
  description:
    'What TheYard runs on, with the file that proves each line: .NET 11, C#, React, TypeScript, Azure SQL Database and Azure Cosmos DB on Azure.',
  path: '/?view=stack',
};

/** The software factory, titled as its H1 is, with its lede: one page for the Live tab, its History and a lane. */
const FACTORY: Head = {
  title: 'My software factory, built by AI',
  description:
    'I designed it and set the rules. AI built it, and it builds this site. A lane is one job given to Claude, taken from prompt to live.',
  path: '/?view=factory',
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

/** An address the API hands out, on the site's own name when it is a path. */
const absolute = (url: string) => (url.startsWith('/') ? SITE + url : url);

/** A post's own address, the one its canonical link names whether or not its read answered. */
export const postPath = (slug: string) => `/blog/${encodeURIComponent(slug)}`;

/** A post's head: its own title and summary, as an article dated the day it was published, with its cover. */
function postHead(post: PostHead): Head {
  const published = post.publishedAt ? new Date(post.publishedAt) : null;
  const day = published && !Number.isNaN(published.getTime()) ? published.toISOString() : null;
  const cover = post.image?.url ? { cover: absolute(post.image.url) } : {};
  return {
    title: post.title,
    description: clip(post.summary),
    path: postPath(post.slug),
    // The store keeps no time a post was last changed: a body saved again is the same post, so modified is published.
    ...(day ? { article: { published: day, modified: day, tags: post.tags ?? [], ...cover } } : {}),
  };
}

/** A document's head: its H1 and its first paragraph when the renderer read it, else the catalogue's title. */
function documentHead(key: DocKey, slug: string, doc: DocHead | null): Head {
  const read = doc?.slug === slug ? doc : null;
  return {
    title: read?.title ?? DOCS[key].title,
    description:
      read?.description || clipUnder(`${DOCS[key].title}, a document of TheYard by Steven Stout.`),
    path: `/?doc=${encodeURIComponent(slug)}`,
  };
}

/**
 * The head for an address, or null when the build's own head is right for it.
 * @param search the address's query, with or without its "?"
 * @param posts the published posts the renderer keeps
 * @param recommendations how many recommendations the page draws: the renderer's own read, else the build's count
 * @param doc the head the renderer read out of the document the address names, or null when it has none
 */
export function headFor(
  search: string,
  posts: readonly PostHead[],
  recommendations: number,
  doc: DocHead | null = null
): Head | null {
  const query = new URLSearchParams(search.replace(/^\?/, ''));
  const view = query.get('view');
  const slug = query.get('doc');
  if (view === 'review') return query.get('for') === 'ai' ? REVIEW_AI : REVIEW;
  if (view === 'blog') {
    const post = posts.find((each) => each.slug === query.get('post'));
    if (post) return postHead(post);
    // A post whose read missed is still that post: the blog's words, under the post's own address, never another page's.
    const named = blogPostFrom(query);
    return named === null ? BLOG : { ...BLOG, path: postPath(named) };
  }
  if (view === 'about' || slug === 'author') return AUTHOR;
  if (slug === 'quality') return QUALITY;
  if (view === 'recommendations') return recommendationsHead(recommendations);
  if (view === 'stack') return STACK;
  if (view === 'factory') return FACTORY;
  const key = docKeyForSlug(slug);
  if (view === null && key !== null && slug !== null) return documentHead(key, slug, doc);
  return view === null && slug === null ? HOME : null;
}

const attribute = (text: string) =>
  text.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

/** The id of the Person every page's structured data names (index.html, AboutPage.cs). */
export const AUTHOR_ID = `${SITE}/about#steven-stout`;

/**
 * A post's BlogPosting, as a search engine reads an article: its headline, description, the two days, its pictures (the
 * cover's full size first when it has one, then the card its preview carries; the preview itself keeps the card, since a
 * portrait slide crops badly in a link preview), its own address and its author by the Person's id. Written as JSON with no "<" in it, so no text in
 * a title can close the script it sits in.
 */
export function blogPosting(head: Head & { article: Article }, image: string | null): string {
  const address = SITE + head.path;
  const posting = {
    '@context': 'https://schema.org',
    '@type': 'BlogPosting',
    headline: head.title,
    description: head.description,
    datePublished: head.article.published,
    dateModified: head.article.modified,
    ...(image ? { image: head.article.cover ? [head.article.cover, image] : image } : {}),
    url: address,
    mainEntityOfPage: { '@type': 'WebPage', '@id': address },
    author: { '@id': AUTHOR_ID },
    ...(head.article.tags.length > 0 ? { keywords: head.article.tags.join(', ') } : {}),
  };
  return JSON.stringify(posting).replace(/</g, '\\u003c');
}

/** A post's article tags, written after og:type: the two days, then one tag line per tag. */
function articleTags(article: Article): string {
  const tags = article.tags.map(
    (tag) => `\n    <meta property="article:tag" content="${attribute(tag)}" />`
  );
  return (
    `\n    <meta property="article:published_time" content="${attribute(article.published)}" />` +
    `\n    <meta property="article:modified_time" content="${attribute(article.modified)}" />` +
    tags.join('')
  );
}

/**
 * The page's head with this page's title, description and address in place of the build's, in the title and in
 * every description, address and title tag an unfurler reads; a post's head is an article, with its days, its tags
 * and its BlogPosting.
 * @param html the page as the API serves it, or the part of it above #root
 * @param head this page's head
 */
export function withHead(html: string, head: Head): string {
  const title = attribute(`${head.title} | Steven Stout`);
  const tab = head.documentTitle === undefined ? title : attribute(head.documentTitle);
  const description = attribute(head.description);
  const address = attribute(SITE + head.path);
  const drawn = html
    .replace(/<title>[^<]*<\/title>/, () => `<title>${tab}</title>`)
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
  const article = head.article;
  if (article === undefined) return drawn;
  const image = /<meta property="og:image" content="([^"]*)"/.exec(drawn)?.[1] ?? null;
  return drawn
    .replace(
      /<meta property="og:type" content="[^"]*" \/>/,
      () => `<meta property="og:type" content="article" />${articleTags(article)}`
    )
    .replace(
      '</head>',
      () =>
        `  <script type="application/ld+json">${blogPosting({ ...head, article }, image)}</script>\n  </head>`
    );
}
