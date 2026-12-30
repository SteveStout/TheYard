/**
 * Does:      Reads the software factory every 30 seconds while its page is open and the tab is in view, from the answer
 *            the rendering service drew the page with when it has one, so the first paint holds figures and never an
 *            empty card (ADR: The software factory is a page of its own).
 * Does not:  Word or filter anything (src/lib/factoryWords.ts and factoryFilter.ts do), or read while the tab is hidden.
 *            Each answer it reads, and the one it was drawn with, also stands as the In progress tags' read
 *            (useFactoryBusy.ts), and each carries when it arrived, so the page judges its age on the server's clock.
 * Used by:   FactoryPage.
 */
import { useEffect, useState } from 'react';
import {
  factoryAnswerFrom,
  readFactory,
  type FactoryAnswer,
  type FactoryPlace,
} from '../lib/factory';
import { shareFactoryRead } from './useFactoryBusy';
import { useFirstLoad } from './useFirstLoad';

/** How often an open page asks again. */
export const FACTORY_POLL_MS = 30_000;

/**
 * The factory's answer for a window and a lane, or null until the first read answers.
 * @param place the window and the lane the page shows
 * @param poll whether to keep asking (the page does; the home strip reads once)
 */
export function useFactory(
  place: Pick<FactoryPlace, 'window' | 'lane'>,
  poll = true
): FactoryAnswer | null {
  const drawn = factoryAnswerFrom(useFirstLoad()?.factory);
  const key = `${place.window}|${place.lane ?? ''}`;
  const [held, setHeld] = useState<{ key: string; answer: FactoryAnswer } | null>(() =>
    drawn ? { key, answer: { ...drawn, received_ms: Date.now() } } : null
  );
  useEffect(() => {
    let alive = true;
    let timer: ReturnType<typeof setTimeout> | null = null;
    let busy = false;
    const controller = new AbortController();
    const [window, lane] = key.split('|');
    const tick = async () => {
      timer = null;
      if (!alive || busy || document.visibilityState !== 'visible') return;
      busy = true;
      const answer = await shareFactoryRead(
        readFactory(
          { window: window as FactoryPlace['window'], lane: lane === '' ? null : lane },
          controller.signal
        )
      );
      busy = false;
      if (!alive) return;
      if (answer !== null) setHeld({ key, answer });
      if (poll) timer = setTimeout(() => void tick(), FACTORY_POLL_MS);
    };
    const onVisible = () => {
      if (poll && document.visibilityState === 'visible' && timer === null) void tick();
    };
    void tick();
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      alive = false;
      controller.abort();
      if (timer !== null) clearTimeout(timer);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [key, poll]);
  // A held answer for another window stands in until the new one arrives, so a tab change never blanks; a lane's page
  // waits for its own, so it never says a lane is not listed while the read for it is out.
  if (held === null) return null;
  const stillGood = held.key === key || (place.lane === null && held.key.endsWith('|'));
  return stillGood ? held.answer : null;
}
