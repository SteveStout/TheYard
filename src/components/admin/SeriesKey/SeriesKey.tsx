/**
 * Does:      Draws the one series key of the Admin tab (ADR-080, the addendum on the series key): a colour chip, then the
 *            name in words, for every series a chart or a tile draws. Three ways: the key under a chart (`key`), the
 *            figures on a tile's title line (`figures`), and one chip before a panel's name (`head`). Each chip takes the
 *            class or token its line is drawn with, has a darker edge of its own colour so it holds on glass, and can be
 *            a sample of the mark it names (a rule, a dash, dots, a dot, a tick) or an open square.
 * Does not:  Hold a colour of its own, name a colour in words, decide which series a chart has, or say what a tone means
 *            (CardLegend does that, and is a different thing).
 * Used by:   the Admin tab's drawings, through index.ts: BoxLivePanels, CloudChart, CloudProcesses, MachineChart,
 *            ActivityGraph, ActivityTotals, ActivityReadout, PeopleReadouts, SpendCard, SpendSpike and
 *            AdminHourAtAGlance (seriesKeyContract.test.ts holds every drawing to it).
 */
import type { CSSProperties, ReactNode } from 'react';
import type { SeriesEntry } from '../../../lib/seriesKey';
import styles from './SeriesKey.module.css';

/** One chip: the line's own class or token, its shape, hidden from a screen reader because the name is beside it. */
export function SeriesChip({
  entry,
  inline = false,
}: {
  entry: Pick<SeriesEntry, 'tone' | 'colour' | 'shape'>;
  /** True for a chip set in running words, which keeps a gap of its own before them. */
  inline?: boolean;
}) {
  const own = inline ? `${styles.chip} ${styles.inline}` : styles.chip;
  return (
    <i
      className={entry.tone === undefined ? own : `${own} ${entry.tone}`}
      data-mock="series-swatch"
      data-shape={entry.shape ?? 'chip'}
      aria-hidden="true"
      style={entry.colour === undefined ? undefined : ({ '--sk-c': entry.colour } as CSSProperties)}
    />
  );
}

/** The key under a chart, or the figures on a tile's title line: one entry a series, a chip then its words. */
export function SeriesKey({
  entries,
  variant = 'key',
  label = 'Which colour is which',
  className,
  hook,
  testId,
}: {
  entries: SeriesEntry[];
  variant?: 'key' | 'figures';
  label?: string;
  className?: string;
  /** A page hook in place of the default one, for a key the checks find by its own name. */
  hook?: string;
  /** The test id a chart's key already answers to. */
  testId?: string;
}) {
  if (entries.length === 0) return null;
  const own = variant === 'figures' ? `${styles.key} ${styles.figures}` : styles.key;
  return (
    <ul
      className={className === undefined ? own : `${own} ${className}`}
      data-mock={hook ?? (variant === 'figures' ? 'series-figures' : 'series-key')}
      aria-label={label}
      data-testid={testId}
    >
      {entries.map((entry) => (
        <li key={entry.id} data-series={entry.id}>
          <SeriesChip entry={entry} />
          <span>
            {entry.name}
            {entry.figure === undefined ? '' : ` ${entry.figure}`}
          </span>
        </li>
      ))}
    </ul>
  );
}

/** One chip before a name: a chart panel's series, or a drive's row in the size tile. */
export function SeriesHead({ entry, children }: { entry: SeriesEntry; children: ReactNode }) {
  return (
    <span className={styles.head} data-mock="series-key" data-series={entry.id}>
      <SeriesChip entry={entry} />
      {children}
    </span>
  );
}
