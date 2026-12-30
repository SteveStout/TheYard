/**
 * Does:      Draws a post's slides as numbered thumbnails that open the slide viewer: a strip that scrolls sideways
 *            under the text, or, from 1280 when the post is open in full, a grid in a panel beside the text column.
 *            Reports each slide once, when most of it has been in the strip's view.
 * Does not:  Draw the viewer (BlogPostCard does, on the position this hands back) or decide where it stands (the card's
 *            grid does).
 * Used by:   BlogPostCard.tsx.
 */
import { useEffect, useRef } from 'react';
import { thumbSrcSet, type BlogPost } from '../../../lib/blog';
import styles from './PostSlides.module.css';

/** The strip's thumbnail width in CSS pixels; the 320 px thumbnail covers it twice over. */
const THUMB_WIDTH = 150;

/**
 * The width a slide's picture is drawn at inside its 1 px border, which the browser picks a cut for: 148 px in the
 * strip, and up to 262 px in a column of the grid beside the text, two columns in the panel at the landing width.
 */
const THUMB_SIZES = { strip: '148px', beside: '(min-width: 1280px) 262px, 148px' } as const;

export function PostSlides({
  images,
  beside,
  onOpen,
  onSeen,
}: {
  images: BlogPost['images'];
  /** True when the card draws the slides beside the text from 1280 (the post open in full). */
  beside: boolean;
  onOpen: (position: number) => void;
  onSeen: (position: string) => void;
}) {
  const strip = useRef<HTMLOListElement>(null);

  // Each slide counts once, when most of it has been in the strip's view.
  useEffect(() => {
    const list = strip.current;
    if (!list || typeof IntersectionObserver === 'undefined') return;
    const watch = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          const position = (entry.target as HTMLElement).dataset.position;
          if (entry.isIntersecting && position) onSeen(position);
        }
      },
      { root: list, threshold: 0.6 }
    );
    list.querySelectorAll('li').forEach((each) => watch.observe(each));
    return () => watch.disconnect();
  }, [onSeen, images.length]);

  return (
    <section
      className={beside ? `${styles.slides} ${styles.beside}` : styles.slides}
      aria-label={`The slides (${images.length})`}
      data-mock="post-slides"
    >
      <div className={styles.head}>
        <h3>The slides ({images.length})</h3>
        <button
          type="button"
          className={styles.viewAll}
          onClick={() => onOpen(images[0].position)}
          data-testid="slides-view-all"
        >
          View all slides
        </button>
      </div>
      {/* A strip wider than the card scrolls sideways, so it takes the keyboard's focus and names itself:
          a reader without a mouse can scroll it with the arrow keys (axe, scrollable-region-focusable). */}
      <ol
        ref={strip}
        className={styles.strip}
        tabIndex={0}
        aria-label={`The slides, ${images.length} of them, scroll sideways`}
        data-testid="blog-slides-strip"
      >
        {images.map((image, index) => (
          <li key={image.position} data-position={image.position} className={styles.slide}>
            <button
              type="button"
              className={styles.thumb}
              onClick={() => onOpen(image.position)}
              aria-label={`Open slide ${index + 1} of ${images.length}: ${image.alt_text}`}
            >
              <img
                src={image.thumb_url}
                srcSet={thumbSrcSet(image.thumb_url) || undefined}
                sizes={beside ? THUMB_SIZES.beside : THUMB_SIZES.strip}
                alt=""
                width={THUMB_WIDTH}
                height={Math.round((THUMB_WIDTH * image.height) / Math.max(image.width, 1))}
                loading={index === 0 ? 'eager' : 'lazy'}
                fetchPriority={index === 0 ? 'high' : 'auto'}
                decoding="async"
              />
              <span className={styles.number} aria-hidden="true">
                {index + 1}
              </span>
            </button>
          </li>
        ))}
      </ol>
    </section>
  );
}
