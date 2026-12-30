import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { BlogPost } from '../../../lib/blog';
import { BlogPostCard } from './BlogPostCard';

// A post's reads (ADR: Every LinkedIn post is also a blog post, the addendum on the five blog changes): a small count
// reads as nobody came, so each count is drawn from 100 up, the week's on its own, and under that no row at all.
const post = (reads: number, reads7d: number): BlogPost => ({
  slug: 'a-post',
  title: 'A post',
  summary: 'Two lines.',
  body_html: '<p>The text.</p>',
  published_at: '2026-12-04T12:00:00Z',
  linkedin_url: 'https://www.linkedin.com/posts/a-post',
  code_url: null,
  images: [],
  topics: [],
  keywords: [],
  reading_minutes: 3,
  reads,
  reads7d,
  older: null,
  newer: null,
  related: [],
});

const drawn = (reads: number, reads7d: number) =>
  renderToStaticMarkup(createElement(BlogPostCard, { post: post(reads, reads7d) }));

describe("a post's reads", () => {
  it('draws no row under 100, "1 reads" included', () => {
    for (const [reads, week] of [
      [1, 1],
      [21, 21],
      [99, 99],
    ]) {
      const html = drawn(reads, week);
      expect(html).not.toContain('blog-post-reads');
      expect(html).not.toContain('reads on TheYard');
      expect(html).not.toContain('this week');
    }
  });

  it('draws each count from 100 up, the week only when it reaches 100 too', () => {
    const all = drawn(100, 100);
    expect(all).toContain('data-testid="blog-post-reads"');
    expect(all).toContain('<strong>100</strong> reads on TheYard');
    expect(all).toContain('100 this week');
    const total = drawn(240, 12);
    expect(total).toContain('<strong>240</strong> reads on TheYard');
    expect(total).not.toContain('this week');
  });
});

// A readable post (ADR: Square on a desk, the addendum on a readable post): a post open in full sets its slides beside
// the text from 1280, where a thumbnail is drawn up to 262 px wide, so the browser is asked for a cut that wide; a
// clamped card keeps the strip and its 148 px.
describe("a post's slides", () => {
  const slides: BlogPost['images'] = [
    {
      position: 1,
      url: '/blog/images/0123456789abcdef.webp',
      thumb_url: '/blog/images/0123456789abcdef-320.webp',
      alt_text: 'Slide 1',
      width: 1600,
      height: 2002,
    },
  ];
  const card = (open: boolean) =>
    renderToStaticMarkup(
      createElement(BlogPostCard, { post: { ...post(1, 1), images: slides }, open })
    );

  it('open in full, asks for the wide cut and marks the text and slides for the reading grid', () => {
    const html = card(true);
    expect(html).toContain('sizes="(min-width: 1280px) 262px, 148px"');
    expect(html).toContain('data-mock="post-read"');
    expect(html).toContain('data-mock="post-text"');
    expect(html).toContain('data-mock="post-slides"');
  });

  it('clamped, keeps the strip and its 148 px, "see more" inside the text column', () => {
    const html = card(false);
    expect(html).toContain('sizes="148px"');
    expect(html).toMatch(/data-mock="post-text">.*…see more<\/button><\/div>/s);
  });

  it('with no slides, draws the text column alone', () => {
    const html = renderToStaticMarkup(
      createElement(BlogPostCard, { post: post(1, 1), open: true })
    );
    expect(html).toContain('data-mock="post-text"');
    expect(html).not.toContain('data-mock="post-slides"');
  });
});
