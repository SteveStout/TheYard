/**
 * Does:      Draws the recommendations page's On this page: every writer's name, a link to their card, under its own
 *            title, which on a phone is a button the list folds under until it is pressed (I10).
 * Does not:  Say where it stands on the page (the page's sheet places it, beside the groups from a desk's width and
 *            above them under that) or decide the names (recommendationsPage.ts, indexOf, does).
 * Used by:   RecommendationsPage.tsx.
 */
import { useState } from 'react';
import styles from './RecommendationsIndex.module.css';

export function RecommendationsIndex({
  items,
  className,
}: {
  /** Each writer's name and the anchor of their card, in the page's order. */
  items: readonly { anchor: string; name: string }[];
  /** Where the page places it. */
  className: string;
}) {
  // The names' list on a phone, folded under its title until it is pressed.
  const [open, setOpen] = useState(false);
  return (
    <nav
      className={`${styles.index} ${className} op-glass`}
      aria-label="On this page"
      data-mk="recs-side"
    >
      {/* A button over a list, not <details>: one drawn page serves a phone, where the list folds under its title
          until it is pressed, and a desk, where it stands open whatever the button says. */}
      <button
        type="button"
        className={styles.title}
        aria-expanded={open}
        aria-controls="recommendations-names"
        data-mock="names-toggle"
        onClick={() => setOpen((was) => !was)}
      >
        On this page
      </button>
      <ul id="recommendations-names" data-mock="names-list">
        {items.map((item) => (
          <li key={item.anchor}>
            <a href={`#${item.anchor}`}>{item.name}</a>
          </li>
        ))}
      </ul>
    </nav>
  );
}
