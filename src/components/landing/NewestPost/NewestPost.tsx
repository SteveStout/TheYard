/**
 * Does:      Draws the home page's newest post on its first screen, under the chart and its link, as the picture draws
 *            it: one link to the post with its badge ("New post" while it is under a week old, else "Latest post"), its
 *            title and its reading time. From 1280, where the side ends on the tiles' bottom line, it also draws the post's
 *            own summary (clamped at eight lines) and "Read the post" at its foot, as tall as those words beside the two
 *            quote cards that fill the side's spare height (ADR: Square on a desk, the addendum on the side's spare
 *            height), and taking that height itself only when they have nothing more to say,
 *            a part of the one link; a post with no summary draws the title and the door only. Its row keeps its height
 *            while the posts are read, so nothing under it moves when it fills; with no post, or a read that fails, it
 *            is not drawn.
 * Does not:  Read the posts on its own (useBlogPosts.ts reads them once for the page, the same read as Latest posts) or
 *            hold a word (landingMoves.ts does).
 * Used by:   LandingHead.tsx.
 */
import type { MouseEvent } from 'react';
import { useBlogPosts } from '../../../hooks/useBlogPosts';
import { postLink } from '../../../lib/blog';
import { minutesLine } from '../../../lib/blogFilter';
import { NEWEST_DOOR, newestBadge } from '../../../lib/landingMoves';
import styles from './NewestPost.module.css';

export function NewestPost({ onOpenBlog }: { onOpenBlog: (slug: string) => void }) {
  const posts = useBlogPosts();
  if (posts.state === 'loading')
    return (
      <div className={styles.waiting} aria-hidden="true" data-testid="landing-newest-waiting" />
    );
  if (posts.state !== 'ready' || posts.posts.length === 0) return null;
  const post = posts.posts[0];
  const open = (event: MouseEvent<HTMLAnchorElement>) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0)
      return;
    event.preventDefault();
    onOpenBlog(post.slug);
  };
  return (
    <a
      className={`${styles.post} op-glass op-tile`}
      href={postLink(post.slug)}
      onClick={open}
      data-testid="landing-newest"
    >
      <span className={styles.badge}>{newestBadge(post.published_at, posts.readAt)}</span>
      <span className={styles.title}>{post.title}</span>
      <span className={styles.meta}>{minutesLine(post.reading_minutes)}</span>
      {post.summary.trim() !== '' && (
        <span className={styles.summary} data-mock="newest-summary">
          {post.summary}
        </span>
      )}
      <span className={styles.door} data-mock="newest-door">
        {NEWEST_DOOR} <i aria-hidden="true">→</i>
      </span>
    </a>
  );
}
