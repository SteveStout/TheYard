import { describe, expect, it } from 'vitest';
import indexHtml from '../index.html?raw';
import { AUTHOR_ID, headFor, withHead, SITE } from './heads';
import { clipUnder, docHeadFrom } from './docHead';
import { DOCS } from '../src/library/documents';

const POSTS = [
  {
    slug: 'a-post',
    title: 'A post with a title',
    summary: 'What the post found, in one line.',
  },
];

/** The value of one tag in the page's head, read the way an unfurler reads it. */
function meta(html: string, pattern: RegExp): string | null {
  return html.match(pattern)?.[1] ?? null;
}

const read = {
  title: /<title>([^<]*)<\/title>/,
  description: /<meta\s+name="description"\s+content="([^"]*)"/,
  canonical: /<link rel="canonical" href="([^"]*)"/,
  ogUrl: /<meta property="og:url" content="([^"]*)"/,
  ogTitle: /<meta property="og:title" content="([^"]*)"/,
  ogDescription: /<meta\s+property="og:description"\s+content="([^"]*)"/,
  twitterTitle: /<meta name="twitter:title" content="([^"]*)"/,
  twitterDescription: /<meta\s+name="twitter:description"\s+content="([^"]*)"/,
};

describe('a link preview says what the page is (ADR-053, the addendum of 1.0.5.45)', () => {
  it.each([
    [
      '?view=review',
      'Production .NET that stays up. Built with AI, measured on every version.',
      '/?view=review',
    ],
    ['?view=review&for=ai', 'Shipping with AI without losing quality', '/?view=review&for=ai'],
    ['?view=review&for=nobody', 'Production .NET that stays up.', '/?view=review'],
    ['?view=blog', 'Blog', '/?view=blog'],
    ['?view=blog&post=a-post', 'A post with a title', '/?view=blog&post=a-post'],
    ['?view=about', 'About Steven', '/?view=about'],
    ['?doc=author', 'About Steven', '/?view=about'],
    ['?doc=quality', 'Quality you can watch', '/?doc=quality'],
    ['', 'Built with AI. Gated so quality never slides.', '/'],
    ['?r=abc123', 'Built with AI. Gated so quality never slides.', '/'],
    ['?view=recommendations', '13 people who worked with Steven', '/?view=recommendations'],
    ['?view=stack', 'Tech stack', '/?view=stack'],
    ['?doc=architecture', DOCS.architecture.title, '/?doc=architecture'],
    [
      '?view=recommendations&r=abc123',
      '13 people who worked with Steven',
      '/?view=recommendations',
    ],
  ])(
    '%s gets its own title, description and address in every tag an unfurler reads',
    (search, title, path) => {
      const head = headFor(search, POSTS, 13);
      expect(head).not.toBeNull();
      const html = withHead(indexHtml, head!);
      expect(meta(html, read.title)).toContain(head!.documentTitle ?? title);
      expect(meta(html, read.ogTitle)).toContain(title);
      expect(meta(html, read.twitterTitle)).toContain(title);
      expect(meta(html, read.canonical)).toBe(SITE + path.replace(/&/g, '&amp;'));
      expect(meta(html, read.ogUrl)).toBe(SITE + path.replace(/&/g, '&amp;'));
      const description = meta(html, read.description)!;
      expect(description.length).toBeLessThanOrEqual(160);
      expect(description).not.toContain('auction platform');
      expect(meta(html, read.ogDescription)).toBe(description);
      expect(meta(html, read.twitterDescription)).toBe(description);
    }
  );

  it('leaves every other address, and a post nobody published, with the head the build wrote', () => {
    expect(headFor('?view=inventory', POSTS, 13)).toBeNull();
    expect(headFor('?doc=no-such-document', POSTS, 13)).toBeNull();
    expect(headFor('?view=blog&post=no-such-post', POSTS, 13)?.title).toBe(
      headFor('?view=blog', POSTS, 13)?.title
    );
  });

  it('titles the recommendations with the count it is handed, never a typed one', () => {
    expect(headFor('?view=recommendations', POSTS, 14)?.title).toBe(
      '14 people who worked with Steven'
    );
  });

  it("writes home's and the recommendations' descriptions in the pages' own words", () => {
    expect(headFor('', POSTS, 13)?.description).toBe(
      "Steven Stout's portfolio: Staff .NET engineer and technical lead, St. Louis area, remote. C#, ASP.NET Core, Azure, React, built with AI behind a quality gate."
    );
    expect(headFor('?view=recommendations', POSTS, 13)?.description).toMatch(
      /^In their own words, from LinkedIn\. /
    );
  });

  it("titles the blog's tab with its topics and keeps its preview's title, the page's own lede untouched", () => {
    const html = withHead(indexHtml, headFor('?view=blog', POSTS, 13)!);
    expect(meta(html, read.title)).toBe('Blog on .NET, Azure and building with AI | Steven Stout');
    expect(meta(html, read.ogTitle)).toBe('Blog | Steven Stout');
    expect(meta(html, read.description)).toBe(
      'Steven Stout on .NET, C#, Azure, software architecture and building with AI: every LinkedIn post in full, with the code and live pages behind it.'
    );
  });

  it('keeps every title a search result shows under 66 characters and every description at 120 to 160', () => {
    for (const search of ['', '?view=blog']) {
      const head = headFor(search, POSTS, 13)!;
      expect(head.documentTitle!.length).toBeLessThanOrEqual(65);
      expect(head.description.length).toBeGreaterThanOrEqual(120);
      expect(head.description.length).toBeLessThanOrEqual(160);
    }
  });

  it("names his level first in the review route's description, under 160 characters", () => {
    const description = headFor('?view=review', POSTS, 13)!.description;
    expect(description.startsWith('Staff .NET engineer and technical lead.')).toBe(true);
    expect(description.length).toBeLessThanOrEqual(160);
  });

  it('writes a post title that holds a quote or an angle bracket as text', () => {
    const html = withHead(
      indexHtml,
      headFor('?view=blog&post=x', [{ slug: 'x', title: 'A "quoted" <b>', summary: 's' }], 13)!
    );
    expect(html).toContain('A &quot;quoted&quot; &lt;b&gt;');
    expect(html).not.toContain('<b>');
  });

  it('never names the people the site is written for', () => {
    for (const search of [
      '',
      '?view=review',
      '?view=blog',
      '?view=about',
      '?view=recommendations',
      '?doc=quality',
    ]) {
      const head = JSON.stringify(headFor(search, POSTS, 13));
      expect(head).not.toMatch(/hiring manager|recruiter/i);
    }
  });
});

describe('home is found by the words a search is made of (ADR: Search engines are told about every post, the addendum on the documents)', () => {
  it("titles home's tab with his name and the role, and keeps the hero's words on the preview", () => {
    const html = withHead(indexHtml, headFor('?r=abc123', POSTS, 13)!);
    expect(meta(html, read.title)).toBe(
      'Steven Stout, Staff Software Engineer (.NET, C#, Azure, React)'
    );
    expect(meta(html, read.ogTitle)).toBe(
      'Built with AI. Gated so quality never slides. | Steven Stout'
    );
    expect(meta(html, read.twitterTitle)).toBe(
      'Built with AI. Gated so quality never slides. | Steven Stout'
    );
  });

  it("names the GitHub profile in the build's Person, beside LinkedIn and the repository", () => {
    const graph = JSON.parse(
      /<script type="application\/ld\+json">([\s\S]*?)<\/script>/.exec(indexHtml)![1]
    ) as { '@graph': { '@type': string; '@id'?: string; sameAs?: string[] }[] };
    const person = graph['@graph'].find((node) => node['@type'] === 'Person')!;
    expect(person['@id']).toBe(AUTHOR_ID);
    expect(person.sameAs).toEqual([
      'https://www.linkedin.com/in/stevenwstout/',
      'https://github.com/SteveStout/TheYard',
      'https://github.com/SteveStout',
    ]);
  });

  it('draws one h1 for a reader without JavaScript: the name line is a paragraph at the same size', () => {
    const noscript = /<noscript>([\s\S]*?)<\/noscript>/.exec(indexHtml)![1];
    expect(noscript).not.toMatch(/<h1\b/);
    expect(noscript).toContain(
      '<p style="font-size: 2em; font-weight: 700">TheYard, by Steven Stout</p>'
    );
  });

  // The page's one main is the app's (Shell.tsx); the summary for a reader without JavaScript is a div.
  it('holds no main of its own, so a drawn page has exactly one', () => {
    expect(indexHtml).not.toMatch(/<main\b/);
    expect(/<noscript>\s*<div>/.test(indexHtml)).toBe(true);
  });

  // ADR: Search engines are told about every post, the addendum on one address for one page.
  it("keeps a post's own address when its read missed, with the blog's words, and never names another page", () => {
    const head = headFor('?view=blog&post=a-missed-post&r=zj5zah', [], 13)!;
    expect(head.path).toBe('/?view=blog&post=a-missed-post');
    expect(head.title).toBe('Blog');
    const html = withHead(indexHtml, head);
    expect(meta(html, /<link rel="canonical" href="([^"]*)"/)).toBe(
      `${SITE}/?view=blog&amp;post=a-missed-post`
    );
    expect(meta(html, /<meta property="og:url" content="([^"]*)"/)).toBe(
      `${SITE}/?view=blog&amp;post=a-missed-post`
    );
    // A value that is not a slug names no post: the blog's own head.
    expect(headFor('?view=blog&post=Not%20one', [], 13)!.path).toBe('/?view=blog');
  });
});

describe("a document's page carries its own head (ADR: Search engines are told about every post, the addendum on the documents)", () => {
  const MARKDOWN = [
    '# ADR: The [public](https://example.com) face',
    '',
    'Status: accepted, 2026-09-02, shipped as 1.0.0.21.',
    '',
    '> A quote is not the description.',
    '',
    '- nor is a list',
    '',
    '**What a crawler reads** first, with `code`, a [link](/x) and {{live:documents}} counts: '.concat(
      'every word of it plain, '.repeat(8)
    ),
    '',
    'A second paragraph.',
  ].join('\n');

  it('reads the H1 as the title and the first paragraph of prose as the description, cut at a word under 160', () => {
    const head = docHeadFrom('adr-public-face', MARKDOWN)!;
    expect(head.title).toBe('ADR: The public face');
    expect(
      head.description.startsWith(
        'What a crawler reads first, with code, a link and counts: every word'
      )
    ).toBe(true);
    expect(head.description.length).toBeLessThan(160);
    expect(head.description.endsWith('...')).toBe(true);
    expect(head.description).not.toMatch(/[*`[\]{}]/);
    expect(head.description.slice(0, -3)).toMatch(/\w$/);
  });

  it('passes over readings, datelines, lead-ins and italic notes to the paragraph that says what the document is', () => {
    const says =
      'The site ships as one container image that runs both the server code and the pages.';
    for (const before of [
      'Date: 2026-08-31 Status: Accepted',
      'Current level: 0',
      'Read on 1 December 2026.',
      'For Steve, when he is fresh, in this order:',
      '*How the look is built is on its own page: [UI architecture](/?doc=ui).*',
    ]) {
      expect(docHeadFrom('x', `# X\n\n${before}\n\n${says}\n`)!.description).toBe(says);
    }
    // A paragraph with emphasis inside it is still prose.
    expect(docHeadFrom('x', `# X\n\n*One* engine, ${says}\n`)!.description).toBe(
      `One engine, ${says}`
    );
  });

  it('keeps a short paragraph whole and gives no head to a document with no H1', () => {
    expect(docHeadFrom('x', '# X\n\nShort.\n')!.description).toBe('Short.');
    expect(docHeadFrom('x', 'No heading at all.')).toBeNull();
    expect(clipUnder('a '.repeat(100)).length).toBeLessThan(160);
  });

  it('writes the read title, description and its own address in every tag, the address its markdown names too', () => {
    const doc = docHeadFrom('architecture', MARKDOWN)!;
    const html = withHead(indexHtml, headFor('?doc=architecture', POSTS, 13, doc)!);
    expect(meta(html, read.title)).toBe('ADR: The public face | Steven Stout');
    expect(meta(html, read.ogTitle)).toBe('ADR: The public face | Steven Stout');
    expect(meta(html, read.twitterTitle)).toBe('ADR: The public face | Steven Stout');
    expect(meta(html, read.canonical)).toBe(`${SITE}/?doc=architecture`);
    expect(meta(html, read.ogUrl)).toBe(`${SITE}/?doc=architecture`);
    expect(meta(html, read.description)).toBe(doc.description);
    expect(meta(html, read.ogDescription)).toBe(doc.description);
    expect(meta(html, read.twitterDescription)).toBe(doc.description);
  });

  it("falls back to the catalogue's title when the document was not read, and never takes another document's head", () => {
    const other = { slug: 'readme', title: 'Somebody else', description: 'Not mine.' };
    const head = headFor('?doc=architecture', POSTS, 13, other)!;
    expect(head.title).toBe(DOCS.architecture.title);
    expect(head.path).toBe('/?doc=architecture');
    expect(head.description.length).toBeLessThan(160);
  });
});

describe('a post is an article (ADR: Search engines are told about every post, the addendum on the documents)', () => {
  const POST = {
    slug: 'a-post',
    title: 'A post with a "title" </script>',
    summary: 'What the post found, in one line.',
    publishedAt: '2026-11-27T14:25:57.911+00:00',
    tags: ['azure', 'devops'],
  };

  it('says article, with the day it was published and changed and a tag line per tag from the store', () => {
    const html = withHead(indexHtml, headFor('?view=blog&post=a-post', [POST], 13)!);
    expect(meta(html, /<meta property="og:type" content="([^"]*)"/)).toBe('article');
    expect(meta(html, /<meta property="article:published_time" content="([^"]*)"/)).toBe(
      '2026-11-27T14:25:57.911Z'
    );
    expect(meta(html, /<meta property="article:modified_time" content="([^"]*)"/)).toBe(
      '2026-11-27T14:25:57.911Z'
    );
    expect(
      [...html.matchAll(/<meta property="article:tag" content="([^"]*)"/g)].map((m) => m[1])
    ).toEqual(['azure', 'devops']);
  });

  it('carries a BlogPosting with its headline, days, picture, address and author by the Person id', () => {
    const html = withHead(indexHtml, headFor('?view=blog&post=a-post', [POST], 13)!);
    const blocks = [...html.matchAll(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/g)];
    const posting = blocks
      .map((block) => JSON.parse(block[1]) as Record<string, unknown>)
      .find((block) => block['@type'] === 'BlogPosting')!;
    const address = `${SITE}/?view=blog&post=a-post`;
    expect(posting).toEqual({
      '@context': 'https://schema.org',
      '@type': 'BlogPosting',
      headline: POST.title,
      description: POST.summary,
      datePublished: '2026-11-27T14:25:57.911Z',
      dateModified: '2026-11-27T14:25:57.911Z',
      image: meta(html, /<meta property="og:image" content="([^"]*)"/),
      url: address,
      mainEntityOfPage: { '@type': 'WebPage', '@id': address },
      author: { '@id': 'https://theyard.stevenstout.biz/about#steven-stout' },
      keywords: 'azure, devops',
    });
    // A title cannot close the script it sits in.
    expect(blocks.every((block) => !block[1].includes('</script'))).toBe(true);
  });

  it("names a post's cover first in its BlogPosting's pictures, and keeps the card as its preview", () => {
    const cover = {
      position: 1,
      url: '/api/blog/images/a-post-1.webp',
      thumb_url: '/t.webp',
      alt_text: 'a slide',
      width: 1600,
      height: 2000,
    };
    const html = withHead(
      indexHtml,
      headFor('?view=blog&post=a-post', [{ ...POST, image: cover }], 13)!
    );
    const posting = [...html.matchAll(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/g)]
      .map((block) => JSON.parse(block[1]) as Record<string, unknown>)
      .find((block) => block['@type'] === 'BlogPosting')!;
    const images = posting.image as string[];
    expect(images).toHaveLength(2);
    expect(images[0]).toBe(`${SITE}/api/blog/images/a-post-1.webp`);
    expect(images[1].endsWith('/og.png')).toBe(true);
    expect(meta(html, /<meta property="og:image" content="([^"]*)"/)!.endsWith('/og.png')).toBe(
      true
    );
    expect(meta(html, /<meta name="twitter:image" content="([^"]*)"/)!.endsWith('/og.png')).toBe(
      true
    );
  });

  it('leaves every page that is not a post a website, with no BlogPosting', () => {
    for (const search of ['', '?view=blog', '?doc=architecture', '?view=about']) {
      const html = withHead(indexHtml, headFor(search, [POST], 13)!);
      expect(meta(html, /<meta property="og:type" content="([^"]*)"/)).toBe('website');
      expect(html).not.toContain('BlogPosting');
    }
  });
});
