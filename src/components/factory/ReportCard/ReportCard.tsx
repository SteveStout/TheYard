/**
 * Does:      Draws a gate report card (ADR: The factory page leads with the gates): its title, its chips, its summary
 *            line, a line a check with its mark (passed, failed, a warning, carried or no reading dashed, not in place
 *            yet dashed), its name and note, its value and its seconds, and under them whatever proof its caller hands
 *            in. A release's page, a public lane's page and a stopped run's page draw it the same way.
 * Does not:  Judge a line (reportWords.ts does for a release; the stopped page does for a stop) or read anything.
 * Used by:   ReleaseCard, FactoryStopped.
 */
import type { ReactNode } from 'react';
import { MARK_SIGN, type Mark } from '../../../lib/gateStations';
import type { ReportChip } from '../../../lib/reportWords';
import styles from './ReportCard.module.css';

/** One line of the card. */
export type ReportRow = {
  key: string;
  mark: Mark;
  name: string;
  note: string;
  value: string;
  seconds: string;
};

export function ReportCard({
  title = 'Gate report card',
  chips,
  summary,
  rows,
  children,
}: {
  title?: string;
  chips: ReportChip[];
  summary: ReactNode;
  rows: ReportRow[];
  children?: ReactNode;
}) {
  return (
    <section
      className={`op-glass ${styles.report}`}
      data-mock="report-card"
      aria-labelledby="report-title"
    >
      <h2 id="report-title" className={styles.title}>
        {title}
      </h2>
      {chips.length > 0 && (
        <p className={styles.chips}>
          {chips.map((chip) => (
            <span key={chip.words} className={styles.chip} data-tone={chip.tone}>
              {chip.words}
            </span>
          ))}
        </p>
      )}
      <p className={styles.summary}>{summary}</p>
      <ol className={styles.rows}>
        {rows.map((row) => (
          <li key={row.key} className={styles.row} data-mark={row.mark} data-mock="report-check">
            <span className={styles.mark} aria-hidden="true">
              {MARK_SIGN[row.mark]}
            </span>
            <span className={styles.name}>
              {row.name}
              {row.note && <small>{row.note}</small>}
            </span>
            <span className={styles.value}>{row.value}</span>
            <span className={styles.seconds}>{row.seconds}</span>
          </li>
        ))}
      </ol>
      {children}
    </section>
  );
}
