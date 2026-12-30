/**
 * Does:      Draws the In progress tag beside a link to the software factory (ADR: The software factory is a page of its
 *            own, the addendum on the tag): the live dot and the words on the home strip, at a rail row's end in the
 *            rail and the phone menu, and the dot alone on the icon of a collapsed rail. The strip's tag always takes
 *            its space and only shows while busy, so it moves nothing already drawn.
 * Does not:  Decide whether it shows (useFactoryBusy does) or name the link (the row says In progress in its name).
 * Used by:   FactoryStrip, RailPinnedRow.
 */
import styles from './FactoryBusy.module.css';

/** The tag's words, also what a collapsed rail's row adds to its name and tooltip. */
export const BUSY_WORDS = 'In progress';

export function FactoryBusy({ busy, kind }: { busy: boolean; kind: 'strip' | 'row' | 'dot' }) {
  if (kind === 'dot') {
    return busy ? (
      <span className={styles.corner} aria-hidden="true" data-testid="factory-busy-dot">
        <span className={styles.dot} />
      </span>
    ) : null;
  }
  if (kind === 'row' && !busy) return null;
  return (
    <span
      className={`${styles.tag} ${kind === 'strip' ? styles.strip : styles.row}`}
      data-on={busy}
      aria-hidden={busy ? undefined : true}
      data-testid={kind === 'strip' ? 'factory-busy-strip' : 'factory-busy-row'}
    >
      <span className={styles.dot} />
      {BUSY_WORDS}
    </span>
  );
}
