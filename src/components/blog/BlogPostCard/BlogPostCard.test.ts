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
