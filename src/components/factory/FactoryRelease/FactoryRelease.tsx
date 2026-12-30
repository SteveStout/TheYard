/**
 * Does:      Draws one release's page at ?view=factory&release=<version> (ADR: The factory page leads with the gates),
 *            laid out as a lane's page is: Back to the factory, "Release <version>" and when it went through the gate,
 *            then the gate report card with Check it yourself beside the panel of its readings and Talk about a role.
 *            The panel comes first on a phone. A version no card is kept for says so, as a lane nobody listed does.
 * Does not:  Judge or word a line (reportWords.ts does), or name a lane, a title or a commit title.
 * Used by:   FactoryPage.
 */
import { useReleases } from '../../../hooks/useReleases';
import { numberOf, secondsOf, whenOf } from '../../../lib/gateWords';
import { Readout } from '../../shared/Readout';
import countdown from '../../shared/AuctionCountdown/AuctionCountdown.module.css';
import bid from '../../vehicle/BidPanel/BidPanel.module.css';
import page from '../../vehicle/VehicleDetail/VehicleDetail.module.css';
import { ReleaseCard } from '../ReleaseCard';
import styles from './FactoryRelease.module.css';

export function FactoryRelease({
  version,
  nowMs,
  onBack,
  onBook,
}: {
  version: string;
  nowMs: number;
  onBack: () => void;
  onBook: () => void;
}) {
  const answer = useReleases({ release: version });
  const back = (
    <button type="button" className={page.back} onClick={onBack} data-mock="lane-back">
      ‹ Back to the factory
    </button>
  );
  if (answer === null) return <p className={styles.hold}>Reading the release…</p>;
  const card = answer.release;
  if (card === null)
    return (
      <div className={styles.missing}>
        <p className={`op-glass ${styles.note}`}>
          This release is not listed. Every release from {answer.counts.first} has a page.
        </p>
        {back}
      </div>
    );
  const ran = (card.suites ?? []).filter((suite) => suite.carried === null);
  const carried = (card.suites ?? []).filter((suite) => suite.carried !== null);
  const rows: [string, string][] = [
    ['Version', card.version],
    ['Gate time', card.gate_seconds !== null ? secondsOf(card.gate_seconds) : 'not kept'],
    [
      'Ran for this release',
      numberOf(ran.reduce((sum, suite) => sum + suite.passed + suite.failed, 0)),
    ],
    [
      'Carried forward',
      carried.length ? numberOf(carried.reduce((sum, suite) => sum + suite.passed, 0)) : 'None',
    ],
    ['Run', card.run_id !== null ? String(card.run_id) : 'not recorded'],
  ];
  return (
    <article className={styles.release}>
      {back}
      <header className={page.header}>
        <div>
          <h1 id="factory-title" className={page.title}>
            Release {card.version}
          </h1>
          <p className={page.subtitle}>
            {card.ran_at
              ? `Went through the gate ${whenOf(card.ran_at)} Central`
              : 'No record of its own'}
          </p>
        </div>
        <span className={`${countdown.countdown} ${countdown.live}`}>
          <span className={countdown.dot} />
          Passed the gate
        </span>
      </header>
      <div className={page.layout}>
        <aside className={page.sidebar}>
          <section
            className={`${bid.panel} op-glass`}
            data-mock="lane-panel"
            aria-label="The release"
          >
            <div className={bid.statusRow}>
              <span className={styles.passed}>Passed the gate</span>
            </div>
            <Readout rows={rows} />
            <button type="button" className={bid.bidButton} onClick={onBook}>
              Talk about a role
            </button>
          </section>
        </aside>
        <div className={page.content}>
          <ReleaseCard card={card} gates={answer.gates} nowMs={nowMs} />
        </div>
      </div>
    </article>
  );
}
