/**
 * Does:      Draws the factory's History tab (ADR: The software factory is a page of its own): the tabs, the window's
 *            three choices (7 days, 30 days, All), then a card a Central day, newest first, with a row a listed version
 *            (its time, number, title and CodeRabbit's word), a red row for a stopped run of a public lane, and one
 *            count line for what shipped or stopped unlisted; then Keep going.
 * Does not:  Read the API (FactoryPage does) or link into the changelog: a row opens the version's own page.
 * Used by:   FactoryPage.
 */
import type { FactoryDay, FactoryPlace, FactoryRow, FactoryView } from '../../../lib/factory';
import {
  clockOf,
  dayCount,
  failedWords,
  reviewBadge,
  stoppedDayLine,
  unlistedDayLine,
} from '../../../lib/factoryWords';
import { FactoryBadge } from '../FactoryBadge';
import { FactoryKeep } from '../FactoryKeep';
import type { FactoryMoves } from '../FactoryLive';
import { FactoryTabs } from '../FactoryTabs';
import styles from './FactoryHistory.module.css';

/** One line of a day: a listed version, or a stopped run. */
function Row({ row, onOpen }: { row: FactoryRow; onOpen: (key: string) => void }) {
  const stopped = row.version === null;
  const badge = reviewBadge(row.review, true);
  return (
    <a
      className={`${styles.row} ${stopped ? styles.stop : ''}`}
      href={`/?view=factory&lane=${row.key}`}
      data-mock="factory-row"
      onClick={(event) => {
        if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
        event.preventDefault();
        onOpen(row.key);
      }}
    >
      <span className={styles.muted}>{clockOf(row.at)}</span>
      <b>{row.version ?? 'Stopped'}</b>
      <span className={styles.title}>{row.title}</span>
      <span className={styles.badge}>
        {stopped ? (
          <FactoryBadge tone="red">{failedWords(row)}</FactoryBadge>
        ) : (
          <FactoryBadge tone={badge.tone}>{badge.words}</FactoryBadge>
        )}
      </span>
      <span className={`${styles.muted} ${styles.go}`} aria-hidden="true">
        ›
      </span>
    </a>
  );
}

function Day({ day, onOpen }: { day: FactoryDay; onOpen: (key: string) => void }) {
  return (
    <section className={`op-glass ${styles.day}`} aria-label={day.label} data-mock="factory-day">
      <h2 className={styles.dayHead}>
        {day.label}
        <small>{dayCount(day.shipped, day.stopped)}</small>
      </h2>
      {day.rows.map((row) => (
        <Row key={`${row.key}-${row.at}`} row={row} onOpen={onOpen} />
      ))}
      {day.unlisted > 0 && <p className={styles.count}>{unlistedDayLine(day.unlisted)}</p>}
      {day.stopped_unlisted > 0 && (
        <p className={styles.count}>{stoppedDayLine(day.stopped_unlisted)}</p>
      )}
    </section>
  );
}

export function FactoryHistory({
  view,
  place,
  moves,
}: {
  view: FactoryView;
  place: FactoryPlace;
  moves: FactoryMoves;
}) {
  const windowTab = (label: string, window: FactoryPlace['window']) => ({
    label,
    query: window === '7d' ? 'tab=history' : `tab=history&window=${window}`,
    current: place.window === window,
  });
  return (
    <div className={styles.history}>
      <FactoryTabs
        label="The factory's views"
        mock="factory-tabs"
        tabs={[
          { label: 'Live', query: '', current: false },
          { label: 'History', query: 'tab=history', current: true },
        ]}
        onMove={moves.onMove}
      />
      <FactoryTabs
        label="How far back"
        tabs={[windowTab('7 days', '7d'), windowTab('30 days', '30d'), windowTab('All', 'all')]}
        onMove={moves.onMove}
      />
      {view.days.length === 0 && (
        <p className={`op-glass ${styles.day} ${styles.count}`}>Nothing shipped in this window.</p>
      )}
      {view.days.map((day) => (
        <Day key={day.date} day={day} onOpen={moves.onOpenLane} />
      ))}
      <FactoryKeep
        onOpenReview={moves.onOpenReview}
        onOpenGate={() => moves.onOpenDoc('adr-one-traffic-cop-for-main')}
        onBook={moves.onBook}
      />
    </div>
  );
}
