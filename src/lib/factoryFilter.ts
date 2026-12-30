/**
 * Does:      The Live tab's one row of filters (ADR: The software factory is a page of its own): status, area, review,
 *            sort and a search on title and version, applied to the listed cards and the running lanes, newest first.
 * Does not:  Read the address (the filter is the visit's, not a link's) or decide what is listed (the server does).
 * Used by:   FactoryLive, FactoryFilters.
 */
import type { FactoryEntry, FactoryReview } from './factory';

/** Shipped is a listed version; Building and Stopped are the running lanes, which the band shows otherwise. */
export type FactoryStatus = 'any' | 'live' | 'building' | 'stopped';
export type FactorySort = 'new' | 'old' | 'tests' | 'fast';

export type FactoryFilter = {
  status: FactoryStatus;
  area: string;
  review: FactoryReview | 'any';
  sort: FactorySort;
  q: string;
};

export const NO_FACTORY_FILTER: FactoryFilter = {
  status: 'any',
  area: 'any',
  review: 'any',
  sort: 'new',
  q: '',
};

/** The choices each select offers, value then words, the first the one that filters nothing. */
export const STATUS_CHOICES: readonly (readonly [FactoryStatus, string])[] = [
  ['any', 'Any status'],
  ['live', 'Shipped'],
  ['building', 'Building'],
  ['stopped', 'Stopped by the gate'],
];
export const AREA_CHOICES: readonly (readonly [string, string])[] = [
  ['any', 'All areas'],
  ...['Search', 'Blog', 'Speed', 'Design', 'Docs', 'Tests', 'Admin', 'Other'].map(
    (area) => [area, area] as const
  ),
];
export const REVIEW_CHOICES: readonly (readonly [FactoryReview | 'any', string])[] = [
  ['any', 'Any review'],
  ['reviewed', 'CodeRabbit reviewed'],
  ['rate_limited', 'Rate limited'],
  ['not_reviewed', 'Not reviewed'],
];
export const SORT_CHOICES: readonly (readonly [FactorySort, string])[] = [
  ['new', 'Newest first'],
  ['old', 'Oldest first'],
  ['tests', 'Most tests'],
  ['fast', 'Fastest to live'],
];

/** When an entry happened: a version's landing, else the lane's start. */
const whenOf = (entry: FactoryEntry) =>
  Date.parse(entry.landed_at ?? entry.started_at ?? entry.finished_at ?? '') || 0;

/** Whether one entry passes the filter. */
function passes(entry: FactoryEntry, filter: FactoryFilter): boolean {
  const running = entry.state !== 'live' && entry.state !== 'ended';
  if (filter.status === 'any' || filter.status === 'live') {
    if (running) return false;
  } else if (filter.status === 'stopped') {
    if (entry.state !== 'stopped') return false;
  } else if (!running || entry.state === 'stopped') return false;
  if (filter.area !== 'any' && entry.area !== filter.area) return false;
  if (filter.review !== 'any' && (entry.review ?? 'not_reviewed') !== filter.review) return false;
  const q = filter.q.trim().toLowerCase();
  return q === '' || `${entry.title} ${entry.version ?? ''}`.toLowerCase().includes(q);
}

/**
 * The cards the filter keeps, in its order. Any status shows the listed versions alone: a lane still running is in
 * the band, and is a card here only when Building or Stopped is chosen.
 * @param cards the listed versions in the window
 * @param running the public lanes running now
 * @param filter the row's choices
 */
export function filterFactory(
  cards: readonly FactoryEntry[],
  running: readonly FactoryEntry[],
  filter: FactoryFilter
): FactoryEntry[] {
  const kept = [...running, ...cards].filter((entry) => passes(entry, filter));
  const order: Record<FactorySort, (a: FactoryEntry, b: FactoryEntry) => number> = {
    new: (a, b) => whenOf(b) - whenOf(a),
    old: (a, b) => whenOf(a) - whenOf(b),
    tests: (a, b) => (b.tests ?? 0) - (a.tests ?? 0) || whenOf(b) - whenOf(a),
    fast: (a, b) =>
      (a.live_seconds ?? Number.MAX_SAFE_INTEGER) - (b.live_seconds ?? Number.MAX_SAFE_INTEGER) ||
      whenOf(b) - whenOf(a),
  };
  return kept.sort(order[filter.sort]);
}
