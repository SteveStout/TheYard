/**
 * Does:      Draws the blog list's "02 Every post" (ADR: Square on a desk, the addendum on the grid): its section head
 *            with the one Pause slides button on the right while the slides move, and the posts after the latest as a
 *            grid of cards whose slides step while they are in view, one across in a narrow box, two from 560 px and
 *            three from 860 px, as the Inventory grid is laid out. While the grid is under 560 px each card is a row
 *            whose picture holds still: the cards get no board and Pause slides is not drawn, as with reduced motion.
 * Does not:  Read the list (BlogPage hands it the cards), draw a card (BlogSlideCard does) or time the slides
 *            (useSlideBoard and slideDeck.ts do).
 * Used by:   BlogPage.tsx.
 */
import { useEffect, useState } from 'react';
import type { BlogCard } from '../../../lib/blog';
import { ROWS_UNDER_PX } from '../../../lib/blogGrid';
import { useSlideBoard } from '../../../hooks/useSlideBoard';
import { SectionHead } from '../../shared/SectionHead';
import { BlogSlideCard } from '../BlogSlideCard';
import styles from './BlogEveryPost.module.css';

/** A row is never woken: its picture holds still, so the slides' code is not asked for. */
const stay = () => {};

export function BlogEveryPost({
  cards,
  terms,
  onOpen,
  onOpenSlides,
}: {
  cards: readonly BlogCard[];
  terms: readonly string[];
  onOpen: (slug: string) => void;
  onOpenSlides: (slug: string, position: number) => void;
}) {
  const slides = useSlideBoard();
  // Whether the grid is one column of rows, from its own width: false on the server and until it is measured.
  const [grid, setGrid] = useState<HTMLDivElement | null>(null);
  const [rows, setRows] = useState(false);
  useEffect(() => {
    if (!grid || typeof ResizeObserver === 'undefined') return;
    const watch = new ResizeObserver(([entry]) => setRows(entry.contentRect.width < ROWS_UNDER_PX));
    watch.observe(grid);
    return () => watch.disconnect();
  }, [grid]);
  const moves = slides.moves && !rows;
  return (
    <section aria-labelledby="blog-every-title" data-mock="section">
      <SectionHead
        id="blog-every-title"
        number="02"
        title="Every post"
        meta={
          moves ? (
            <button
              type="button"
              className="op-pill-secondary"
              aria-pressed={slides.label.pressed}
              onClick={slides.press}
              data-mock="pause"
            >
              {slides.label.words}
            </button>
          ) : undefined
        }
      />
      <div ref={setGrid} className={styles.grid} data-mock="every-grid">
        {cards.map((card, order) => (
          <BlogSlideCard
            key={card.slug}
            post={card}
            order={order}
            board={moves ? slides.board : null}
            onWake={moves ? slides.wake : stay}
            onOpen={onOpen}
            onOpenSlides={onOpenSlides}
            terms={terms}
          />
        ))}
      </div>
    </section>
  );
}
