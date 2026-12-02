/**
 * Does:      Draws the Strengths section on both sales pages and About Steven, the same ten on all three (ADR-142, the
 *            addendum on Strengths): the shared section head with its number, then one glass card with the lede over the
 *            ten strengths, each its number, name, proof and one door. A door to a section already on the page (the
 *            review route's case cards) scrolls to it in place, as Verified's way on does; any other opens its address.
 * Does not:  Hold a word or count a number (strengths.ts does), or read the blog beyond the one shared read
 *            (useBlogPosts.ts).
 * Used by:   Landing.tsx, ReviewPage.tsx, AboutPage.tsx.
 */
import { useBlogPosts } from '../../../hooks/useBlogPosts';
import { scrollToSection } from '../../../lib/sectionScroll';
import {
  BUILD_COUNTS,
  doorAnchor,
  strengths,
  STRENGTHS_ID,
  STRENGTHS_LEDE,
  STRENGTHS_TITLE,
  STRENGTHS_TITLE_ID,
} from '../../../lib/strengths';
import { SectionHead } from '../SectionHead';
import styles from './Strengths.module.css';

export function Strengths({
  number,
  className,
  prefix,
}: {
  /** Its place on the page, drawn as the section head's badge: 02 on the sales pages, 01 on About. */
  number: string;
  /** The page's own section rule, so it takes that page's gaps and edges. */
  className?: string;
  /** What every press reports, before ".strengths.<key>", and the section's test id: landing, review or about. */
  prefix: 'landing' | 'review' | 'about';
}) {
  const posts = useBlogPosts();
  const items = strengths({
    ...BUILD_COUNTS,
    posts: posts.state === 'ready' ? posts.list.total : null,
  });
  return (
    <section
      id={STRENGTHS_ID}
      className={className}
      aria-labelledby={STRENGTHS_TITLE_ID}
      data-mock="strengths"
      data-testid={`${prefix}-strengths`}
    >
      <SectionHead id={STRENGTHS_TITLE_ID} number={number} title={STRENGTHS_TITLE} seen />
      <div className={`op-glass ${styles.card}`} data-mock="strengths-card">
        <p className={styles.lede} data-mock="strengths-lede">
          {STRENGTHS_LEDE}
        </p>
        <ul className={styles.grid} data-mock="strengths-grid" aria-label="Ten strengths">
          {items.map((item, index) => {
            const anchor = doorAnchor(item.href);
            return (
              <li
                key={item.key}
                className={styles.item}
                data-mock="strength"
                data-strength={item.key}
              >
                <span className={styles.n} data-mock="strength-n">
                  {String(index + 1).padStart(2, '0')}
                </span>
                <h3 className={styles.name} data-mock="strength-name">
                  {item.name}
                </h3>
                <p className={styles.proof} data-mock="strength-proof">
                  {item.proof}
                </p>
                <p className={`op-doors ${styles.doors}`}>
                  <a
                    className={`op-door ${styles.door}`}
                    href={item.href}
                    onClick={
                      anchor === null ? undefined : (event) => scrollToSection(event, anchor)
                    }
                    data-mock="strength-door"
                    data-action={`${prefix}.strengths.${item.key}`}
                  >
                    {item.door}
                    <i aria-hidden="true">→</i>
                  </a>
                </p>
              </li>
            );
          })}
        </ul>
      </div>
    </section>
  );
}
