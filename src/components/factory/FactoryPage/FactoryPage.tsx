/**
 * Does:      Draws the software factory at ?view=factory (ADR: The software factory is a page of its own): the head
 *            ("AI writes it. My gates decide what ships." on Live, with the gate line and its line under it, ADR: The
 *            factory page leads with the gates; "What shipped" on History), then the Live tab, the Gates tab (?tab=gates),
 *            a release's page (?release=<version>), a stopped run's page (?run=<id>), the History
 *            tab (?tab=history, with ?window=30d or all) or one lane's page (?lane=<key>), from the reading it asks for
 *            every 30 seconds while it is open and in view. A server with no reading for three minutes is quiet: the
 *            belt and the clock stop. The reading's age and every running time are counted on the server's clock (its
 *            as_of plus the time since the answer arrived), so a visitor whose clock is off sees the same page.
 *            Every Talk about a role opens the booking sheet.
 * Does not:  Read the address bar (App.tsx hands in the page's part of it) or word anything (factoryWords.ts does).
 * Used by:   lateViews.tsx.
 */
import { useEffect, useState } from 'react';
import { useFactory } from '../../../hooks/useFactory';
import { factoryClock, placeOf } from '../../../lib/factory';
import { docKeyForSlug } from '../../../library/addresses';
import type { DocKey } from '../../../library/documents';
import { BookSheet } from '../../review/BookSheet';
import { PageHead } from '../../shared/PageHead';
import { FactoryHistory } from '../FactoryHistory';
import { FactoryLane } from '../FactoryLane';
import { FactoryLive, type FactoryMoves } from '../FactoryLive';
import { FactoryGates } from '../FactoryGates';
import { FactoryRelease } from '../FactoryRelease';
import { FactoryStopped } from '../FactoryStopped';
import { GateLine } from '../GateLine';
import styles from './FactoryPage.module.css';

/** The headline on Live (ADR: The factory page leads with the gates); History keeps its own. */
const HEADLINE = 'AI writes it. My gates decide what ships.';
const LEDE =
  'I design it and set the rules. Claude writes the code. A version reaches this site only when the gate passes it.';
const GATES_LEDE =
  'Every station between a written prompt and this site: what it checks, what it stopped, and what it missed.';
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
    if (place.lane !== null || place.release !== null || place.run !== null) window.scrollTo(0, 0);
  }, [place.lane, place.release, place.run]);
  const view = answer?.view ?? null;
  // The server's clock, never the visitor's: a clock four minutes fast would read every reading as stale.
  const clock = answer === null ? null : factoryClock(answer, now);
  const quiet = clock?.quiet ?? false;
  const serverNow = clock?.serverNow ?? now;
  const moves: FactoryMoves = {
    onMove,
    onOpenLane: (key) => onMove(`lane=${key}`),
    onOpenDoc: (slug) => onOpenDoc(docKeyForSlug(slug)),
    onOpenReview,
    onBook: () => setBooking(true),
  };
  const history = place.tab === 'history';
  const gates = place.tab === 'gates';
  const head = (
    <div data-mock="factory-head">
      <PageHead
        eyebrow={[
          'Steven Stout',
          'AI software factory',
          history ? 'History' : gates ? 'Gates' : 'Live',
        ]}
        title={history ? 'What shipped' : HEADLINE}
        titleId="factory-title"
        lede={history ? HISTORY_LEDE : gates ? GATES_LEDE : undefined}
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
            now={serverNow}
            quiet={quiet}
            onBack={() => onMove('')}
            onBook={moves.onBook}
            onMove={onMove}
          />
        )
      ) : place.release !== null ? (
        <FactoryRelease
          version={place.release}
          nowMs={serverNow}
          onBack={() => onMove('')}
          onBook={moves.onBook}
        />
      ) : place.run !== null ? (
        <FactoryStopped
          run={place.run}
          onBack={() => onMove('')}
          onBook={moves.onBook}
          onMove={onMove}
        />
      ) : gates ? (
        <>
          {head}
          <FactoryGates moves={moves} />
        </>
      ) : (
        <>
          {head}
          {!history && (
            <>
              <GateLine onMove={onMove} />
              <p className={styles.lede} data-mock="factory-lede">
                {LEDE}
              </p>
            </>
          )}
          {view === null ? (
            <p className={styles.hold}>Reading the factory…</p>
          ) : history ? (
            <FactoryHistory view={view} place={place} moves={moves} />
          ) : (
            <FactoryLive view={view} quiet={quiet} now={serverNow} moves={moves} />
          )}
        </>
      )}
      <BookSheet open={booking} onClose={() => setBooking(false)} onAction={() => {}} />
    </section>
  );
}
