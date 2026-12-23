/**
 * Does:      Gives the Keep going row the number of recommendations on a page that does not already read them (the blog
 *            list and a post; ADR: One layout on every page, decision 6): one background read of /api/recommendations a
 *            page load, however many rows ask, null until it answers and on a failure, which is asked again next time.
 * Does not:  Read anything when the page already holds the answer (the page hands its count in), or draw anything.
 * Used by:   KeepGoing.tsx.
 */
import { useEffect, useState } from 'react';
import { RECOMMENDATIONS_URL, recommendationsFrom } from '../lib/recommendations';
import { request } from '../lib/request';

let shared: Promise<number | null> | null = null;

/** The one read a page load makes; a failed read is asked again next time. */
function countOnce(): Promise<number | null> {
  shared ??= request(RECOMMENDATIONS_URL, undefined, { background: true })
    .then((response) => (response.ok ? (response.json() as Promise<unknown>) : null))
    .then((answer) => recommendationsFrom(answer)?.length ?? null)
    .catch(() => null)
    .then((count) => {
      if (count === null) shared = null;
      return count;
    });
  return shared;
}

/**
 * The count the page holds when it hands one in (a number or null while its own read is out), or else the one shared
 * background read's answer.
 * @param held the page's own count, or undefined on a page that does not read the recommendations
 */
export function useRecommendationCount(held: number | null | undefined): number | null {
  const [read, setRead] = useState<number | null>(null);
  const reads = held === undefined;
  useEffect(() => {
    if (!reads) return;
    let live = true;
    void countOnce().then((count) => {
      if (live) setRead(count);
    });
    return () => {
      live = false;
    };
  }, [reads]);
  return reads ? read : held;
}
