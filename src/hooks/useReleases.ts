/**
 * Does:      Reads the factory's releases once a visit (ADR: The factory page leads with the gates): each address of
 *            /api/factory/releases is asked for once and kept for the rest of the visit, so moving between the tabs
 *            and back never reads it again, and the page's 30 second poll never touches it.
 * Does not:  Word or judge anything (src/lib/gateStations.ts does), or read again while an answer is kept.
 * Used by:   GateLine.
 */
import { useEffect, useState } from 'react';
import type { ReleasesAnswer, ReleasesQuery } from '../lib/gates';
import { readReleases, releasesUrl } from '../lib/releases';

/** Every answer this visit has read, by its address. */
const kept = new Map<string, ReleasesAnswer>();

/** Reads in flight, by address, so two parts of the page asking at once make one read. */
const reading = new Map<string, Promise<ReleasesAnswer | null>>();

/** One read of an address for the visit: the kept answer, the read in flight, or a new read. */
export function releasesOnce(query: ReleasesQuery = {}): Promise<ReleasesAnswer | null> {
  const url = releasesUrl(query);
  const answer = kept.get(url);
  if (answer) return Promise.resolve(answer);
  const out = reading.get(url);
  if (out) return out;
  const read = readReleases(query).then((got) => {
    reading.delete(url);
    if (got !== null) kept.set(url, got);
    return got;
  });
  reading.set(url, read);
  return read;
}

/**
 * The releases answer for a query, or null until it arrives (or when the read failed).
 * @param query what to ask for; the newest page of cards when empty
 */
export function useReleases(query: ReleasesQuery = {}): ReleasesAnswer | null {
  const url = releasesUrl(query);
  const asked = JSON.stringify(query);
  const [held, setHeld] = useState<{ url: string; answer: ReleasesAnswer } | null>(() => {
    const answer = kept.get(url);
    return answer ? { url, answer } : null;
  });
  useEffect(() => {
    let alive = true;
    void releasesOnce(JSON.parse(asked) as ReleasesQuery).then((answer) => {
      if (alive && answer !== null) setHeld({ url: releasesUrl(JSON.parse(asked)), answer });
    });
    return () => {
      alive = false;
    };
  }, [asked]);
  return held !== null && held.url === url ? held.answer : null;
}
