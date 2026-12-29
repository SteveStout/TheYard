/**
 * Does:      Draws the blog's "Start here" box (ADR: Every LinkedIn post is also a blog post, the addendum on the five
 *            blog changes): the side column's glass box and its small-caps title over the three picks in order, each
 *            its reason over its title, a title a button that opens the post. It holds nothing it waits for, so it
 *            keeps no room. The list draws it twice, in the side from 1280 and over the filters under it, and says
 *            which copy this is, so exactly one is displayed at any width.
 * Does not:  Pick the posts (blogStart.ts holds them), read a post or move the address (BlogPage's onOpen does).
 * Used by:   BlogSide.tsx, BlogPage.tsx.
 */
import { START_HERE } from '../../../lib/blogStart';
import styles from './BlogStartHere.module.css';

/** Where a copy is displayed: at every width, from 1280 only (the side's on the list), or under 1280 only (the body's). */
export type StartShown = 'always' | 'desk' | 'narrow';

export function BlogStartHere({
  shown = 'always',
  className = '',
  onOpen,
}: {
  shown?: StartShown;
  className?: string;
  onOpen: (slug: string) => void;
}) {
  return (
    <section
      className={`${styles.box} op-glass ${shown === 'always' ? '' : styles[shown]} ${className}`}
      aria-label="Start here"
      data-mock={shown === 'narrow' ? 'start-here-phone' : 'start-here'}
    >
      <h2 className={styles.title}>Start here</h2>
      <ol className={styles.picks}>
        {START_HERE.map((pick) => (
          <li key={pick.slug} data-mock="start-pick">
            <small className={styles.why} data-mock="start-why">
              {pick.why}
            </small>
            <button type="button" onClick={() => onOpen(pick.slug)} data-mock="start-title">
              {pick.title}
            </button>
          </li>
        ))}
      </ol>
    </section>
  );
}
