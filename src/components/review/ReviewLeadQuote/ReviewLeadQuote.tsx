/**
 * Does:      Draws the one quote on the review route's first screen (ADR: The review route gives a reason before it
 *            asks): who worked with him says, the pull sentence, the writer's name and title as the API gives them,
 *            and the link to all the recommendations with the answer's own count. The home page's head draws the same
 *            panel under its own test id and action (profileaudit1127, H4). In the head's side it also draws the rest
 *            of the writer's recommendation under the pull, which from 1280 fills the card's share of the side's spare
 *            height in whole lines (ADR: Square on a desk, the addendum on the side's spare height; sales.css,
 *            op-side-fill, cuts it).
 * Does not:  Pick the quote (reviewVerdict.ts's leadQuote and the home page's voices.ts do), find the rest of its
 *            words (voices.ts's restOf does) or read the API (useReviewReadings.ts does).
 * Used by:   ReviewVerdict.tsx, LandingHead.tsx.
 */
import type { CSSProperties } from 'react';
import type { Recommendation } from '../../../lib/recommendations';
import { RECOMMENDATIONS_ADDRESS, recommendationsLink, VERDICT } from '../../../lib/reviewVerdict';
import { restOf } from '../../../lib/voices';
import styles from './ReviewLeadQuote.module.css';

export function ReviewLeadQuote({
  quote,
  count,
  onFollow,
  testId = 'review-lead-quote',
  action = 'review.recommendations',
  sideFill = false,
}: {
  /** The quote to show, or null while the answer is out: the panel keeps its place. */
  quote: Recommendation | null;
  /** How many recommendations the answer holds. */
  count: number;
  /** The link to all of them was followed. */
  onFollow: () => void;
  /** The panel's test id on the page that draws it. */
  testId?: string;
  /** What a press on the link reports. */
  action?: string;
  /** In the head's side: the rest of the recommendation under the pull, its length the card's share of the spare height. */
  sideFill?: boolean;
}) {
  const rest = sideFill && quote !== null ? restOf(quote) : null;
  return (
    <figure
      className={`${styles.panel} op-glass`}
      data-testid={testId}
      style={rest === null ? undefined : ({ '--side-fill': rest.length } as CSSProperties)}
    >
      <p className={styles.label}>{VERDICT.quoteLabel}</p>
      <blockquote className={styles.quote}>
        <p>{quote === null ? '' : `"${quote.pull}"`}</p>
      </blockquote>
      {rest !== null && (
        <blockquote className="op-side-fill" data-mock="side-fill">
          <p className="op-side-rest" data-mock="side-rest">{`"${rest}"`}</p>
        </blockquote>
      )}
      <figcaption className={styles.who}>
        <strong>{quote?.name}</strong>
        <span>{quote?.title}</span>
      </figcaption>
      <a
        className={styles.more}
        href={RECOMMENDATIONS_ADDRESS}
        onClick={onFollow}
        data-action={action}
      >
        {count > 0 ? recommendationsLink(count) : 'Read the named recommendations'}
      </a>
    </figure>
  );
}
