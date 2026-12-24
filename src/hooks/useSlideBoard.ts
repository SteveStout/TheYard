/**
 * Does:      Gives the blog's Every post grid its one board of moving slides: whether the slides move on this visit
 *            (never with reduced motion or data saver, and not before the page knows), the board once a card has
 *            first been seen (the deck's code is loaded then, so the first screen never waits for it), the button's
 *            words, and its press, which the visit keeps in sessionStorage. A hidden tab holds every card.
 * Does not:  Watch a card or draw a step (BlogSlideCard does) or hold the rules of a deck (slideDeck.ts does).
 * Used by:   BlogEveryPost.tsx.
 */
import { useCallback, useEffect, useState, useSyncExternalStore } from 'react';
import { SLIDES_KEY, slidesMove, slidesPaused } from '../lib/blogGrid';
import type { BoardLabel, SlideBoard } from '../lib/slideDeck';

/** What the grid and its cards are handed. */
export type SlideGrid = {
  /** Whether the slides move on this visit: false until the page knows, and for reduced motion or data saver. */
  moves: boolean;
  /** The board the cards put themselves on; null until a card has been seen. */
  board: SlideBoard | null;
  /** A card calls it when it is first seen, which loads the deck's code. */
  wake: () => void;
  /** What the one button says. */
  label: BoardLabel;
  /** The button was pressed. */
  press: () => void;
};

function kept(): boolean {
  try {
    return slidesPaused(sessionStorage.getItem(SLIDES_KEY));
  } catch {
    return false;
  }
}

function keep(paused: boolean): void {
  try {
    sessionStorage.setItem(SLIDES_KEY, paused ? 'paused' : 'playing');
  } catch {
    // A browser that keeps nothing still pauses for as long as the page is open.
  }
}

const words = (paused: boolean): BoardLabel => ({
  words: paused ? 'Play slides' : 'Pause slides',
  pressed: paused,
});

const REDUCED = '(prefers-reduced-motion: reduce)';

/** Whether this browser lets the slides move: not with reduced motion, and not with data saver on. */
function moving(): boolean {
  const reduced = window.matchMedia?.(REDUCED).matches ?? true;
  const connection = (navigator as Navigator & { connection?: { saveData?: boolean } }).connection;
  return slidesMove(reduced, connection?.saveData === true);
}

/** A change to the reduced-motion setting is read again; data saver is read once a visit. */
function onMotionChange(changed: () => void): () => void {
  const query = window.matchMedia?.(REDUCED);
  query?.addEventListener?.('change', changed);
  return () => query?.removeEventListener?.('change', changed);
}

/** What the visit kept is only read before the first press, so there is nothing to subscribe to. */
const noChange = () => () => {};
const before = () => false;

export function useSlideBoard(): SlideGrid {
  const moves = useSyncExternalStore(onMotionChange, moving, before);
  const keptPause = useSyncExternalStore(noChange, kept, before);
  const [woken, setWoken] = useState(false);
  const [board, setBoard] = useState<SlideBoard | null>(null);
  // Null until the board or a press says otherwise: then the words follow what the visit kept.
  const [told, setLabel] = useState<BoardLabel | null>(null);
  const label = told ?? words(keptPause);

  useEffect(() => {
    if (!moves || !woken) return;
    let live = true;
    let made: SlideBoard | null = null;
    let stop = () => {};
    const onShown = () => made?.hide(document.hidden);
    document.addEventListener('visibilitychange', onShown);
    void import('../lib/slideDeck').then(({ SlideBoard }) => {
      if (!live) return;
      made = new SlideBoard({ now: () => performance.now(), paused: kept(), onLabel: setLabel });
      made.hide(document.hidden);
      stop = made.start();
      setLabel(made.label());
      setBoard(made);
    });
    return () => {
      live = false;
      stop();
      document.removeEventListener('visibilitychange', onShown);
      setBoard(null);
    };
  }, [moves, woken]);

  const wake = useCallback(() => setWoken(true), []);
  const press = useCallback(() => {
    // Before the deck's code is here no card has played, so the press only pauses or plays on.
    const paused = board ? board.press() : !label.pressed;
    keep(paused);
    setLabel(board ? board.label() : words(paused));
  }, [board, label.pressed]);

  return { moves, board, wake, label, press };
}
