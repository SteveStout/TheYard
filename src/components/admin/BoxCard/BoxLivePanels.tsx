/**
 * The box's live panels (ADR: The box reports itself, the addendum on the live panels): each core, the memory
 * and swap, the network and the GPUs over the last sixty seconds, read from GET /api/admin/cloud/box/live every two
 * seconds while the card is open and the tab is in view, and never otherwise. After the memory, the disks over the
 * last day, the card's own day tile from the kept minutes (the addendum on the disks at the front), because a
 * drive's space moves in hours. Past ten seconds without a sample the
 * panels say so in blue; the GPUs' panel says when the cards were read, amber when that is stale. The layout is
 * src/lib/box/boxLive.ts; this draws it.
 */
import { useEffect, useState } from 'react';
import {
  type BoxLiveReport,
  isStale,
  LIVE_BOX,
  type LivePanel,
  livePanels,
  readBoxLive,
  shouldPoll,
} from '../../../lib/box/boxLive';
import { type CloudDayTile, dayPanel } from '../../../lib/box/boxDisks';
import styles from './BoxCard.module.css';

/** How often the panels ask, in milliseconds: the box's own cadence. */
const POLL_MS = 2000;

const SERIES = [styles.series1, styles.series2, styles.series3, styles.series4];

/** The ring, read every two seconds while the card is mounted and the tab is visible. */
function useLiveRing(): BoxLiveReport | null {
  const [report, setReport] = useState<BoxLiveReport | null>(null);
  useEffect(() => {
    let timer: ReturnType<typeof setInterval> | null = null;
    let alive = true;
    // A failed read leaves the last answer, which the stale line then names.
    const read = async () => {
      const answer = await readBoxLive();
      if (answer !== null && alive) setReport(answer);
    };
    const sync = () => {
      const poll = shouldPoll(alive, document.visibilityState);
      if (poll && timer === null) {
        void read();
        timer = setInterval(() => void read(), POLL_MS);
      } else if (!poll && timer !== null) {
        clearInterval(timer);
        timer = null;
      }
    };
    sync();
    document.addEventListener('visibilitychange', sync);
    return () => {
      alive = false;
      if (timer !== null) clearInterval(timer);
      document.removeEventListener('visibilitychange', sync);
    };
  }, []);
  return report;
}

export function BoxLivePanels({ day }: { day?: CloudDayTile | null }) {
  const report = useLiveRing();
  const stale = isStale(report);
  const live: (LivePanel & { span?: string; legend?: string })[] =
    report === null
      ? livePanels({ as_of_ms: 0, cadence_seconds: 2, silent_seconds: null, samples: [] })
      : livePanels(report);
  // The disks' day goes right after the memory, as the approved mock draws it.
  const at = live.findIndex((panel) => panel.key === 'memory') + 1;
  const panels = day == null ? live : [...live.slice(0, at), dayPanel(day), ...live.slice(at)];
  return (
    <section className={styles.live} data-testid="box-live" aria-label="The box, live">
      {stale && (
        <p className={styles.stale} data-testid="box-live-stale">
          no live sample
          {report?.silent_seconds != null
            ? `: the newest is ${report.silent_seconds} s old`
            : ' yet'}
        </p>
      )}
      <div className={styles.panels}>
        {panels.map((panel) => (
          <figure
            key={panel.key}
            className={`${styles.panel} op-glass`}
            data-testid={`box-live-${panel.key}`}
            data-mock={panel.span === undefined ? undefined : `disk-live-tile`}
          >
            <figcaption className={styles.caption}>
              <span className={styles.panelTitle}>{panel.title}</span>
              <span className={styles.figures}>{panel.figures}</span>
            </figcaption>
            {panel.asOf !== undefined && (
              <p
                className={panel.asOf.stale ? `${styles.asOf} ${styles.asOfStale}` : styles.asOf}
                data-testid={`box-live-${panel.key}-as-of`}
                data-stale={panel.asOf.stale}
              >
                {panel.asOf.words}
              </p>
            )}
            <svg
              className={styles.chart}
              viewBox={`0 0 ${LIVE_BOX.width} ${LIVE_BOX.height}`}
              role="img"
              aria-label={
                panel.span === undefined
                  ? `${panel.title}, the last 60 seconds${panel.figures === '' ? ', nothing read yet' : `: ${panel.figures}`}`
                  : `${panel.title}: ${panel.figures}`
              }
            >
              {panel.lines.map((line, index) => (
                <path
                  key={line.name}
                  className={`${styles.line} ${SERIES[index % SERIES.length]}`}
                  d={line.path}
                />
              ))}
            </svg>
            <p className={styles.axis}>
              <span>{panel.span ?? '60 s'}</span>
              <span>top {panel.top}</span>
              <span>now</span>
            </p>
            <p className={styles.legend}>
              {panel.legend ?? panel.lines.map((line) => line.name).join(' · ')}
            </p>
          </figure>
        ))}
      </div>
    </section>
  );
}
