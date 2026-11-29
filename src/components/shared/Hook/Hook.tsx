/**
 * Does:      Draws the hook, the first box on each page a reader is sent to (ADR-132, A hook on every page): a title when
 *            the page has one, the page's words from data/hooks.json or its own (a post's summary), one figure, and one
 *            link. The landing draws it in the split layout only it asks for (ADR-132, the addenda on the split hook and
 *            on the gate card): the words on the left, its sentence as a heading (an h2 under the home page's head, the
 *            gate card), one sentence under it and the hook's sentences; the figure and its link on the right; one
 *            column under 1280. A split hook can still carry a name line above the heading, moves under the sentences
 *            and one more piece under the link, and can stand on the ground with no frame (ADR-142).
 * Does not:  Read anything: every word and figure is handed in, so the box draws on the server with no read and the
 *            browser's first draw matches it.
 * Used by:   Landing.tsx, StackPage.tsx.
 */
import type { MouseEvent, ReactNode } from 'react';
import styles from './Hook.module.css';

export function Hook({
  page,
  title,
  lines,
  headingId,
  headingClass,
  caption,
  figure,
  link,
  onLink,
  split,
  ground = false,
  headingLevel = 'h1',
  mock,
}: {
  /** The page's name in data/hooks.json, which the box carries as data-hook. */
  page: string;
  /** A title above the words, a post's, drawn as text so the page keeps its own heading. */
  title?: string;
  lines: string[];
  /** When given, the first line is a heading under this id (the page's h1 unless headingLevel says h2). */
  headingId?: string;
  headingClass?: string;
  /** What the figure shows, in a line above it. */
  caption?: string;
  figure?: ReactNode;
  link?: { label: string; href: string } | null;
  /** Opens the link inside the app; the address stays a real one for a crawler and a new tab. */
  onLink?: (event: MouseEvent<HTMLAnchorElement>) => void;
  /** The landing's two columns: the sentence under the heading, and what may stand above it, under it and under the link. */
  split?: { above?: ReactNode; lede: string; moves?: ReactNode; after?: ReactNode };
  /** On the ground like the review route's head, with no glass frame of its own. */
  ground?: boolean;
  /** The heading's level: h1 when the hook is the page's heading, h2 when the page's head stands above it. */
  headingLevel?: 'h1' | 'h2';
  /** The design check's hook on the box (data-mock), when the page asks for one. */
  mock?: string;
}) {
  const [first = '', ...rest] = lines;
  const Heading = headingLevel;
  if (split) {
    return (
      <section
        className={`${styles.hook} ${styles.split} ${ground ? styles.ground : 'op-glass'}`}
        aria-labelledby={headingLevel === 'h2' ? headingId : undefined}
        data-testid="hook"
        data-hook={page}
        data-mock={mock}
      >
        <div className={styles.hero}>
          <div className={styles.words}>
            {split.above}
            <Heading
              id={headingId}
              className={headingClass ?? (headingLevel === 'h2' ? undefined : styles.sentence)}
            >
              {first}
            </Heading>
            <p className={styles.lede}>{split.lede}</p>
            {rest.map((line) => (
              <p key={line} className={styles.sentence}>
                {line}
              </p>
            ))}
            {split.moves}
          </div>
          <div className={styles.figcol}>
            {figure && (
              <div className={styles.figure}>
                {caption && <p className={styles.caption}>{caption}</p>}
                {figure}
              </div>
            )}
            {link && (
              <a className={styles.link} href={link.href} onClick={onLink}>
                {link.label}
              </a>
            )}
            {split.after}
          </div>
        </div>
      </section>
    );
  }
  return (
    <section className={`${styles.hook} op-glass`} data-testid="hook" data-hook={page}>
      {title && <p className={styles.title}>{title}</p>}
      {headingId ? (
        <h1 id={headingId} className={headingClass ?? styles.sentence}>
          {first}
        </h1>
      ) : (
        first && <p className={styles.sentence}>{first}</p>
      )}
      {rest.map((line) => (
        <p key={line} className={styles.sentence}>
          {line}
        </p>
      ))}
      {figure && (
        <div className={styles.figure}>
          {caption && <p className={styles.caption}>{caption}</p>}
          {figure}
        </div>
      )}
      {link && (
        <a className={styles.link} href={link.href} onClick={onLink}>
          {link.label}
        </a>
      )}
    </section>
  );
}
