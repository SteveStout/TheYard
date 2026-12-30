/**
 * Does:      Draws a stopped run's page at ?view=factory&run=<id> (ADR: The factory page leads with the gates), laid out
 *            as a release's page is: "A run the gate stopped", the version it tried to take and when, the report card
 *            (stopped, what failed, the checks the log does not name, promote), the panel that says Nothing shipped
 *            from it, the gate's card, and What happened next only when a later run took its number. A run the stopped
 *            list does not hold is the page an unlisted lane gets. No lane, no commit title.
 * Does not:  Judge a line (stopReport.ts does) or read anything beyond the one read of its run.
 * Used by:   FactoryPage.
 */
import type { MouseEvent } from 'react';
import { useReleases } from '../../../hooks/useReleases';
import { stoppedAt, whenOf } from '../../../lib/gateWords';
import { REPO, RUN_DAYS } from '../../../lib/reportWords';
import { stopLines } from '../../../lib/stopReport';
import { Readout } from '../../shared/Readout';
import countdown from '../../shared/AuctionCountdown/AuctionCountdown.module.css';
import bid from '../../vehicle/BidPanel/BidPanel.module.css';
import page from '../../vehicle/VehicleDetail/VehicleDetail.module.css';
import styles from '../FactoryRelease/FactoryRelease.module.css';
import { ReportCard } from '../ReportCard';

/** A plain click moves in place; a modified one opens the address as a link does. */
const inPlace = (move: () => void) => (event: MouseEvent) => {
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
  event.preventDefault();
  move();
};

export function FactoryStopped({
  run,
  onBack,
  onBook,
  onMove,
}: {
  run: string;
  onBack: () => void;
  onBook: () => void;
  onMove: (query: string) => void;
}) {
  const answer = useReleases({ run: Number(run) });
  const back = (
    <button type="button" className={page.back} onClick={onBack} data-mock="lane-back">
      ‹ Back to the factory
    </button>
  );
  if (answer === null) return <p className={styles.hold}>Reading the run…</p>;
  const stop = answer.stop;
  if (stop === null)
    return (
      <div className={styles.missing}>
        <p className={`op-glass ${styles.note}`}>
          This lane is not listed. A lane is listed only once it is marked public; the rest are
          counted.
        </p>
        {back}
      </div>
    );
  const { rows, failed } = stopLines(answer.gates, stop);
  const named = stoppedAt(answer.gates, stop);
  const readout: [string, string][] = [
    ['Stopped', whenOf(stop.at)],
    ['Failed checks', named.length ? named.join(', ') : 'Not named in the log'],
    ['Tried to take', stop.version],
    ['Run', String(stop.run)],
  ];
  return (
    <article className={styles.release}>
      {back}
      <header className={page.header}>
        <div>
          <h1 id="factory-title" className={page.title}>
            A run the gate stopped
          </h1>
          <p className={page.subtitle}>
            {stop.version} attempt · {whenOf(stop.at)} Central
          </p>
        </div>
        <span className={`${countdown.countdown} ${countdown.ended} ${styles.stopped}`}>
          Stopped by the gate
        </span>
      </header>
      <div className={page.layout}>
        <aside className={page.sidebar}>
          <section
            className={`${bid.panel} op-glass`}
            data-mock="lane-panel"
            aria-label="What shipped"
          >
            <p className={styles.shipped}>Shipped from this run</p>
            <p className={styles.nothing}>Nothing</p>
            <Readout rows={readout} />
            <button type="button" className={bid.bidButton} onClick={onBook}>
              Talk about a role
            </button>
          </section>
          <div className={page.sellerSlot}>
            <section className={`${page.card} op-glass`}>
              <h2 className={page.sectionTitle}>The gate</h2>
              <p className={page.dealershipMeta}>
                Every version passes the gate before it ships.{' '}
                <a
                  className={styles.gateLink}
                  href="/?view=factory&tab=gates"
                  onClick={inPlace(() => onMove('tab=gates'))}
                >
                  What each gate checks and has stopped →
                </a>
              </p>
            </section>
          </div>
        </aside>
        <div className={page.content}>
          <ReportCard
            chips={[{ tone: 'red', words: '✕ Stopped by the gate' }]}
            rows={rows}
            summary={
              <>
                AI had finished and pushed.{' '}
                {failed === 0
                  ? 'The gate stopped the run, so the live site did not change.'
                  : `${failed} ${failed === 1 ? 'check' : 'checks'} failed, so the live site did not change.`}{' '}
                <a href={`${REPO}/actions/runs/${stop.run}`} target="_blank" rel="noreferrer">
                  The run on GitHub →
                </a>{' '}
                GitHub deletes that page within {RUN_DAYS} days; the time and the failed checks stay
                in this site&apos;s own record.
              </>
            }
          />
          {answer.next !== null && (
            <section className={`op-glass ${styles.next}`} data-mock="stopped-next">
              <h2>What happened next</h2>
              <p>
                The number went to a later run, which shipped as{' '}
                <a
                  href={`/?view=factory&release=${answer.next}`}
                  onClick={inPlace(() => onMove(`release=${answer.next}`))}
                >
                  {answer.next}
                </a>
                .
              </p>
            </section>
          )}
        </div>
      </div>
    </article>
  );
}
