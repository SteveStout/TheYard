/**
 * Does:      Draws a post's panel under its line (ADR: Square on a desk): one glass card the body's width, the cover at
 *            320 px on the left as a button that opens the slides, "In this post" on the right (its sections, or its
 *            slides when it has fewer than three), and on its bottom line View the n slides and All posts. On a phone
 *            there is no panel and the cover is never fetched: All posts the row's width, then the post. A post with no
 *            cover keeps All posts alone, as before.
 * Does not:  Read the post (useBlogPost.ts does), work out its sections (postSections.ts does) or open the slides itself
 *            (the page's onSlide moves the address to ?slide=n).
 * Used by:   BlogPage.tsx.
 */
import { PHONE } from '../../../lib/breakpoints';
import { thumbSrcSet, type BlogImage, type BlogPost } from '../../../lib/blog';
import { isSection, postSections } from '../../../lib/postSections';
import { focusHeading } from '../../../lib/sectionScroll';
import styles from './PostPanel.module.css';

/** What a phone's picture source loads in the cover's place: one transparent pixel, so the cover is never fetched. */
const NOTHING = 'data:image/gif;base64,R0lGODlhAQABAAAAACH5BAEAAAAALAAAAAABAAEAAAIBRAA7';

/** The cover's one width: the 320 px cut, never drawn wider. */
const COVER_WIDTH = 320;

/** Takes the reader to the body's listed heading at this place among the listed ones. */
function goToHeading(index: number) {
  const headings = [
    ...document.querySelectorAll<HTMLElement>('[data-testid="blog-post-body"] h3'),
  ].filter((heading) => isSection((heading.textContent ?? '').replace(/\s+/g, ' ').trim()));
  const heading = headings[index];
  if (heading) focusHeading(heading);
}

function AllPosts({ onAllPosts, mock }: { onAllPosts: () => void; mock?: string }) {
  return (
    <button
      type="button"
      className={`op-pill-secondary ${styles.pill}`}
      onClick={onAllPosts}
      data-mock={mock}
    >
      All posts
    </button>
  );
}

export function PostPanel({
  cover,
  post,
  onAllPosts,
  onSlide,
}: {
  cover: BlogImage | null;
  post: BlogPost | null;
  onAllPosts: () => void;
  onSlide: (position: number) => void;
}) {
  if (cover === null) {
    return (
      <p className={styles.alone}>
        <AllPosts onAllPosts={onAllPosts} mock="all-posts" />
      </p>
    );
  }
  const count = post?.images.length ?? 0;
  const slides = `View the ${count} slides`;
  const first = post?.images[0]?.position ?? 1;
  const sections = post ? postSections(post.body_html, post.images) : null;
  const picture = (
    <picture>
      <source media={PHONE} srcSet={NOTHING} />
      <img
        src={cover.thumb_url || cover.url}
        srcSet={thumbSrcSet(cover.thumb_url) || undefined}
        sizes={`${COVER_WIDTH}px`}
        alt={cover.alt_text}
        width={COVER_WIDTH}
        height={Math.round((COVER_WIDTH * cover.height) / Math.max(cover.width, 1))}
        fetchPriority="high"
      />
    </picture>
  );
  return (
    <>
      <figure className={`${styles.panel} op-glass`} data-mock="cover">
        {count > 0 ? (
          <button
            type="button"
            className={styles.cover}
            aria-label={slides}
            onClick={() => onSlide(first)}
            data-mock="cover-open"
          >
            {picture}
          </button>
        ) : (
          <div className={styles.cover}>{picture}</div>
        )}
        <div className={styles.inside} data-mock="inside">
          {sections && (
            <>
              <h2 className={styles.label}>{sections.label}</h2>
              <ol className={styles.rows}>
                {sections.rows.map((row) => (
                  <li key={row.kind === 'heading' ? `h${row.index}` : `s${row.position}`}>
                    <button
                      type="button"
                      className={styles.row}
                      title={row.text}
                      onClick={() =>
                        row.kind === 'heading' ? goToHeading(row.index) : onSlide(row.position)
                      }
                      data-mock="inside-item"
                    >
                      {row.text}
                    </button>
                  </li>
                ))}
                {sections.more > 0 && (
                  <li className={styles.more}>and {sections.more} more in the post</li>
                )}
              </ol>
            </>
          )}
          <p className={styles.go}>
            {count > 0 && (
              <button
                type="button"
                className={`op-pill-primary ${styles.pill}`}
                onClick={() => onSlide(first)}
                data-mock="slides-open"
              >
                {slides}
              </button>
            )}
            <AllPosts onAllPosts={onAllPosts} mock="all-posts" />
          </p>
        </div>
      </figure>
      <p className={styles.phone} data-mock="all-posts-phone">
        <AllPosts onAllPosts={onAllPosts} />
      </p>
    </>
  );
}
