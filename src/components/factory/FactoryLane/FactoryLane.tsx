/**
 * Does:      Draws one lane's page, laid as a vehicle's page is (ADR: The software factory is a page of its own): Back to
 *            the factory, the title and its line, then the panel (its stage, a ring of the four stages, how long it
 *            has run or the version it shipped, its readings and Talk about a role) beside the content (the picture
 *            while it builds, or what changed with its before and after bars and the commit; then the stages), and
 *            the gate's card with the way to the Gates tab. A shipped lane's page opens with the gate report card of the
 *            version it is titled for (ADR: The factory page leads with the gates). The panel comes first on a phone. A key nobody listed is a page that says so. A lane that
 *            shipped more than one version lists each, newest first, under its own title; a lane that ended shows how
 *            long it ran, never a clock still running.
 * Does not:  Read the API (FactoryPage does), word anything (factoryWords.ts does), or link into the changelog.
 * Used by:   FactoryPage.
 */
import type { FactoryEntry, FactoryView } from '../../../lib/factory';
import {
  artOf,
  countOf,
  lengthOf,
  longDayOf,
  planWords,
  reviewBadge,
  stagesDone,
  stagesOf,
  stampOf,
  stateWords,
} from '../../../lib/factoryWords';
import { Readout } from '../../shared/Readout';
import { Ring } from '../../shared/Ring';
import countdown from '../../shared/AuctionCountdown/AuctionCountdown.module.css';
import bid from '../../vehicle/BidPanel/BidPanel.module.css';
import page from '../../vehicle/VehicleDetail/VehicleDetail.module.css';
import { FactoryBadge } from '../FactoryBadge';
import { FactoryMedia } from '../FactoryMedia';
import { FactoryStages } from '../FactoryStages';
import { ReleaseReport } from '../ReleaseCard';
import release from '../FactoryRelease/FactoryRelease.module.css';
import styles from './FactoryLane.module.css';

/** The public repository a known commit links into. */
const COMMITS = 'https://github.com/SteveStout/TheYard/commit/';

/** The status chip in the vehicle page's countdown look: the live dot while it works or once it shipped. */
function Chip({ words, on }: { words: string; on: boolean }) {
  return (
    <span className={`${countdown.countdown} ${on ? countdown.live : countdown.ended}`}>
      <span className={countdown.dot} />
      {words}
    </span>
  );
}

/** What changed: the record's sentence, the before and after bars when the data holds them, and the commit. */
function Changed({ entry }: { entry: FactoryEntry }) {
  const metric = entry.metric;
  const most = metric ? Math.max(metric.before, metric.after, 1) : 1;
  return (
    <section className={`op-glass ${styles.card}`} aria-labelledby="lane-changed-title">
      <h2 id="lane-changed-title" className={styles.cardTitle}>
        What changed
      </h2>
      <p>{entry.note ?? `${entry.title}.`}</p>
      {metric && (
        <>
          <div className={styles.measure}>
            <b>Before</b>
            <span className={styles.old} style={{ width: `${(metric.before / most) * 100}%` }} />
            <em>
              {countOf(metric.before)} {metric.unit}
            </em>
          </div>
          <div className={styles.measure}>
            <b>After</b>
            <span style={{ width: `${(metric.after / most) * 100}%` }} />
            <em>
              {countOf(metric.after)} {metric.unit}
            </em>
          </div>
        </>
      )}
      {entry.commit && (
        <p>
          <a href={`${COMMITS}${entry.commit}`} target="_blank" rel="noreferrer">
            See the commit on GitHub, co-authored by Claude →
          </a>
        </p>
      )}
    </section>
  );
}

/** Every version the lane shipped, newest first, each under its own listed title with its sentence and commit. */
function Versions({ entry }: { entry: FactoryEntry }) {
  const versions = entry.versions ?? [];
  return (
    <section
      className={`op-glass ${styles.card}`}
      aria-labelledby="lane-versions-title"
      data-mock="lane-versions"
    >
      <h2 id="lane-versions-title" className={styles.cardTitle}>
        {versions.length === 1
          ? 'The version it shipped'
          : `The ${versions.length} versions it shipped`}
      </h2>
      <ol className={styles.versions}>
        {versions.map((shipped) => (
          <li key={shipped.version}>
            <b>{shipped.version}</b> {shipped.title}
            {shipped.landed_at && <span> · {stampOf(shipped.landed_at)}</span>}
            {shipped.note && <p>{shipped.note}</p>}
            {shipped.commit && (
              <a href={`${COMMITS}${shipped.commit}`} target="_blank" rel="noreferrer">
                See the commit on GitHub →
              </a>
            )}
          </li>
        ))}
      </ol>
    </section>
  );
}

export function FactoryLane({
  entry,
  view,
  now,
  quiet,
  onBack,
  onBook,
  onMove,
}: {
  entry: FactoryEntry;
  view: FactoryView;
  now: number;
  quiet: boolean;
  onBack: () => void;
  onBook: () => void;
  onMove: (query: string) => void;
}) {
  const shipped = entry.state === 'live';
  const ended = entry.state === 'ended';
  const versions = entry.versions ?? [];
  const done = stagesDone(entry);
  const clockMs = quiet && view.reading_at ? Date.parse(view.reading_at) : now;
  const review = reviewBadge(entry.review);
  // The card is the version whose own title is the page's, else the lane's newest.
  const reported = shipped
    ? (versions.find((each) => each.title === entry.title)?.version ?? entry.version)
    : null;
  const rows: [string, string][] = shipped
    ? [
        ['Stage', 'Live'],
        ['Landed', entry.landed_at ? stampOf(entry.landed_at) : 'today'],
        ...(entry.live_seconds
          ? [['Pushed to live', lengthOf(entry.live_seconds * 1000)] as [string, string]]
          : []),
        ...(entry.tests ? [['Tests passing', countOf(entry.tests)] as [string, string]] : []),
        ['CodeRabbit', review.words.replace(' by CodeRabbit', '')],
        ['Builder', entry.model ?? 'Claude'],
      ]
    : [
        ['Stage', stateWords(entry)],
        ["Claude's plan", planWords(entry) ?? 'not reported yet'],
        ...(entry.started_at ? [['Started', stampOf(entry.started_at)] as [string, string]] : []),
        ...(view.reading_at
          ? [['Last reading', stampOf(view.reading_at)] as [string, string]]
          : []),
        ['Architect', 'Steven Stout'],
        ['Builder', entry.model ?? 'Claude'],
      ];
  const gate = shipped
    ? `This version passed the full test suite. ${
        entry.review === 'reviewed'
          ? 'CodeRabbit reviewed it.'
          : entry.review === 'rate_limited'
            ? 'CodeRabbit was rate limited and did not review it.'
            : 'CodeRabbit did not finish a review in time.'
      }`
    : 'Every version passes the full test suite before it ships. CodeRabbit reviews when it can, and the page says when it did not.';
  return (
    <article className={styles.lane}>
      <button type="button" className={page.back} onClick={onBack} data-mock="lane-back">
        ‹ Back to the factory
      </button>
      <header className={page.header}>
        <div>
          <h1 className={page.title}>{entry.title}</h1>
          <p className={page.subtitle}>
            {shipped
              ? `${entry.version} · ${entry.area} · shipped ${entry.landed_at ? longDayOf(entry.landed_at) : 'today'}`
              : `A lane in the factory · ${entry.model ?? 'Claude'} · running on WickedAwsome, my home server`}
          </p>
        </div>
        <Chip
          words={shipped ? 'Live on this site' : stateWords(entry)}
          on={entry.state !== 'stopped'}
        />
      </header>
      <div className={page.layout} data-mock="lane-layout">
        <aside className={page.sidebar}>
          <section
            className={`${bid.panel} op-glass`}
            data-mock="lane-panel"
            aria-label="Where it is"
          >
            <div className={bid.statusRow}>
              <Chip
                words={shipped ? 'Shipped' : stateWords(entry)}
                on={entry.state !== 'stopped'}
              />
              <span className={bid.bidCount}>
                {shipped ? 'passed' : `attempt ${entry.attempt}`}
              </span>
            </div>
            <div className={bid.priceRow}>
              <Ring
                value={done}
                max={4}
                size="page"
                inside={`${done} of 4`}
                label={`${done} of 4 stages done`}
              />
              <div className={bid.priceBlock}>
                <span className={bid.priceLabel}>
                  {shipped ? 'Version' : ended ? 'Ran for' : 'Running for'}
                </span>
                <span className={bid.price}>
                  {shipped
                    ? entry.version
                    : ended
                      ? entry.started_at && entry.finished_at
                        ? lengthOf(Date.parse(entry.finished_at) - Date.parse(entry.started_at))
                        : stateWords(entry)
                      : entry.started_at
                        ? lengthOf(clockMs - Date.parse(entry.started_at))
                        : stateWords(entry)}
                </span>
                {shipped && <FactoryBadge tone="ok">Live</FactoryBadge>}
                {quiet && !shipped && !ended && (
                  <FactoryBadge tone="no">No reading for 3 min</FactoryBadge>
                )}
              </div>
            </div>
            <Readout rows={rows} />
            <button type="button" className={bid.bidButton} onClick={onBook}>
              Talk about a role
            </button>
          </section>
          <div className={page.sellerSlot}>
            <section className={`${page.card} op-glass`}>
              <h2 className={page.sectionTitle} data-mock="lane-gate">
                The gate
              </h2>
              <p className={page.dealershipMeta}>
                {gate}{' '}
                <a
                  className={release.gateLink}
                  href="/?view=factory&tab=gates"
                  onClick={(event) => {
                    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0)
                      return;
                    event.preventDefault();
                    onMove('tab=gates');
                  }}
                >
                  What each gate checks and has stopped →
                </a>
              </p>
            </section>
          </div>
        </aside>
        <div className={page.content}>
          {reported && <ReleaseReport version={reported} nowMs={now} />}
          {shipped ? (
            <Changed entry={entry} />
          ) : (
            <section className="op-glass op-inset" aria-label="The lane at work">
              <FactoryMedia
                kind={artOf(entry.area)}
                chip={stateWords(entry)}
                on
                moving={!quiet && entry.state !== 'stopped'}
                fit="meet"
                size="lane"
              />
            </section>
          )}
          {versions.length > (shipped ? 1 : 0) && <Versions entry={entry} />}
          <FactoryStages stages={stagesOf(entry)} />
        </div>
      </div>
    </article>
  );
}
