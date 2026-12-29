/**
 * Does:      Draws the blog's side column under the author card: Start here, three posts picked for a hiring manager
 *            (ADR: Every LinkedIn post is also a blog post, the addendum on the five blog changes), which from 1280 is
 *            the side's last card and takes its spare height (ADR: Square on a desk). On the list, where the body draws
 *            its own copy under 1280, this one is displayed from 1280 only; on a post it is the only copy.
 * Does not:  Read anything, keep or show any count or where readers came from (the Admin tab's Blog card does), or
 *            pick the posts (blogStart.ts does).
 * Used by:   BlogPage.tsx.
 */
import { BlogStartHere } from '../BlogStartHere';
import styles from './BlogSide.module.css';

export function BlogSide({
  copied,
  onOpen,
}: {
  /** Whether the body draws Start here's other copy under 1280 (the list does, a post does not). */
  copied: boolean;
  onOpen: (slug: string) => void;
}) {
  return (
    <aside className={styles.side} aria-label="Start here">
      <BlogStartHere shown={copied ? 'desk' : 'always'} onOpen={onOpen} />
    </aside>
  );
}
