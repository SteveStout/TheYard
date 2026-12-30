/**
 * Does:      Says whether a lane building this site is at work now, for the In progress tag beside every link to the
 *            software factory (ADR: The software factory is a page of its own, the addendum on the tag): one read of
 *            /api/factory shared by every tag and the home strip, at most once a minute while the tab is in view, of
 *            the busy part alone (the count, the clock and the strip's words, never the history's cards and days, so
 *            every page's first screen stays small), and any answer the factory page reads for itself counts as that
 *            read. A failed read shows no tag.
 * Does not:  Draw the tag (FactoryBusy does), decide what counts (the server counts the lanes building this site;
 *            factoryBusy in src/lib/factory.ts judges the reading's age on the server's clock), or read while hidden.
 * Used by:   FactoryStrip, RailPinnedRows, useFactory.
 */
import { useEffect, useSyncExternalStore } from 'react';
import {
  factoryAnswerFrom,
  factoryBusy,
  factoryStaleIn,
  readFactory,
  type FactoryAnswer,
} from '../lib/factory';
import { useFirstLoad } from './useFirstLoad';

/** How often the tags ask, at most. */
export const BUSY_READ_MS = 60_000;

/** What every tag draws from: the newest answer, and whether the tag shows. */
export type FactoryBusyState = { answer: FactoryAnswer | null; busy: boolean };

const NONE: FactoryBusyState = { answer: null, busy: false };
const listeners = new Set<() => void>();
let state: FactoryBusyState = NONE;
let held: FactoryAnswer | null = null;
let failed = false;
let reading = false;
let timer: ReturnType<typeof setTimeout> | null = null;
let staleTimer: ReturnType<typeof setTimeout> | null = null;

/** Hands every tag the newest state, and takes the tag down the moment the reading turns three minutes old. */
function publish() {
  const now = Date.now();
  state = { answer: held, busy: !failed && factoryBusy(held, now) };
  if (staleTimer !== null) clearTimeout(staleTimer);
  staleTimer =
    state.busy && held !== null ? setTimeout(publish, factoryStaleIn(held, now) + 50) : null;
  listeners.forEach((listener) => listener());
}

/** An answer read elsewhere (the factory page's own read, or the one the page was drawn with) stands as the tags' read. */
export function shareFactoryAnswer(answer: FactoryAnswer) {
  if (held !== null && (held.received_ms ?? 0) > (answer.received_ms ?? 0)) return;
  held = answer;
  failed = false;
  publish();
}

/**
 * A read the factory page makes for itself: while it is out the tags make none of their own, and what it answers is
 * theirs too. A failed one takes the tag down.
 * @param read the page's read of /api/factory
 */
export async function shareFactoryRead(
  read: Promise<FactoryAnswer | null>
): Promise<FactoryAnswer | null> {
  reading = true;
  const answer = await read;
  reading = false;
  if (answer !== null) shareFactoryAnswer(answer);
  else {
    failed = true;
    publish();
  }
  return answer;
}

async function tick() {
  timer = null;
  if (listeners.size === 0) return;
  const old = held === null || Date.now() - (held.received_ms ?? 0) >= BUSY_READ_MS;
  if (old && !reading && document.visibilityState === 'visible') {
    reading = true;
    const answer = await readFactory({ window: '7d', lane: null }, undefined, true);
    reading = false;
    if (answer === null) failed = true;
    else {
      held = answer;
      failed = false;
    }
  }
  publish();
  if (listeners.size > 0 && timer === null) timer = setTimeout(() => void tick(), BUSY_READ_MS);
}

/** Back in view: asks after every other listener has run, so a read the factory page makes as it comes back is shared. */
function onVisible() {
  if (document.visibilityState === 'visible' && timer !== null) {
    clearTimeout(timer);
    timer = setTimeout(() => void tick(), 0);
  }
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  if (listeners.size === 1) {
    document.addEventListener('visibilitychange', onVisible);
    // After the effects of this draw, so a factory page that reads as it opens makes the only read.
    queueMicrotask(() => {
      if (timer === null && !reading) void tick();
    });
  }
  return () => {
    listeners.delete(listener);
    if (listeners.size === 0) {
      document.removeEventListener('visibilitychange', onVisible);
      if (timer !== null) clearTimeout(timer);
      if (staleTimer !== null) clearTimeout(staleTimer);
      timer = staleTimer = null;
    }
  };
}

/**
 * The newest factory answer and whether the In progress tag shows. The server's draw and the first draw in the
 * browser show no tag, so the page the service drew is the page React takes over; the tag arrives after, in space
 * kept for it. The answer the page was drawn with stands in for the first read.
 */
export function useFactoryBusy(): FactoryBusyState {
  const drawn = factoryAnswerFrom(useFirstLoad()?.factory);
  useEffect(() => {
    if (drawn !== null && held === null) shareFactoryAnswer({ ...drawn, received_ms: Date.now() });
  }, [drawn]);
  const now = useSyncExternalStore(
    subscribe,
    () => state,
    () => NONE
  );
  return now.answer === null && drawn !== null ? { answer: drawn, busy: false } : now;
}
