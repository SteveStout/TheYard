/**
 * Does:      Draws the Live tab's gate line (ADR: The factory page leads with the gates): the last version through and
 *            when, how long it was in the gate, one station a gate in data/gates.json's order with what it said about
 *            that version, the last stop, and how many releases carry their test record. The stations tick in once
 *            when the page opens and stand still under reduced motion. Side by side on a desk, one under the other on
 *            a phone. Before the read answers the stations wait unmarked; a station with nothing to read is dashed. The
 *            caption opens the release's page, the last stop its run's page, and Check the proof the Gates tab.
 * Does not:  Judge a station (gateStations.ts does) or read on its own beyond the one releases read a visit.
 * Used by:   FactoryPage.
 */
import type { MouseEvent } from 'react';
import { useReleases } from '../../../hooks/useReleases';
import {
  GATES,
  lineGates,
  type Gate,
  type GateStop,
  type ReleasesAnswer,
} from '../../../lib/gates';
import { MARK_SIGN, stationOf, type Station } from '../../../lib/gateStations';
import { numberOf, secondsOf, stopWords, whenOf } from '../../../lib/gateWords';
import styles from './GateLine.module.css';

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
            {MARK_SIGN[station.mark]}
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

/** A plain click moves in place; a modified one opens the address as a link does. */
const inPlace = (move: () => void) => (event: MouseEvent) => {
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
  event.preventDefault();
  move();
};

function StopLine({
  stop,
  gates,
  onMove,
}: {
  stop: GateStop;
  gates: readonly Gate[];
  onMove: (query: string) => void;
}) {
  return (
    <a
      className={styles.stop}
      href={`/?view=factory&run=${stop.run}`}
      onClick={inPlace(() => onMove(`run=${stop.run}`))}
      data-mock="gate-stopline"
    >
      <b>✕ Last stop:</b> {whenOf(stop.at)}
      <span className={styles.zone}> Central</span>. {stopWords(gates, stop)} →
    </a>
  );
}

export function GateLine({
  releases,
  onMove,
}: {
  releases?: ReleasesAnswer | null;
  onMove: (query: string) => void;
}) {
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
        <h2 id="gate-line-caption" className={styles.caption}>
          {newest ? (
            <a
              href={`/?view=factory&release=${newest.version}`}
              onClick={inPlace(() => onMove(`release=${newest.version}`))}
              data-mock="gate-caption"
            >
              The last version through: {newest.version} ›
            </a>
          ) : (
            <span data-mock="gate-caption">The last version through</span>
          )}
        </h2>
        {newest?.ran_at && (
          <p className={styles.when}>
            {whenOf(newest.ran_at)} Central
            {newest.gate_seconds !== null && ` · ${secondsOf(newest.gate_seconds)} in the gate`}
          </p>
        )}
      </header>
      <Stations stations={stations} />
      {answer !== null && stop !== null && (
        <StopLine stop={stop} gates={answer.gates} onMove={onMove} />
      )}
      {answer !== null && (
        <p className={styles.proof} data-mock="gate-proofline">
          <b>
            {numberOf(answer.counts.with_record)} of {numberOf(answer.counts.releases)}
          </b>{' '}
          releases carry their test record.{' '}
          <a href="/?view=factory&tab=gates" onClick={inPlace(() => onMove('tab=gates'))}>
            Check the proof →
          </a>
        </p>
      )}
    </section>
  );
}
