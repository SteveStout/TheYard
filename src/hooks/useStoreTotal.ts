/**
 * Does:      Reads how many vehicles the store holds for the home page's what-this-is block, from the one live lot answer
 *            the review route reads (GET /api/review/lot, kept fifteen seconds and shared by every visitor), once in the
 *            background; a page the server drew with a lot starts from it.
 * Does not:  Keep the lot for the review route's tiles
 *            (useReviewPath.ts does).
 * Used by:   LandingHead.tsx.
 */
import { useEffect, useState } from 'react';
import { useFirstLoad } from './useFirstLoad';
import { request } from '../lib/request';
import { figures } from '../lib/landingProof';
import { LOT_URL, lotFrom } from '../lib/reviewPath';
import { countWords } from '../lib/whatThisIs';

/** A lot's store size in words, or "" for none and for an empty store, which no line prints. */
const words = (answer: unknown) => countWords(lotFrom(answer)?.total ?? null, figures);

/** The store's size in words, "100,000", or "" until the answer lands or when it fails. */
export function useStoreTotal(): string {
  const first = useFirstLoad();
  const [total, setTotal] = useState(() => words(first?.lot ?? null));
  useEffect(() => {
    let live = true;
    request(LOT_URL, undefined, { background: true })
      .then((response) => (response.ok ? (response.json() as Promise<unknown>) : null))
      .catch(() => null)
      .then((answer) => {
        const next = words(answer);
        if (live && next !== '') setTotal(next);
      });
    return () => {
      live = false;
    };
  }, []);
  return total;
}
