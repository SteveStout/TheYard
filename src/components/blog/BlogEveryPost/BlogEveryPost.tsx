/**
 * Does:      Draws the blog list's "02 Every post" (ADR: Square on a desk, the addendum on the grid): its section head
 *            with the one Pause slides button on the right while the slides move, and the posts after the latest as a
 *            grid of cards whose slides step while they are in view, one across in a narrow box, two from 560 px and
 *            three from 860 px, as the Inventory grid is laid out.
 * Does not:  Read the list (BlogPage hands it the cards), draw a card (BlogSlideCard does) or time the slides
 *            (useSlideBoard and slideDeck.ts do).
 * Used by:   BlogPage.tsx.
 */
import type { BlogCard } from '../../../lib/blog';
import { useSlideBoard } from '../../../hooks/useSlideBoard';
import { SectionHead } from '../../shared/SectionHead';
import { BlogSlideCard } from '../BlogSlideCard';
import styles from './BlogEveryPost.module.css';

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
  return (
    <section aria-labelledby="blog-every-title" data-mock="section">
      <SectionHead
        id="blog-every-title"
        number="02"
        title="Every post"
        meta={
          slides.moves ? (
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
      <div className={styles.grid} data-mock="every-grid">
        {cards.map((card, order) => (
          <BlogSlideCard
            key={card.slug}
            post={card}
            order={order}
            board={slides.board}
            onWake={slides.wake}
            onOpen={onOpen}
            onOpenSlides={onOpenSlides}
            terms={terms}
          />
        ))}
      </div>
    </section>
  );
}
