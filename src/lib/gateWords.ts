/**
 * Does:      Words the factory page's gates (ADR: The factory page leads with the gates): a gate's seconds ("1 min 52 s"),
 *            a release's time on Central's clock ("Wed 12/30, 12:55 AM Central"), the jobs a stopped run's log names as
 *            the gates that own them, the last stop's sentence and the proof line's count.
 * Does not:  Judge a station (gateStations.ts does) or read anything.
 * Used by:   gateStations.ts, gateTab.ts, GateLine, StopList.
 */
import { type Gate, type GateStop } from './gates';

const ZONE = 'America/Chicago';

const DAY_CLOCK = /*#__PURE__*/ new Intl.DateTimeFormat('en-US', {
  timeZone: ZONE,
  weekday: 'short',
  month: 'numeric',
  day: 'numeric',
  hour: 'numeric',
  minute: '2-digit',
});

/** 8,417. */
export const numberOf = (n: number): string => n.toLocaleString('en-US');

/** "57 s", "1 min 52 s", "32 min 40 s"; "1 h 4 min" past an hour. */
export function secondsOf(seconds: number): string {
  const s = Math.max(0, Math.round(seconds));
  if (s < 60) return `${s} s`;
  const minutes = Math.floor(s / 60);
  if (minutes < 60) return `${minutes} min ${s % 60} s`;
  return `${Math.floor(minutes / 60)} h ${minutes % 60} min`;
}

/** "Wed 12/30, 12:55 AM", on Central's clock. */
export function whenOf(at: string | number): string {
  const parts = Object.fromEntries(
    DAY_CLOCK.formatToParts(new Date(at)).map((part) => [part.type, part.value])
  );
  return `${parts.weekday} ${parts.month}/${parts.day}, ${parts.hour}:${parts.minute} ${parts.dayPeriod}`;
}

/** The gate that owns a job a stopped run's log names: "browser 1 of 2" is the browser gate's first half. */
export function gateOfJob(gates: readonly Gate[], job: string): Gate | null {
  const base = job.replace(/ \d+ of \d+$/, '');
  return gates.find((gate) => gate.jobs.includes(base)) ?? null;
}

/** A failed job as the page names it: the gate's name, or "browser tests, part 1" for a browser half. */
export function jobWords(gates: readonly Gate[], job: string): string {
  const half = /^browser (\d+) of \d+$/.exec(job);
  if (half) return `browser tests, part ${half[1]}`;
  return gateOfJob(gates, job)?.name ?? job;
}

/** "Cosmos DB and .NET", "Cosmos DB, .NET and browser tests, part 1". */
export function andList(words: readonly string[]): string {
  if (words.length <= 1) return words.join('');
  return `${words.slice(0, -1).join(', ')} and ${words[words.length - 1]}`;
}

/** The checks a stopped run's log names, as the page says them, each once in the log's order. */
export function stoppedAt(gates: readonly Gate[], stop: GateStop): string[] {
  return [...new Set(stop.failed.map((job) => jobWords(gates, job)))];
}

/** The last stop's sentence after its time: where the gate turned the run back, or that the log names no check. */
export function stopWords(gates: readonly Gate[], stop: GateStop): string {
  const at = stoppedAt(gates, stop);
  return at.length === 0
    ? 'The gate turned back a run. The log names no check. Nothing shipped.'
    : `The gate turned back a run at ${andList(at)}. Nothing shipped.`;
}

/** "Stopped at Cosmos DB, .NET", or that the log names no check. */
export function stoppedWords(gates: readonly Gate[], stop: GateStop): string {
  const at = stoppedAt(gates, stop);
  return at.length === 0 ? 'Stopped; the log names no check' : `Stopped at ${at.join(', ')}`;
}
