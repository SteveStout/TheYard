import { describe, expect, it } from 'vitest';
import type { BlogCard } from './blog';
import {
  GRID_SIZES,
  ROWS_UNDER_PX,
  SLIDES_KEY,
  cardDeckOf,
  deckOf,
  slidesMove,
  slidesPaused,
} from './blogGrid';

const card = (extra: Partial<BlogCard>): BlogCard => ({
  slug: 'a-post',
  title: 'A post',
  summary: '',
  published_at: '2026-12-18T13:13:00Z',
  cover: null,
  slides: 0,
  slide_thumbs: [],
  reading_minutes: 1,
  topics: [],
  keywords: [],
  reads: 0,
  reads7d: 0,
  matched: [],
  ...extra,
});

describe('the blog grid’s slides', () => {
  it('moves only when the reader has asked for neither less motion nor less data', () => {
    expect(slidesMove(false, false)).toBe(true);
    expect(slidesMove(true, false)).toBe(false);
    expect(slidesMove(false, true)).toBe(false);
    expect(slidesMove(true, true)).toBe(false);
  });

  it('keeps Pause slides for the visit under one key', () => {
    expect(SLIDES_KEY).toBe('blog-slides');
    expect(slidesPaused('paused')).toBe(true);
    expect(slidesPaused('playing')).toBe(false);
    expect(slidesPaused(null)).toBe(false);
  });

  it('plays every slide the list names, the cover first', () => {
    const cover = {
      url: '/blog/images/a.webp',
      thumb_url: '/blog/images/a-320.webp',
      width: 1600,
      height: 2002,
    };
    const slides = [
      '/blog/images/a-320.webp',
      '/blog/images/b-320.webp',
      '/blog/images/c-320.webp',
    ];
    expect(deckOf(card({ cover, slides: 3, slide_thumbs: slides }))).toEqual(slides);
  });

  it('falls back to the cover alone when the list names no slides, and to nothing for a card with no cover', () => {
    const cover = {
      url: '/blog/images/a.webp',
      thumb_url: '/blog/images/a-320.webp',
      width: 1600,
      height: 2002,
    };
    expect(deckOf(card({ cover, slides: 3 }))).toEqual(['/blog/images/a-320.webp']);
    expect(deckOf({ ...card({ cover }), slide_thumbs: undefined } as unknown as BlogCard)).toEqual([
      '/blog/images/a-320.webp',
    ]);
    expect(deckOf(card({}))).toEqual([]);
  });

  it('starts a grid card at slide 2 when its deck has two or more, and draws a deck of one or a cover alone from 1', () => {
    const cover = {
      url: '/blog/images/a.webp',
      thumb_url: '/blog/images/a-320.webp',
      width: 1600,
      height: 2002,
    };
    const thumbs = ['/a-320.webp', '/b-320.webp', '/c-320.webp'];
    const of = (n: number) =>
      cardDeckOf(card({ cover, slides: n, slide_thumbs: thumbs.slice(0, n) }));
    expect(of(3)).toEqual({ deck: ['/b-320.webp', '/c-320.webp'], first: 2 });
    expect(of(2)).toEqual({ deck: ['/b-320.webp'], first: 2 });
    expect(of(1)).toEqual({ deck: ['/a-320.webp'], first: 1 });
    expect(cardDeckOf(card({ cover }))).toEqual({ deck: ['/blog/images/a-320.webp'], first: 1 });
    expect(cardDeckOf(card({}))).toEqual({ deck: [], first: 1 });
    // The post's own deck keeps every slide, the cover first: the viewer still shows them all from 1.
    expect(deckOf(card({ cover, slides: 3, slide_thumbs: thumbs }))).toEqual(thumbs);
  });

  it('makes a card a row under the 560 px the grid goes two across at', () => {
    expect(ROWS_UNDER_PX).toBe(560);
  });

  it('sizes a slide by the grid’s columns, on the site’s width steps only', () => {
    expect(GRID_SIZES).toBe(
      '(max-width: 639.98px) 92vw, (min-width: 1440px) 385px, (min-width: 1024px) 30vw, 45vw'
    );
  });
});
