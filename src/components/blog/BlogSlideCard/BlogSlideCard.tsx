/**
 * Does:      Draws one card of the blog's Every post grid: the title on top, a link to the post on the card's teal
 *            band; under it the whole slide, from slide 2 since the band already says the title (a deck of one, or a
 *            cover alone, whole), which steps through the post's slides while the card is in view (two pictures at a
 *            time, the one showing and the next, so the last slide steps on to slide 2 like any other) and opens the
 *            viewer at the slide showing, an older deck marked so its baked strip is cropped off (blogStrip.ts); a
 *            progress line, one mark a slide the card draws; the summary in two lines (whole while a search is on,
 *            with the search's words marked in it and in the title, and the line saying what matched), and the date,
 *            reading time, slide count, reads from 100 up and Read the post. The pointer or the keyboard on the card
 *            holds its slides. A post with no cover is its band over its words. In a box under 560 px the stylesheet
 *            alone makes the card a row (picture, title, date), the title's link over the row's text side.
 * Does not:  Time the steps (slideDeck.ts does, through the board useSlideBoard hands in), fetch anything, draw tags
 *            (the filter bar and the latest post keep them) or report a slide read: the viewer does that when opened.
 * Used by:   BlogEveryPost.tsx.
 */
import { useCallback, useEffect, useRef, useState } from 'react';
import { postDate, readsLine, thumbSrcSet, type BlogCard } from '../../../lib/blog';
import { matchLine, minutesLine } from '../../../lib/blogFilter';
import { cardDeckOf, GRID_SIZES } from '../../../lib/blogGrid';
import { stripOf } from '../../../lib/blogStrip';
import type { DeckHandle, SlideBoard } from '../../../lib/slideDeck';
import { useFirstSeen } from '../../../hooks/useFirstSeen';
import { Marked } from '../BlogTags';
import { PostTitleLink } from '../PostTitleLink';
import styles from './BlogSlideCard.module.css';

/** How long a step's half-second slide may take before it is drawn as done anyway. */
const STEP_LIMIT_MS = 700;

/** How long the next slide may take to arrive before the card shows it with no slide, so a slow picture never stops the deck. */
const ARRIVE_LIMIT_MS = 3000;

/** One slide of a card's track, at the grid's sizes; the cover's shape holds its room before it loads. */
function SlidePicture({
  src,
  cover,
  onLoad,
  onError,
}: {
  src: string;
  cover: BlogCard['cover'];
  onLoad?: () => void;
  onError?: () => void;
}) {
  return (
    <img
      src={src}
      srcSet={thumbSrcSet(src) || undefined}
      sizes={GRID_SIZES}
      alt=""
      width={cover?.width}
      height={cover?.height}
      loading="lazy"
      decoding="async"
      onLoad={onLoad}
      onError={onError}
    />
  );
}

export function BlogSlideCard({
  post,
  order,
  board,
  onWake,
  onOpen,
  onOpenSlides,
  terms = [],
}: {
  post: BlogCard;
  /** The card's place in the grid, which staggers its steps from its neighbours'. */
  order: number;
  /** The grid's board, null while the slides do not move or before the first card is seen. */
  board: SlideBoard | null;
  /** Called when the card is first seen, so the grid loads its slides' code. */
  onWake: () => void;
  onOpen: (slug: string) => void;
  /** Opens the post's slides at a position, from 1: the viewer's number of the slide showing. */
  onOpenSlides: (slug: string, position: number) => void;
  terms?: readonly string[];
}) {
  // The card's own pictures, and the viewer's number for the first of them (2, or 1 for a deck of one).
  const { deck, first } = cardDeckOf(post);
  const cover = post.cover;
  const [watch, seen] = useFirstSeen<HTMLElement>();
  // useFirstSeen says whether a quarter is in view; whether none of it is, which starts a deck over, is watched here.
  const [element, setElement] = useState<HTMLElement | null>(null);
  const [gone, setGone] = useState(true);
  const holder = useCallback(
    (node: HTMLElement | null) => {
      watch(node);
      setElement(node);
    },
    [watch]
  );
  useEffect(() => {
    if (!element || !board || typeof IntersectionObserver === 'undefined') return;
    const observer = new IntersectionObserver(([entry]) => setGone(!entry.isIntersecting), {
      threshold: 0,
    });
    observer.observe(element);
    return () => observer.disconnect();
  }, [element, board]);
  const [at, setAt] = useState(0);
  const [incoming, setIncoming] = useState<number | null>(null);
  const [moving, setMoving] = useState(false);
  const handle = useRef<DeckHandle | null>(null);
  const limit = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  const settle = (slide: number) => {
    clearTimeout(limit.current);
    setAt(slide);
    setIncoming(null);
    setMoving(false);
    handle.current?.settled();
  };

  useEffect(() => {
    if (!board || deck.length < 2) return;
    const made = board.add({
      order,
      count: deck.length,
      show: (slide) => {
        setIncoming(slide);
        clearTimeout(limit.current);
        limit.current = setTimeout(() => settle(slide), ARRIVE_LIMIT_MS);
      },
      rest: () => {
        clearTimeout(limit.current);
        setAt(0);
        setIncoming(null);
        setMoving(false);
      },
    });
    handle.current = made;
    return () => {
      clearTimeout(limit.current);
      made.drop();
      handle.current = null;
    };
  }, [board, order, deck.length]);

  useEffect(() => {
    if (seen) onWake();
    handle.current?.see(seen, gone);
  }, [seen, gone, board, onWake]);

  // The next slide is drawn: it slides in, and once it has, it is the one showing.
  const arrived = () => {
    if (incoming === null || moving) return;
    setMoving(true);
    const slide = incoming;
    clearTimeout(limit.current);
    limit.current = setTimeout(() => settle(slide), STEP_LIMIT_MS);
  };

  const showing = moving && incoming !== null ? incoming : at;
  const hold = (held: boolean) => handle.current?.hold(held);
  const matched = matchLine(post.matched);
  const reads = readsLine(post.reads);
  const searching = terms.length > 0;
  const pictured = Boolean(cover) && deck.length > 0;
  return (
    <article
      ref={holder}
      className={`${styles.card} op-glass op-tile`}
      data-testid="blog-mini"
      data-mock="card"
      data-slide={showing + first}
      data-strip={stripOf(post.slug)}
      onMouseEnter={() => hold(true)}
      onMouseLeave={() => hold(false)}
      onFocus={() => hold(true)}
      onBlur={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) hold(false);
      }}
    >
      <div className={styles.band} data-mock="card-head">
        <h3 className={styles.title}>
          <PostTitleLink slug={post.slug} onOpen={onOpen}>
            <Marked text={post.title} terms={terms} />
          </PostTitleLink>
        </h3>
      </div>
      {pictured && (
        <>
          <button
            type="button"
            className={styles.media}
            onClick={() => onOpenSlides(post.slug, showing + first)}
            aria-label={`Open the slides of ${post.title}`}
            data-mock="media"
          >
            <span
              className={`${styles.track} ${moving ? styles.moving : ''}`}
              onTransitionEnd={(event) => {
                if (event.target === event.currentTarget && incoming !== null) settle(incoming);
              }}
            >
              <SlidePicture key={at} src={deck[at]} cover={cover} />
              {incoming !== null && (
                <SlidePicture
                  key={incoming}
                  src={deck[incoming]}
                  cover={cover}
                  onLoad={arrived}
                  onError={() => settle(incoming)}
                />
              )}
            </span>
          </button>
          <div className={styles.progress} aria-hidden="true">
            {deck.map((_, n) => (
              <span key={n} className={n === showing ? styles.on : undefined} />
            ))}
          </div>
        </>
      )}
      <div className={`${styles.text}${pictured ? '' : ` ${styles.alone}`}`}>
        <p className={`${styles.summary} ${searching ? '' : styles.clamped}`} data-mock="summary">
          <Marked text={post.summary} terms={terms} />
        </p>
        {matched && (
          <p className={styles.why} data-testid="blog-matched">
            {matched}
          </p>
        )}
        <p className={styles.foot}>
          <time dateTime={post.published_at}>{postDate(post.published_at)}</time>
          <span>{minutesLine(post.reading_minutes)}</span>
          {post.slides > 0 && <span>{post.slides} slides</span>}
          {reads && <span>{reads}</span>}
          <button type="button" className={styles.read} onClick={() => onOpen(post.slug)}>
            Read the post <span aria-hidden="true">→</span>
          </button>
        </p>
      </div>
    </article>
  );
}
