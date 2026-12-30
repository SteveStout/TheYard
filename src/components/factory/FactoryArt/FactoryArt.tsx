/**
 * Does:      Draws a card's picture for its area on the dark ground (ADR: The software factory is a page of its own): a
 *            lens for Search, three pages for Blog, a gauge for Speed, a page for Docs and Tests, and a head and lines
 *            for Design, Admin and Other, in the gold trim and a quiet white, as the factory page's mock draws them.
 * Does not:  Pick the drawing (factoryWords.ts artOf does) or draw the ground under it (the card's media does).
 * Used by:   FactoryMedia.
 */
import type { FactoryArt as Kind } from '../../../lib/factoryWords';
import styles from './FactoryArt.module.css';

/** Each drawing's strokes on the 320 by 180 grid: the gold ones, then the quiet white ones. */
const DRAWINGS: Record<Kind, { gold: string; white: string }> = {
  search: {
    gold: 'M186 85a36 36 0 1 1-72 0 36 36 0 1 1 72 0zM177 112l30 30',
    white: 'M132 76h36M132 94h24',
  },
  blog: {
    gold: 'M142 38h36a8 8 0 0 1 8 8v80a8 8 0 0 1-8 8h-36a8 8 0 0 1-8-8V46a8 8 0 0 1 8-8zM146 58h28M146 74h28',
    white:
      'M80 50h36a8 8 0 0 1 8 8v68a8 8 0 0 1-8 8H80a8 8 0 0 1-8-8V58a8 8 0 0 1 8-8zM204 50h36a8 8 0 0 1 8 8v68a8 8 0 0 1-8 8h-36a8 8 0 0 1-8-8V58a8 8 0 0 1 8-8z',
  },
  speed: { gold: 'M96 126a64 64 0 0 1 40-59M160 126l-24-40', white: 'M96 126a64 64 0 0 1 128 0' },
  head: {
    gold: 'M118 90a26 26 0 1 1-52 0 26 26 0 1 1 52 0zM92 79v22',
    white: 'M136 80h112M136 101h72',
  },
  docs: { gold: 'M118 34h58l30 30v84h-88z', white: 'M136 84h52M136 104h52M136 124h30' },
};

export function FactoryArt({ kind, fit = 'slice' }: { kind: Kind; fit?: 'slice' | 'meet' }) {
  const drawing = DRAWINGS[kind];
  return (
    <svg
      className={styles.art}
      viewBox="0 0 320 180"
      preserveAspectRatio={`xMidYMid ${fit}`}
      aria-hidden="true"
      data-art={kind}
    >
      <path className={`${styles.stroke} ${styles.gold}`} d={drawing.gold} />
      <path className={`${styles.stroke} ${styles.white}`} d={drawing.white} />
    </svg>
  );
}
