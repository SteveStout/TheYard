import type { ReactNode } from 'react';
import styles from './Readout.module.css';

/**
 * A reading, not prose (ADR: The glass look, the addendum on the operator's
 * look): a label and its value on one line, in small spaced capitals with
 * tabular figures, a hairline under each, so a column of numbers lines up.
 * Across (`across`) it is one row of pairs, for a strip under a title. A row may carry a mark before its label (a
 * chip naming what it reads on a drawing beside it); the label is still in words.
 */
export function Readout({
  rows,
  across = false,
  testId,
}: {
  rows: ReadonlyArray<readonly [label: string, value: string, mark?: ReactNode]>;
  across?: boolean;
  testId?: string;
}) {
  return (
    <dl className={`${styles.readout} ${across ? styles.across : ''}`} data-testid={testId}>
      {rows.map(([label, value, mark]) => (
        <div key={label} className={styles.row}>
          <dt>
            {mark}
            {label}
          </dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  );
}
