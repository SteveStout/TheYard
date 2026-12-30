/**
 * Does:      Draws the dark picture a factory card, the band and a lane's page share: the area's drawing on the
 *            header's ground, a chip in its top corner, and while a lane is building the gold belt along its foot,
 *            which stands still when the server is quiet or the reader asked for less motion.
 * Does not:  Choose the drawing or the chip's words (factoryWords.ts does).
 * Used by:   FactoryCard, FactoryBand, FactoryLane.
 */
import { FactoryArt } from '../FactoryArt';
import type { FactoryArt as Kind } from '../../../lib/factoryWords';
import styles from './FactoryMedia.module.css';

/** Each size's shape class: card is 16 by 9, band fills its row, lane is a tall strip. */
const SHAPES = { card: 'wide', band: 'row', lane: 'tall' } as const;

export function FactoryMedia({
  kind,
  chip,
  on = false,
  moving = false,
  fit = 'slice',
  size = 'card',
}: {
  kind: Kind;
  /** The chip's words, or null for none. */
  chip: string | null;
  /** The chip's live dot: a lane at work. */
  on?: boolean;
  /** The belt runs: a lane is building and the server reported in the last three minutes. */
  moving?: boolean;
  fit?: 'slice' | 'meet';
  /** card is 16 by 9; band fills its row; lane is a tall strip. */
  size?: 'card' | 'band' | 'lane';
}) {
  return (
    <div className={`${styles.media} ${styles[SHAPES[size]]}`}>
      {chip !== null && <span className={`${styles.chip} ${on ? styles.on : ''}`}>{chip}</span>}
      <FactoryArt kind={kind} fit={fit} />
      {on && <div className={`${styles.belt} ${moving ? styles.moving : ''}`} aria-hidden="true" />}
    </div>
  );
}
