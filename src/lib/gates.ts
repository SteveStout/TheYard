/**
 * Does:      The factory page's gates and releases (ADR: The factory page leads with the gates): the gates as
 *            data/gates.json lists them, read at build time so the station line draws its names before the read (the
 *            answer's own list draws once it arrives), the
 *            releases route's answer as /api/factory/releases sends it, and the one read of it a visit.
 * Does not:  Word anything or judge a station (gateStations.ts and gateWords.ts do), or decide what is public: the
 *            server's answer holds no lane, title or note, and a release's commit comes from the release after it.
 * Used by:   gateStations.ts, gateWords.ts, useReleases.ts, GateLine.
 */
import file from '../../data/gates.json';
import { counted } from './working';

/** A line of a release's report card, owned by a gate. */
export type GateItem = {
  at: number;
  name: string;
  note: string;
  checks: string[];
  suite: string | null;
  reads: 'ratchet' | 'review' | 'coverage' | null;
};

/** How a gate's station reads a release. */
export type GateReading =
  'tests' | 'cop' | 'ratchet' | 'review' | 'pages' | 'author' | 'landed' | 'none';

/** One gate, a row of data/gates.json. */
export type Gate = {
  id: string;
  name: string;
  checks: string;
  /** Where its result comes from: verdict, job, after landing, not logged or none. */
  from_kind: string;
  jobs: string[];
  keys: string[];
  reading: GateReading;
  count: string[];
  unit: string | null;
  aside: string | null;
  stops: string | null;
  line: number | null;
  tab: number | null;
  record: string;
  since: string | null;
  retired: string | null;
  items: GateItem[];
};

/** data/gates.json's own shape, as much of it as the page reads. */
type GateFileRow = {
  id: string;
  name: string;
  checks: string;
  from: { kind: string; jobs: string[]; keys: string[] };
  reading: string;
  count?: string[];
  unit?: string;
  aside?: string;
  stops?: string;
  line: number | null;
  tab: number | null;
  record: string;
  since: string;
  retired: string;
  items: {
    at: number;
    name: string;
    note: string;
    checks?: string[];
    suite?: string;
    ratchet?: boolean;
    review?: boolean;
    coverage?: boolean;
  }[];
};

/** The file's rows in the shape the releases route sends them: empty since and retired read as none. */
export function gatesOf(rows: readonly GateFileRow[]): Gate[] {
  return rows.map((row) => ({
    id: row.id,
    name: row.name,
    checks: row.checks,
    from_kind: row.from.kind,
    jobs: row.from.jobs,
    keys: row.from.keys,
    reading: row.reading as GateReading,
    count: row.count ?? [],
    unit: row.unit ?? null,
    aside: row.aside ?? null,
    stops: row.stops ?? null,
    line: row.line,
    tab: row.tab,
    record: row.record,
    since: row.since || null,
    retired: row.retired || null,
    items: row.items
      .map((item) => ({
        at: item.at,
        name: item.name,
        note: item.note,
        checks: item.checks ?? [],
        suite: item.suite ?? null,
        reads: item.ratchet
          ? ('ratchet' as const)
          : item.review
            ? ('review' as const)
            : item.coverage
              ? ('coverage' as const)
              : null,
      }))
      .sort((a, b) => a.at - b.at),
  }));
}

/** Every gate, in the file's order. */
export const GATES: readonly Gate[] = gatesOf(file.gates as GateFileRow[]);

/**
 * A version as four numbers, compared: below 0 when a is older.
 * @param a one version
 * @param b the other
 */
export function compareVersions(a: string, b: string): number {
  const x = a.split('.').map(Number);
  const y = b.split('.').map(Number);
  for (let i = 0; i < 4; i++) if ((x[i] ?? 0) !== (y[i] ?? 0)) return (x[i] ?? 0) - (y[i] ?? 0);
  return 0;
}

/**
 * The gates on the station line, in their places: a retired gate leaves it from the version it retired.
 * @param gates the gates
 * @param version the release the line draws; null for the newest
 */
export function lineGates(gates: readonly Gate[], version: string | null = null): Gate[] {
  return gates
    .filter((gate) => gate.line !== null)
    .filter(
      (gate) =>
        gate.retired === null || (version !== null && compareVersions(version, gate.retired) < 0)
    )
    .sort((a, b) => (a.line ?? 0) - (b.line ?? 0));
}

/** The gates on the Gates tab, in their places, a retired gate kept. */
export function tabGates(gates: readonly Gate[]): Gate[] {
  return gates.filter((gate) => gate.tab !== null).sort((a, b) => (a.tab ?? 0) - (b.tab ?? 0));
}

/** One check a record holds. */
export type CardCheck = { name: string; passed: boolean; seconds: number | null };

/** One suite a record holds; carried names the release whose gate ran it. */
export type CardSuite = {
  id: string;
  passed: number;
  failed: number;
  seconds: number | null;
  carried: string | null;
};

/** One release's gate card. Checks and suites are null for a release with no record of its own. */
export type GateCard = {
  version: string;
  commit: string | null;
  run_id: number | null;
  ran_at: string | null;
  gate_seconds: number | null;
  checks: CardCheck[] | null;
  suites: CardSuite[] | null;
  record_sha256: string | null;
  review: { said: string; critical: number; major: number; minor: number; trivial: number } | null;
  ratchet: { held: number; of: number } | null;
  coverage: { lines: number; branches: number } | null;
  attested: boolean | null;
};

/** A gate run that stopped a version: its run, the version it tried to take, when, and the jobs the log names. */
export type GateStop = { run: number; version: string; at: string; failed: string[] };

/** A count for one week, keyed by its Monday. */
export type GateWeek = { week: string; count: number };

/** One of the ratchet's numbers from its first version to now. */
export type GateNumber = {
  key: string;
  first: number;
  now: number;
  rises: number;
  last_rise: string | null;
  line: number[];
};

/** The releases route's answer. */
export type ReleasesAnswer = {
  as_of: string;
  live: { version: string; commit: string };
  /** The gates as the server read data/gates.json; the build's own copy draws until it arrives. */
  gates: Gate[];
  counts: {
    releases: number;
    first: string | null;
    with_record: number;
    with_run: number;
    failed: string[];
    carried: number;
    attested: number;
    first_run: string | null;
  };
  /** A letter a release, oldest first: r record and run, o own record only, f a failed test, n no record. */
  squares: string;
  rows: GateCard[];
  more: boolean;
  release: GateCard | null;
  stops: {
    count: number;
    since: string | null;
    by_job: Record<string, number>;
    unnamed: number;
    weeks: GateWeek[];
    latest: GateStop[];
  };
  stop: GateStop | null;
  next: string | null;
  review: {
    weeks: { week: string; reviewed: number; rate_limited: number; not_in_time: number }[];
    reviewed: number;
    rate_limited: number;
    not_in_time: number;
    critical: number;
    major: number;
    minor: number;
    trivial: number;
    tracked: number;
    fixed: number;
    wrong: number;
    held: number;
  };
  ratchet: {
    first: string | null;
    first_date: string | null;
    now: string | null;
    in_a_row: number;
    numbers: GateNumber[];
  };
  pages: { up: number; checked: number; at: string } | null;
};

/** What one read asks for: older cards before a version, a release's card, a stopped run. */
export type ReleasesQuery = {
  before?: string;
  count?: number;
  release?: string;
  run?: number;
};

/** The route's address for a query. */
export function releasesUrl(query: ReleasesQuery = {}): string {
  const params = new URLSearchParams();
  if (query.before) params.set('before', query.before);
  if (query.count) params.set('count', String(query.count));
  if (query.release) params.set('release', query.release);
  if (query.run) params.set('run', String(query.run));
  const text = params.toString();
  return `/api/factory/releases${text ? `?${text}` : ''}`;
}

/** The answer when it has the shape the page draws from, else null. */
export function releasesFrom(value: unknown): ReleasesAnswer | null {
  if (typeof value !== 'object' || value === null) return null;
  const answer = value as Partial<ReleasesAnswer>;
  return Array.isArray(answer.rows) &&
    Array.isArray(answer.gates) &&
    typeof answer.squares === 'string' &&
    typeof answer.counts === 'object' &&
    typeof answer.stops === 'object'
    ? (answer as ReleasesAnswer)
    : null;
}

/**
 * One read of the releases, in the background so the working lock never shows for it; null on anything but a 200.
 * @param query what to ask for
 * @param signal cancels the read when the page closes
 */
export async function readReleases(
  query: ReleasesQuery = {},
  signal?: AbortSignal
): Promise<ReleasesAnswer | null> {
  try {
    const response = await counted(() => fetch(releasesUrl(query), { signal }), {
      background: true,
    });
    return response.ok ? releasesFrom(await response.json()) : null;
  } catch {
    return null;
  }
}
