/**
 * Does:      Draws the factory's Keep going row, as the factory page's mock draws it: three doors onward, Check my work in
 *            2 minutes, How the gate decides (the traffic cop's record; on the Gates tab, The fifteen numbers, the Quality
 *            page) and Talk about a role, which opens the booking sheet the site's other asks open.
 * Does not:  Open anything itself (its caller hands in the moves) or link into the changelog.
 * Used by:   FactoryLive, FactoryHistory, FactoryGates.
 */
import type { MouseEvent } from 'react';
import styles from './FactoryKeep.module.css';

/** The traffic cop's record: how the gate decides what lands. */
export const GATE_DOC = 'adr-one-traffic-cop-for-main';

/** A plain click moves in place; a modified one opens the address as a link does. */
function inPlace(event: MouseEvent, move: () => void) {
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
  event.preventDefault();
  move();
}

export function FactoryKeep({
  onOpenReview,
  onOpenGate,
  onBook,
  gate = { words: 'How the gate decides →', doc: GATE_DOC },
}: {
  onOpenReview: () => void;
  onOpenGate: () => void;
  onBook: () => void;
  /** The middle door: the traffic cop's record, or on the Gates tab the fifteen numbers' page. */
  gate?: { words: string; doc: string };
}) {
  return (
    <section className={styles.keep} aria-labelledby="factory-keep-title" data-mock="factory-keep">
      <h2 id="factory-keep-title" className={styles.title}>
        Keep going
      </h2>
      <a
        className={`op-glass ${styles.door}`}
        href="/?view=review"
        onClick={(e) => inPlace(e, onOpenReview)}
      >
        Check my work in 2 minutes →
      </a>
      <a
        className={`op-glass ${styles.door}`}
        href={`/?doc=${gate.doc}`}
        onClick={(e) => inPlace(e, onOpenGate)}
      >
        {gate.words}
      </a>
      <button type="button" className={`op-glass ${styles.door}`} onClick={onBook}>
        Talk about a role →
      </button>
    </section>
  );
}
