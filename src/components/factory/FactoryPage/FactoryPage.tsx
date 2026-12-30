/**
 * Does:      Draws the software factory at ?view=factory (ADR: The software factory is a page of its own): the head
 *            ("My software factory, built by AI" on Live, "What shipped" on History), then the Live tab, the History
 *            tab (?tab=history, with ?window=30d or all) or one lane's page (?lane=<key>), from the reading it asks for
 *            every 30 seconds while it is open and in view. A server with no reading for three minutes is quiet: the
 *            belt and the clock stop. Every Talk about a role opens the booking sheet.
 * Does not:  Read the address bar (App.tsx hands in the page's part of it) or word anything (factoryWords.ts does).
 * Used by:   lateViews.tsx.
 */
import { useEffect, useState } from 'react';
import { useFactory } from '../../../hooks/useFactory';
import { placeOf } from '../../../lib/factory';
import { docKeyForSlug } from '../../../library/addresses';
import type { DocKey } from '../../../library/documents';
import { BookSheet } from '../../review/BookSheet';
import { PageHead } from '../../shared/PageHead';
import { FactoryHistory } from '../FactoryHistory';
import { FactoryLane } from '../FactoryLane';
import { FactoryLive, type FactoryMoves } from '../FactoryLive';
import styles from './FactoryPage.module.css';

/** No reading for this long and the server is quiet. */
export const QUIET_MS = 3 * 60_000;

const LEDE =
  'I designed it and set the rules. AI built it, and it builds this site. A lane is one job given to Claude, taken from prompt to live.';
const HISTORY_LEDE =
  'Newest first. Each line is a version that passed the full test suite. Stopped runs are counted too.';

export function FactoryPage({
  query,
  now,
  onMove,
  onOpenDoc,
  onOpenReview,
}: {
  /** The page's part of the address: tab=history&window=30d, or lane=<key>. */
  query: string;
  now: number;
  onMove: (query: string) => void;
  onOpenDoc: (key: DocKey | null) => void;
  onOpenReview: () => void;
}) {
  const place = placeOf(query);
  const answer = useFactory(place);
  const [booking, setBooking] = useState(false);
  useEffect(() => {
    if (place.lane !== null) window.scrollTo(0, 0);
  }, [place.lane]);
  const view = answer?.view ?? null;
  const quiet =
    view !== null &&
    (view.quiet || view.reading_at === null || now - Date.parse(view.reading_at) > QUIET_MS);
  const moves: FactoryMoves = {
    onMove,
    onOpenLane: (key) => onMove(`lane=${key}`),
    onOpenDoc: (slug) => onOpenDoc(docKeyForSlug(slug)),
    onOpenReview,
    onBook: () => setBooking(true),
  };
  const history = place.tab === 'history';
  const head = (
    <div data-mock="factory-head">
      <PageHead
        eyebrow={['Steven Stout', 'AI software factory', history ? 'History' : 'Live']}
        title={history ? 'What shipped' : 'My software factory, built by AI'}
        titleId="factory-title"
        lede={history ? HISTORY_LEDE : LEDE}
      />
    </div>
  );
  return (
    <section className={styles.page} aria-labelledby="factory-title" data-testid="factory-page">
      {place.lane !== null ? (
        answer === null ? (
          <p className={styles.hold}>Reading the factory…</p>
        ) : answer.lane === null ? (
          <div className={styles.missing}>
            {head}
            <p className={`op-glass ${styles.note}`}>
              This lane is not listed. A lane is listed only once it is marked public; the rest are
              counted.
            </p>
            <button type="button" className={styles.back} onClick={() => onMove('')}>
              ‹ Back to the factory
            </button>
          </div>
        ) : (
          <FactoryLane
            entry={answer.lane}
            view={answer.view}
            now={now}
            quiet={quiet}
            onBack={() => onMove('')}
            onBook={moves.onBook}
          />
        )
      ) : (
        <>
          {head}
          {view === null ? (
            <p className={styles.hold}>Reading the factory…</p>
          ) : history ? (
            <FactoryHistory view={view} place={place} moves={moves} />
          ) : (
            <FactoryLive view={view} quiet={quiet} now={now} moves={moves} />
          )}
        </>
      )}
      <BookSheet open={booking} onClose={() => setBooking(false)} onAction={() => {}} />
    </section>
  );
}
