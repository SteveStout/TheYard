/**
 * Does:      Draws the Live tab's gate line (ADR: The factory page leads with the gates): the last version through and
 *            when, how long it was in the gate, one station a gate in data/gates.json's order with what it said about
 *            that version, the last stop, and how many releases carry their test record. The stations tick in once
 *            when the page opens and stand still under reduced motion. Side by side on a desk, one under the other on
 *            a phone. Before the read answers the stations wait unmarked; a station with nothing to read is dashed.
 * Does not:  Judge a station (gateStations.ts does) or read on its own beyond the one releases read a visit.
 * Used by:   FactoryPage.
 */
import { useReleases } from '../../../hooks/useReleases';
import {
  GATES,
  lineGates,
  type Gate,
  type GateStop,
  type ReleasesAnswer,
} from '../../../lib/gates';
import { stationOf, type Station } from '../../../lib/gateStations';
import { numberOf, secondsOf, stopWords, whenOf } from '../../../lib/gateWords';
import styles from './GateLine.module.css';

/** The sign inside a station's mark. */
const SIGN: Record<Station['mark'], string> = {
  ok: '✓',
  red: '✕',
  warn: '!',
  none: '-',
  carried: '-',
  notyet: '-',
  author: 'AI',
};

function Stations({ stations }: { stations: Station[] }) {
  return (
    <ol className={styles.stations} aria-label="The gates, in order">
      {stations.map((station, at) => (
        <li
          key={station.gate.id}
          className={styles.station}
          data-mock="gate-station"
          data-mark={station.mark}
          style={{ ['--at' as string]: at }}
        >
          <span className={styles.mark} aria-hidden="true">
            {SIGN[station.mark]}
          </span>
          <b className={styles.name}>{station.gate.name}</b>
          <small className={styles.reading}>
            {station.lines.map((line) => (
              <span key={line}>{line}</span>
            ))}
            {station.minor && <span className={styles.minor}>{station.minor}</span>}
          </small>
        </li>
      ))}
    </ol>
  );
}

function StopLine({ stop, gates }: { stop: GateStop; gates: readonly Gate[] }) {
  return (
    <p className={styles.stop} data-mock="gate-stopline">
      <b>✕ Last stop:</b> {whenOf(stop.at)}
      <span className={styles.zone}> Central</span>. {stopWords(gates, stop)}
    </p>
  );
}

export function GateLine({ releases }: { releases?: ReleasesAnswer | null }) {
  const read = useReleases();
  const answer = releases === undefined ? read : releases;
  const newest = answer?.rows[0] ?? null;
  const gates = lineGates(answer?.gates ?? GATES, newest?.version ?? null);
  const stations: Station[] =
    answer === null
      ? gates.map((gate) => ({
          gate,
          mark: gate.reading === 'author' ? 'author' : 'none',
          lines: [],
        }))
      : gates.map((gate) => stationOf(gate, newest, answer.pages));
  const stop = answer?.stops.latest[0] ?? null;
  return (
    <section
      className={`op-glass ${styles.gate}`}
      data-mock="gate-line"
      data-read={answer === null ? 'waiting' : 'read'}
      aria-labelledby="gate-line-caption"
    >
      <header className={styles.head}>
        <h2 id="gate-line-caption" className={styles.caption} data-mock="gate-caption">
          The last version through{newest ? `: ${newest.version}` : ''}
        </h2>
        {newest?.ran_at && (
          <p className={styles.when}>
            {whenOf(newest.ran_at)} Central
            {newest.gate_seconds !== null && ` · ${secondsOf(newest.gate_seconds)} in the gate`}
          </p>
        )}
      </header>
      <Stations stations={stations} />
      {answer !== null && stop !== null && <StopLine stop={stop} gates={answer.gates} />}
      {answer !== null && (
        <p className={styles.proof} data-mock="gate-proofline">
          <b>
            {numberOf(answer.counts.with_record)} of {numberOf(answer.counts.releases)}
          </b>{' '}
          releases carry their test record.
        </p>
      )}
    </section>
  );
}
