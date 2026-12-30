/**
 * Does:      Draws the Gates tab's "What each gate checks, and what it stopped" (ADR: The factory page leads with the
 *            gates): a row a gate in data/gates.json's tab order, with its mark, its name and what it checks, how
 *            many runs it stopped (or why there is no count), what it said about the latest release, and its decision
 *            record; then the line on the stopped runs whose log names no check. A gate with no reading says so and is
 *            never ticked.
 * Does not:  Count or word anything (gateTab.ts does) or read the API (FactoryGates hands the answer in).
 * Used by:   FactoryGates.
 */
import type { MouseEvent } from 'react';
import { tabGates, type ReleasesAnswer } from '../../../lib/gates';
import { latestOf, stopsOf, tabMark } from '../../../lib/gateTab';
import { numberOf } from '../../../lib/gateWords';
import styles from './GateList.module.css';

export function GateList({
  answer,
  onOpenDoc,
}: {
  answer: ReleasesAnswer;
  onOpenDoc: (slug: string) => void;
}) {
  const open = (slug: string) => (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    onOpenDoc(slug);
  };
  return (
    <section
      className={`op-glass ${styles.list}`}
      data-mock="gates-list"
      aria-labelledby="gates-list-title"
    >
      <h2 id="gates-list-title" className={styles.title}>
        What each gate checks, and what it stopped
      </h2>
      <p className={styles.note}>
        Stations 2 to 8 run side by side. A run can fail more than one, so the counts add up to more
        than the runs.
      </p>
      <ol className={styles.rows}>
        {tabGates(answer.gates).map((gate) => {
          const stops = stopsOf(gate, answer);
          const latest = latestOf(gate, answer);
          return (
            <li key={gate.id} className={styles.row} data-mock="gates-row">
              <span className={styles.mark} aria-hidden="true">
                {tabMark(gate)}
              </span>
              <div className={styles.what}>
                <b>{gate.name}</b>
                <p>
                  {gate.checks}
                  {gate.reading === 'review' &&
                    ` So far: ${numberOf(answer.review.major)} major, ${numberOf(answer.review.minor)} minor, ${numberOf(answer.review.trivial)} trivial.`}
                </p>
              </div>
              <div className={styles.stops}>
                <b data-red={stops.red}>{stops.count}</b> <small>{stops.words}</small>
              </div>
              <div className={styles.latest} data-mark={latest.mark}>
                <b>
                  {latest.mark === 'ok' ? '✓ ' : ''}
                  {latest.title}
                </b>{' '}
                <small>{latest.sub}</small>
              </div>
              <a
                className={styles.record}
                href={`/?doc=${gate.record}`}
                onClick={open(gate.record)}
                aria-label={`${gate.name}: its decision record`}
              >
                Decision →
              </a>
            </li>
          );
        })}
      </ol>
      <p className={styles.note} data-mock="gates-nojob">
        {numberOf(answer.stops.unnamed)} of the {numberOf(answer.stops.count)} stopped runs name no
        check in the log. They are counted in the total and under no gate.
      </p>
    </section>
  );
}
