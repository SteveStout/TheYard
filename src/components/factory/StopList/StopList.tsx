/**
 * Does:      Draws the Gates tab's "Latest stopped runs" (ADR: The factory page leads with the gates): the newest six
 *            runs the gate stopped, each with when its branch was pushed, the version it tried to take and the checks
 *            its log names, each a link to that run's own page. No lane, no commit title.
 * Does not:  Read the API (FactoryGates hands the answer in) or name a check (gateWords.ts does).
 * Used by:   FactoryGates.
 */
import type { MouseEvent } from 'react';
import type { Gate, GateStop } from '../../../lib/gates';
import { stoppedWords, whenOf } from '../../../lib/gateWords';
import styles from './StopList.module.css';

export function StopList({
  gates,
  stops,
  onOpenRun,
}: {
  gates: readonly Gate[];
  stops: readonly GateStop[];
  onOpenRun: (run: number) => void;
}) {
  const open = (run: number) => (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    onOpenRun(run);
  };
  return (
    <section
      className={`op-glass ${styles.stops}`}
      data-mock="gates-stoplist"
      aria-labelledby="gates-stoplist-title"
    >
      <h2 id="gates-stoplist-title" className={styles.title}>
        Latest stopped runs
      </h2>
      <p className={styles.note}>
        The version number is the one the run tried to take. A later run can take it.
      </p>
      <ol className={styles.rows}>
        {stops.map((stop) => (
          <li key={stop.run}>
            <a
              className={styles.row}
              href={`/?view=factory&run=${stop.run}`}
              onClick={open(stop.run)}
              data-mock="gates-stopped"
            >
              <span className={styles.at}>{whenOf(stop.at)}</span>
              <b>{stop.version}</b>
              <span className={styles.said}>{stoppedWords(gates, stop)}</span>
              <span className={styles.go} aria-hidden="true">
                ›
              </span>
            </a>
          </li>
        ))}
      </ol>
    </section>
  );
}
