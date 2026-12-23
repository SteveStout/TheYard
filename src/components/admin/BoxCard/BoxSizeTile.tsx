/**
 * Does:      Draws the box's size tile among its live panels (ADR: The box reports itself, the addendum on the drives'
 *            sizes): its title with the total of both drives, a row a drive (its chip and long label, its used, free and
 *            day's change, then a bar), both bars on one scale so a bar's length is the drive's size and its fill what
 *            is used, in the drive's own colour, and a key saying what the fill and the length mean.
 * Does not:  Compute a figure, a share or a word: the server sends the tile whole (BoxSizes.cs), and the drive's colour
 *            is the one list in src/lib/box/boxDisks.ts.
 * Used by:   src/components/admin/BoxCard/BoxLivePanels.tsx.
 */
import type { CSSProperties } from 'react';
import { type CloudSizeTile, driveColour } from '../../../lib/box/boxDisks';
import { SeriesHead, SeriesKey } from '../SeriesKey';
import styles from './BoxCard.module.css';

const KEY = [
  { id: 'used', name: 'used', colour: 'var(--color-text)' },
  { id: 'free', name: 'free', colour: 'var(--color-text)', shape: 'soft' as const },
  {
    id: 'length',
    name: 'a bar’s length is the drive’s total size',
    colour: 'var(--color-text)',
    shape: 'rule' as const,
  },
];

export function BoxSizeTile({ tile }: { tile: CloudSizeTile }) {
  return (
    <figure
      className={`${styles.panel} op-glass`}
      data-testid="box-live-disk-sizes"
      data-mock="disk-size-tile"
    >
      <figcaption className={styles.caption}>
        <span className={styles.panelTitle}>{tile.title}</span>
        <span className={styles.figures} data-mock="disk-size-total">
          {tile.total}
        </span>
      </figcaption>
      <div
        className={styles.sizes}
        role="img"
        aria-label={tile.rows.map((row) => `${row.label}: ${row.words}`).join('; ')}
      >
        {tile.rows.map((row) => {
          const colour = driveColour(row.key);
          return (
            <div
              key={row.key}
              className={styles.sizeRow}
              data-mock={`disk-size-${row.key}`}
              style={{ '--sk-c': colour } as CSSProperties}
            >
              <div className={styles.sizeName}>
                <SeriesHead entry={{ id: row.key, name: row.label, colour }}>
                  <b>{row.label}</b>
                </SeriesHead>
                <span>{row.words}</span>
              </div>
              {row.used !== null && row.length !== null && (
                <div className={styles.sizeTrack} style={{ width: `${row.length}%` }}>
                  <span className={styles.sizeFill} style={{ width: `${row.used}%` }} />
                </div>
              )}
            </div>
          );
        })}
      </div>
      {tile.scale !== '' && (
        <p className={styles.axis}>
          <span>0</span>
          <span>{tile.scale}</span>
          <span>now</span>
        </p>
      )}
      <SeriesKey entries={KEY} hook="disk-size-key" label="What a bar means" />
    </figure>
  );
}
