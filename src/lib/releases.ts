/**
 * Does:      Reads the factory's releases (ADR: The factory page leads with the gates): the address of one read of
 *            /api/factory/releases, the answer when it has the shape the page draws from, and the read itself, in the
 *            background so the working lock never shows for it.
 * Does not:  Keep an answer (useReleases.ts keeps each for the visit) or word anything.
 * Used by:   useReleases.ts, gateStations.test.ts.
 */
import type { ReleasesAnswer, ReleasesQuery } from './gates';
import { counted } from './working';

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
