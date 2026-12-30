/**
 * Does:      Draws one of the factory's small pills: CodeRabbit's word on a version, a state (In the gate, Stopped by
 *            the gate, Attempt 2) or the server's quiet, in the tone of what it says.
 * Does not:  Choose the words (factoryWords.ts does).
 * Used by:   FactoryCard, FactoryBand, FactoryHistory, FactoryLane.
 */
import type { ReactNode } from 'react';
import styles from './FactoryBadge.module.css';

/** ok is done well, no is a gap the page owns up to, red is stopped, plain is a fact. */
export type BadgeTone = 'ok' | 'no' | 'red' | 'plain';

export function FactoryBadge({ tone, children }: { tone: BadgeTone; children: ReactNode }) {
  return <span className={`${styles.badge} ${styles[tone]}`}>{children}</span>;
}
