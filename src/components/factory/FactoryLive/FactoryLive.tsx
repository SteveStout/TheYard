/**
 * Does:      Draws the factory's Live tab (ADR: The software factory is a page of its own): the tabs, the band, the
 *            how-line with the sandbox's and the traffic cop's records, the four figures, the one row of filters, the
 *            newest six listed cards three across, the count line, the line for what shipped unlisted today, and
 *            Keep going. On a phone the cards come straight after the band, and the filters wait behind a button.
 * Does not:  Read the API (FactoryPage does) or word anything (factoryWords.ts does).
 * Used by:   FactoryPage.
 */
import { useState, type MouseEvent } from 'react';
import type { FactoryView } from '../../../lib/factory';
import { filterFactory, NO_FACTORY_FILTER, type FactoryFilter } from '../../../lib/factoryFilter';
import { countLine, countOf, unlistedLine } from '../../../lib/factoryWords';
import grid from '../../inventory/InventoryGrid/InventoryGrid.module.css';
import { FactoryBand } from '../FactoryBand';
import { FactoryCard } from '../FactoryCard';
import { FactoryFilters } from '../FactoryFilters';
import { FactoryKeep } from '../FactoryKeep';
import { FactoryTabs } from '../FactoryTabs';
import styles from './FactoryLive.module.css';

/** The Live tab lists the newest six; the rest are the History tab's. */
export const CARDS_SHOWN = 6;

/** The two records the how-line names: where Claude builds, and what decides what lands. */
const SANDBOX_DOC = 'adr-coding-lanes-run-in-a-sandbox-on-wickedawsome';
const COP_DOC = 'adr-one-traffic-cop-for-main';

export type FactoryMoves = {
  onMove: (query: string) => void;
  onOpenLane: (key: string) => void;
  onOpenDoc: (slug: string) => void;
  onOpenReview: () => void;
  onBook: () => void;
};

export function FactoryLive({
  view,
  quiet,
  now,
  moves,
}: {
  view: FactoryView;
  quiet: boolean;
  now: number;
  moves: FactoryMoves;
}) {
  const [filter, setFilter] = useState<FactoryFilter>(NO_FACTORY_FILTER);
  const [filtersOpen, setFiltersOpen] = useState(false);
  const shown = filterFactory(view.cards, view.running, filter).slice(0, CARDS_SHOWN);
  const doc = (slug: string) => (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    moves.onOpenDoc(slug);
  };
  const figures: [string, string][] = [
    [countOf(view.figures.today), 'versions shipped today'],
    [countOf(view.figures.week), 'versions in 7 days'],
    view.figures.tests !== null
      ? [countOf(view.figures.tests), 'tests passing']
      : ['All', 'tests pass before a version ships'],
    [countOf(view.figures.stopped), 'gate runs stopped in 7 days'],
  ];
  return (
    <div className={styles.live}>
      <div className={styles.tabRow}>
        <FactoryTabs
          label="The factory's views"
          mock="factory-tabs"
          tabs={[
            { label: 'Live', query: '', current: true },
            { label: 'History', query: 'tab=history', current: false },
          ]}
          onMove={moves.onMove}
        />
        <button
          type="button"
          className={styles.filterButton}
          aria-expanded={filtersOpen}
          aria-controls="factory-filters"
          onClick={() => setFiltersOpen((open) => !open)}
        >
          Filter and sort
        </button>
      </div>
      <FactoryBand view={view} quiet={quiet} now={now} onOpen={moves.onOpenLane} />
      <p className={styles.how} data-mock="factory-how">
        A written prompt, then Claude builds it in{' '}
        <a href={`/?doc=${SANDBOX_DOC}`} onClick={doc(SANDBOX_DOC)}>
          a sandbox on my home server
        </a>
        , then the full test suite, then CodeRabbit when it can, then live, one version at a time
        through{' '}
        <a href={`/?doc=${COP_DOC}`} onClick={doc(COP_DOC)}>
          the traffic cop
        </a>
        .
      </p>
      <div className={styles.stats} data-mock="factory-stats">
        {figures.map(([figure, words]) => (
          <div key={words} className={`op-glass op-tile ${styles.stat}`} data-mock="factory-stat">
            <b>{figure}</b>
            <span>{words}</span>
          </div>
        ))}
      </div>
      <FactoryFilters
        filter={filter}
        count={countLine(shown.length, view)}
        open={filtersOpen}
        onChange={setFilter}
      />
      <ul className={`${grid.grid} ${styles.cards}`} data-mock="factory-cards">
        {shown.map((entry, n) => (
          <FactoryCard
            key={entry.key}
            entry={entry}
            newest={n === 0 && filter.sort === 'new'}
            moving={!quiet}
            onOpen={moves.onOpenLane}
          />
        ))}
      </ul>
      {shown.length === 0 && (
        <p className={styles.none}>No listed version matches these filters.</p>
      )}
      <p className={`op-glass ${styles.unlisted}`} data-mock="factory-private">
        {unlistedLine(view.unlisted_today)}
      </p>
      <FactoryKeep
        onOpenReview={moves.onOpenReview}
        onOpenGate={() => moves.onOpenDoc(COP_DOC)}
        onBook={moves.onBook}
      />
    </div>
  );
}
