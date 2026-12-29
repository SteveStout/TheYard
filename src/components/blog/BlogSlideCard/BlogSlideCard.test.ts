import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { BlogCard } from '../../../lib/blog';
import { BlogSlideCard } from './BlogSlideCard';

// An Every post card (ADR: Every LinkedIn post is also a blog post, the addendum on the grid card's title band): the
// title in its teal band as the card's first child, then the picture, the progress line and the words; an older deck
// marked for the crop of its baked strip, a new one drawn whole, and a post with no cover a band over its words.
const post = (extra: Partial<BlogCard> = {}): BlogCard => ({
  slug: 'ai-is-sanding-the-friction-out-of-work',
  title: 'AI is sanding the friction out of work',
  summary: 'Two lines about the friction.',
  published_at: '2026-12-04T12:00:00Z',
  cover: { url: '/full/1.jpg', thumb_url: '/thumb/1.jpg', width: 1600, height: 2002 },
  slides: 2,
  slide_thumbs: ['/thumb/1.jpg', '/thumb/2.jpg'],
  reading_minutes: 8,
  topics: [],
  keywords: [],
  reads: 3,
  reads7d: 1,
  matched: [],
  ...extra,
});

const drawn = (card: BlogCard, terms: string[] = []) =>
  renderToStaticMarkup(
    createElement(BlogSlideCard, {
      post: card,
      order: 0,
      board: null,
      onWake: () => {},
      onOpen: () => {},
      onOpenSlides: () => {},
      terms,
    })
  );

/** The card's own children, by the first attribute that names each. */
const parts = (html: string) => {
  const inner = html.replace(/^<article[^>]*>/, '').replace(/<\/article>$/, '');
  const named: string[] = [];
  let depth = 0;
  for (const tag of inner.matchAll(/<(\/?)(\w+)([^>]*?)(\/?)>/g)) {
    const [, closing, name, attributes, selfClosing] = tag;
    if (['img', 'br', 'input'].includes(name) || selfClosing) {
      if (depth === 0) named.push(name);
      continue;
    }
    if (closing) {
      depth--;
      continue;
    }
    if (depth === 0)
      named.push(
        attributes.match(/data-mock="([^"]+)"/)?.[1] ??
          attributes.match(/class="([^"]+)"/)?.[1] ??
          name
      );
    depth++;
  }
  return named;
};

describe('an Every post card', () => {
  it('opens with its title band, the title link inside it, then the picture, the progress line and the words', () => {
    const html = drawn(post());
    const [band, media, progress, words, ...rest] = parts(html);
    expect(band).toBe('card-head');
    expect(media).toBe('media');
    expect(progress).toMatch(/progress/);
    expect(words).toMatch(/text/);
    expect(rest).toEqual([]);
    expect(html).toMatch(
      /^<article[^>]*><div class="[^"]*band[^"]*" data-mock="card-head"><h3[^>]*><a [^>]*data-mock="post-title-link"><span>AI is sanding the friction out of work<\/span><\/a><\/h3><\/div><button/
    );
    // The title is said once: nothing under the picture is a heading.
    expect(html.match(/<h3/g)).toHaveLength(1);
  });

  it('opens on slide 2, since the band already says the title, with one progress mark a slide it draws', () => {
    const html = drawn(post());
    expect(html).toMatch(/^<article[^>]*data-slide="2"/);
    expect(html).toContain('src="/thumb/2.jpg"');
    expect(html).not.toContain('src="/thumb/1.jpg"');
    expect(
      html.match(/<div class="[^"]*progress[^"]*"[^>]*>(.*?)<\/div>/)?.[1].match(/<span/g)
    ).toHaveLength(1);
    const three = drawn(
      post({ slides: 3, slide_thumbs: ['/thumb/1.jpg', '/thumb/2.jpg', '/thumb/3.jpg'] })
    );
    expect(
      three.match(/<div class="[^"]*progress[^"]*"[^>]*>(.*?)<\/div>/)?.[1].match(/<span/g)
    ).toHaveLength(2);
  });

  it('draws a deck of one or a cover alone whole, from slide 1', () => {
    const one = drawn(post({ slides: 1, slide_thumbs: ['/thumb/1.jpg'] }));
    expect(one).toMatch(/^<article[^>]*data-slide="1"/);
    expect(one).toContain('src="/thumb/1.jpg"');
    const cover = drawn(post({ slides: 0, slide_thumbs: [] }));
    expect(cover).toMatch(/^<article[^>]*data-slide="1"/);
    expect(cover).toContain('src="/thumb/1.jpg"');
  });

  it('keeps a search’s marks in the band’s title', () => {
    expect(drawn(post(), ['friction'])).toMatch(
      /data-mock="card-head"><h3[^>]*><a [^>]*><span>AI is sanding the <\/span><mark[^>]*>friction<\/mark><span> out of work<\/span><\/a>/
    );
  });

  it('marks an older deck for the crop of its baked strip, and draws a new one whole', () => {
    expect(drawn(post())).not.toContain('data-strip');
    expect(drawn(post({ slug: 'cqrs-for-beginners' }))).toMatch(/^<article[^>]*data-strip="strip"/);
    expect(drawn(post({ slug: 'the-spec-has-to-run' }))).toMatch(
      /^<article[^>]*data-strip="teal-band"/
    );
  });

  it('gives a post with no cover the same band, its words on the rows the picture would have', () => {
    const html = drawn(post({ cover: null, slides: 0, slide_thumbs: [] }));
    const [band, words, ...rest] = parts(html);
    expect(band).toBe('card-head');
    expect(words).toMatch(/text/);
    expect(words).toMatch(/alone/);
    expect(rest).toEqual([]);
    expect(html).not.toContain('data-mock="media"');
  });
});
