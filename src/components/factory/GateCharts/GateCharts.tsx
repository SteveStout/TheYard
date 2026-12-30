/**
 * Does:      Draws the Gates tab's two charts side by side (ADR: The factory page leads with the gates): stopped runs a
 *            week, every week from the first stop to the last with a quiet one drawn as nothing, and CodeRabbit a week
 *            with its misses in the same bar (reviewed, rate limited, not in time), each bar labelled with its count,
 *            the first and last week named under it, and what fixed and answered were counted on.
 * Does not:  Count anything (the server does) or read the API (FactoryGates hands the answer in).
 * Used by:   FactoryGates.
 */
import type { ReleasesAnswer } from '../../../lib/gates';
import { numberOf } from '../../../lib/gateWords';
import styles from './GateCharts.module.css';

const WEEK = /*#__PURE__*/ new Intl.DateTimeFormat('en-GB', {
  day: 'numeric',
  month: 'short',
  timeZone: 'UTC',
});

/** "week of 12 Oct", from the Monday's YYYY-MM-DD. */
const weekOf = (monday: string): string =>
  `week of ${WEEK.format(new Date(`${monday}T12:00:00Z`))}`;

/** The tallest bar, in pixels: every bar is drawn against it, its count above it. */
const TALLEST = 140;

function Ends({ weeks }: { weeks: readonly { week: string }[] }) {
  if (weeks.length === 0) return null;
  return (
    <p className={styles.ends}>
      <span>{weekOf(weeks[0]!.week)}</span>
      <span>{weekOf(weeks[weeks.length - 1]!.week)}</span>
    </p>
  );
}

export function GateCharts({ answer }: { answer: ReleasesAnswer }) {
  const stops = answer.stops.weeks;
  const most = Math.max(1, ...stops.map((week) => week.count));
  const review = answer.review;
  const reviewWeeks = review.weeks.map((week) => ({
    ...week,
    total: week.reviewed + week.rate_limited + week.not_in_time,
  }));
  const mostReviews = Math.max(1, ...reviewWeeks.map((week) => week.total));
  return (
    <div className={styles.charts}>
      <section
        className={`op-glass ${styles.chart}`}
        data-mock="gates-stopchart"
        aria-labelledby="gates-stopchart-title"
      >
        <h2 id="gates-stopchart-title" className={styles.title}>
          Stopped runs, week by week
        </h2>
        <p className={styles.note}>
          A stop can be a real defect, a flaky test or a runner fault. The log does not say which.
        </p>
        <div
          className={styles.bars}
          role="img"
          aria-label={`${numberOf(answer.stops.count)} stopped runs over ${stops.length} weeks`}
        >
          {stops.map((week) => (
            <span key={week.week} className={styles.week}>
              <small>{week.count > 0 ? week.count : ''}</small>
              <i className={styles.stop} style={{ height: `${(week.count / most) * TALLEST}px` }} />
            </span>
          ))}
        </div>
        <Ends weeks={stops} />
      </section>
      <section
        className={`op-glass ${styles.chart}`}
        data-mock="gates-crchart"
        aria-labelledby="gates-crchart-title"
      >
        <h2 id="gates-crchart-title" className={styles.title}>
          CodeRabbit, misses included
        </h2>
        <ul className={styles.key}>
          <li>
            <i className={styles.reviewed} /> reviewed {numberOf(review.reviewed)}
          </li>
          <li>
            <i className={styles.limited} /> rate limited {numberOf(review.rate_limited)}
          </li>
          <li>
            <i className={styles.late} /> not in time {numberOf(review.not_in_time)}
          </li>
        </ul>
        <div
          className={styles.bars}
          role="img"
          aria-label={`${numberOf(review.reviewed)} reviewed, ${numberOf(review.rate_limited)} rate limited and ${numberOf(review.not_in_time)} not in time`}
        >
          {reviewWeeks.map((week) => (
            <span key={week.week} className={styles.week}>
              <small>{week.total > 0 ? week.total : ''}</small>
              <span
                className={styles.stack}
                style={{ height: `${(week.total / mostReviews) * TALLEST}px` }}
              >
                <i className={styles.late} style={{ flexGrow: week.not_in_time }} />
                <i className={styles.limited} style={{ flexGrow: week.rate_limited }} />
                <i className={styles.reviewed} style={{ flexGrow: week.reviewed }} />
              </span>
            </span>
          ))}
        </div>
        <Ends weeks={reviewWeeks} />
        <p className={styles.note}>
          On the {numberOf(review.tracked)} versions where I tracked it: {numberOf(review.fixed)}{' '}
          findings fixed, {numberOf(review.wrong)} answered as wrong.
        </p>
      </section>
    </div>
  );
}
