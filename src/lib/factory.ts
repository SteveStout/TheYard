/**
 * Does:      The software factory page's reading as /api/factory answers it (ADR: The software factory is a page of its
 *            own), the address's own parts of the page (?tab=history or gates, ?lane=<key>, ?window=30d, ?release=<version>,
 *            ?run=<id>), and the one read.
 * Does not:  Word anything (factoryWords.ts does), filter the cards (factoryFilter.ts does), poll (useFactory.ts does)
 *            or decide what is listed: the server does, and a lane nobody marked public is only ever a count.
 *            Whether the reading is fresh, judged on the server's clock (its as_of, plus the time since the answer arrived),
 *            never the visitor's, and whether a lane building this site is at work for the In progress tag.
 * Used by:   factoryWords.ts, factoryFilter.ts, useFactory.ts, useFactoryBusy.ts, FactoryPage, FactoryLive,
 *            FactoryHistory, FactoryLane, FactoryCard, FactoryBand, FactoryStrip, loaders.ts.
 */

import { counted } from './working';

/** What CodeRabbit did with a version. */
export type FactoryReview = 'reviewed' | 'rate_limited' | 'not_reviewed';

/** A lane's stage as the box agent reads it, or live once its version landed. */
export type FactoryState = 'queued' | 'building' | 'gate' | 'stopped' | 'live' | 'ended';

/** A before and after figure a version's record holds, such as a route's bytes. */
export type FactoryMetric = { unit: string; before: number; after: number };

/** One listed lane or version: a card, the band, a lane page. */
export type FactoryEntry = {
  key: string;
  title: string;
  area: string;
  note: string | null;
  state: FactoryState;
  version: string | null;
  landed_at: string | null;
  review: FactoryReview | null;
  tests: number | null;
  lines: number | null;
  live_seconds: number | null;
  commit: string | null;
  metric: FactoryMetric | null;
  model: string | null;
  queued_at: string | null;
  started_at: string | null;
  finished_at: string | null;
  step: number | null;
  steps: number | null;
  attempt: number;
  failed: string[];
  /** On a lane's page, every version the lane shipped, newest first; empty on a card. */
  versions?: FactoryVersion[];
};

/** One version on a lane's page, under its own listed title. */
export type FactoryVersion = {
  version: string;
  commit: string | null;
  title: string;
  note: string | null;
  landed_at: string | null;
};

/** One line on a day of the history: a listed version, or a stopped run of a public lane. */
export type FactoryRow = {
  key: string;
  version: string | null;
  title: string;
  at: string;
  review: FactoryReview | null;
  failed: string[];
};

/** One Central calendar day of the history. */
export type FactoryDay = {
  date: string;
  label: string;
  shipped: number;
  rows: FactoryRow[];
  unlisted: number;
  stopped_unlisted: number;
  stopped: number;
};

/** The page's reading. */
export type FactoryView = {
  window: string;
  as_of: string;
  reading_at: string | null;
  quiet: boolean;
  private_running: number;
  running: FactoryEntry[];
  figures: { today: number; week: number; tests: number | null; stopped: number };
  cards: FactoryEntry[];
  versions: number;
  unlisted_today: number;
  days: FactoryDay[];
  last_listed: FactoryEntry | null;
  /** The lanes building this site at work at the last reading, public or private; 0 when the server is quiet. */
  theyard_running?: number;
};

/**
 * The answer: the reading, and the lane a ?lane= address names (null when it names none, or one nobody listed), and
 * when it arrived by this browser's clock, so its age is counted from then and never from the visitor's wall clock.
 */
export type FactoryAnswer = { view: FactoryView; lane: FactoryEntry | null; received_ms?: number };

/** No reading for this long and the server is quiet. */
export const QUIET_MS = 3 * 60_000;

/**
 * The server's clock now, and whether its reading is quiet: as_of plus the time since the answer arrived, and the
 * reading's age on that clock. A visitor whose clock runs fast or slow sees the same as everybody.
 * @param answer the answer, with when it arrived
 * @param nowMs this browser's clock now
 */
export function factoryClock(
  answer: FactoryAnswer,
  nowMs: number
): { serverNow: number; quiet: boolean } {
  const view = answer.view;
  const serverNow = Date.parse(view.as_of) + Math.max(0, nowMs - (answer.received_ms ?? nowMs));
  const quiet =
    view.quiet || view.reading_at === null || serverNow - Date.parse(view.reading_at) > QUIET_MS;
  return { serverNow, quiet };
}

/**
 * Whether the In progress tag shows: a lane building this site is at work, public or private, and the reading is
 * under three minutes old. Never for a missing answer, and never for the box's media or job-hunt work, which the
 * server does not count.
 * @param answer the newest answer, or null when there is none or the last read failed
 * @param nowMs this browser's clock now
 */
export function factoryBusy(answer: FactoryAnswer | null, nowMs: number): boolean {
  if (answer === null) return false;
  return (answer.view.theyard_running ?? 0) > 0 && !factoryClock(answer, nowMs).quiet;
}

/**
 * How long until the reading turns three minutes old on the server's clock, so a tag goes out on time; 0 once it is.
 * @param answer the answer, with when it arrived
 * @param nowMs this browser's clock now
 */
export function factoryStaleIn(answer: FactoryAnswer, nowMs: number): number {
  const { serverNow } = factoryClock(answer, nowMs);
  const at = answer.view.reading_at;
  return at === null ? 0 : Math.max(0, Date.parse(at) + QUIET_MS - serverNow);
}

/** The lanes building this site at work that the page lists no title for: the count less the listed lanes running. */
export function unlistedAtWork(view: FactoryView): number {
  return Math.max(0, (view.theyard_running ?? 0) - view.running.length);
}

/** The history's three windows, as the address and the API name them. */
export const FACTORY_WINDOWS = ['7d', '30d', 'all'] as const;
export type FactoryWindow = (typeof FACTORY_WINDOWS)[number];

/**
 * The page's own parts of an address: which tab, which window, which lane, and the release or stopped run a page of
 * its own draws (ADR: The factory page leads with the gates).
 */
export type FactoryPlace = {
  tab: 'live' | 'history' | 'gates';
  window: FactoryWindow;
  lane: string | null;
  release: string | null;
  run: string | null;
};

/** The three tabs, each a link to its own address, the one shown marked. */
export function factoryTabs(
  current: FactoryPlace['tab']
): { label: string; query: string; current: boolean }[] {
  return [
    { label: 'Live', query: '', current: current === 'live' },
    { label: 'History', query: 'tab=history', current: current === 'history' },
    { label: 'Gates', query: 'tab=gates', current: current === 'gates' },
  ];
}

/** The address parts the factory keeps, in the order it writes them (firstAddress.ts keeps only these). */
export const FACTORY_PARTS = ['tab', 'window', 'lane', 'release', 'run'] as const;

/** A lane key, or a version number standing in for one: letters, digits and dots, nothing else. */
const LANE_KEY = /^[0-9a-z.]{1,40}$/;

/** A release: four numbers. */
const RELEASE = /^\d{1,4}\.\d{1,4}\.\d{1,4}\.\d{1,5}$/;

/** A gate run's id: digits only. */
const RUN = /^\d{1,20}$/;

/**
 * The factory's place from the page's own part of the address.
 * @param query the page query (tab=history&window=30d), with or without its "?"
 */
export function placeOf(query: string): FactoryPlace {
  const params = new URLSearchParams(query.replace(/^\?/, ''));
  const window = params.get('window');
  const lane = params.get('lane');
  const release = params.get('release');
  const run = params.get('run');
  const tab = params.get('tab');
  return {
    tab: tab === 'history' || tab === 'gates' ? tab : 'live',
    window: (FACTORY_WINDOWS as readonly string[]).includes(window ?? '')
      ? (window as FactoryWindow)
      : '7d',
    lane: lane !== null && LANE_KEY.test(lane) ? lane : null,
    release: release !== null && RELEASE.test(release) ? release : null,
    run: run !== null && RUN.test(run) ? run : null,
  };
}

/**
 * A place as the page's part of an address: the Live tab of 7 days is the bare ?view=factory.
 * @param place where the page is
 */
export function queryOf(place: FactoryPlace): string {
  const params = new URLSearchParams();
  if (place.lane !== null) {
    params.set('lane', place.lane);
    return params.toString();
  }
  if (place.release !== null) return `release=${place.release}`;
  if (place.run !== null) return `run=${place.run}`;
  if (place.tab === 'gates') return 'tab=gates';
  if (place.tab === 'history') params.set('tab', 'history');
  if (place.tab === 'history' && place.window !== '7d') params.set('window', place.window);
  return params.toString();
}

/**
 * The API's address for a place: the history's window, and the lane a lane page names. The In progress tag's read asks
 * for the busy part, the reading with no cards and no days, since every page makes it.
 */
export function factoryUrl(place: Pick<FactoryPlace, 'window' | 'lane'>, busy = false): string {
  const params = new URLSearchParams({ window: place.window });
  if (place.lane !== null) params.set('lane', place.lane);
  if (busy) params.set('part', 'busy');
  return `/api/factory?${params}`;
}

/** The answer when it has the shape the page draws from, else null: a page drawn from half an answer shows a NaN. */
export function factoryAnswerFrom(value: unknown): FactoryAnswer | null {
  if (typeof value !== 'object' || value === null) return null;
  const view = (value as { view?: unknown }).view as Partial<FactoryView> | undefined;
  if (
    typeof view !== 'object' ||
    view === null ||
    !Array.isArray(view.cards) ||
    !Array.isArray(view.running) ||
    !Array.isArray(view.days) ||
    typeof view.figures !== 'object'
  )
    return null;
  return value as FactoryAnswer;
}

/**
 * One read of the factory, in the background so the working lock never shows for it; null on anything but a 200.
 * @param place the window and the lane the page shows
 * @param signal cancels the read when the page closes
 * @param busy the In progress tag's read, with no cards and no days
 */
export async function readFactory(
  place: Pick<FactoryPlace, 'window' | 'lane'>,
  signal?: AbortSignal,
  busy = false
): Promise<FactoryAnswer | null> {
  try {
    const response = await counted(
      () => fetch(factoryUrl(place, busy), { signal, cache: 'no-store' }),
      {
        background: true,
      }
    );
    const answer = response.ok ? factoryAnswerFrom(await response.json()) : null;
    return answer === null ? null : { ...answer, received_ms: Date.now() };
  } catch {
    return null;
  }
}
