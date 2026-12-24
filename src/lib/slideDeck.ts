/**
 * Does:      Runs the moving slides of the blog's Every post grid (ADR: The sales pages set the site's look, the motions):
 *            a card a quarter in view steps through its deck, 4 seconds a slide, three times, and rests on its cover;
 *            it starts again from the cover after it has left the window entirely and come back. The pointer or the
 *            keyboard on a card holds it, a hidden tab holds every card, and the one button pauses them all or, once
 *            every card in view has rested, plays those again. One ticker serves every card. Loaded only once the grid
 *            is first seen, so the first screen never waits for it.
 * Does not:  Watch the window (the card does, through useFirstSeen), draw a step (the card slides its two pictures),
 *            keep the pause for the visit (useSlideBoard does) or decide whether anything moves at all (blogGrid.ts
 *            does, for reduced motion and data saver).
 * Used by:   useSlideBoard.ts, slideDeck.test.ts.
 */

/** How long a slide shows, and how many times a deck is played through each time its card is seen. */
export const DECK = { ms: 4000, runs: 3 } as const;

/** How often the ticker looks at the cards: a fifth of a slide at most. */
const TICK_MS = 200;

/** What the one button says, and whether the reader has paused the slides. */
export type BoardLabel = { words: 'Pause slides' | 'Play slides'; pressed: boolean };

/** What a card hands the board: its place in the grid, its slide count, and how to show a slide or go back to the cover. */
export type DeckCard = {
  order: number;
  count: number;
  /** Starts the step to this slide (0 is the cover); the card calls settled() once it is drawn. */
  show: (slide: number) => void;
  /** Puts the cover back at once, with no step. */
  rest: () => void;
};

/** What the card tells the board. */
export type DeckHandle = {
  /** Whether a quarter of the card is in view, and whether none of it is. */
  see: (seen: boolean, gone: boolean) => void;
  /** Whether the pointer or the keyboard is on the card. */
  hold: (held: boolean) => void;
  /** The step the board asked for is drawn. */
  settled: () => void;
  /** Whether the card has played its three passes (a deck of one slide always has). */
  rested: () => boolean;
  /** The card is gone from the page. */
  drop: () => void;
};

type Deck = DeckCard & {
  at: number;
  moves: number;
  seen: boolean;
  held: boolean;
  busy: boolean;
  due: number;
};

const rested = (deck: Deck) => deck.count < 2 || deck.moves >= DECK.runs * deck.count;

/** Every card of one grid, and the one button over them. */
export class SlideBoard {
  private readonly decks = new Set<Deck>();
  private readonly now: () => number;
  private readonly onLabel: (label: BoardLabel) => void;
  private paused: boolean;
  private hidden = false;
  private said: BoardLabel;

  constructor(options: {
    now: () => number;
    paused: boolean;
    onLabel?: (label: BoardLabel) => void;
  }) {
    this.now = options.now;
    this.paused = options.paused;
    this.onLabel = options.onLabel ?? (() => {});
    this.said = this.label();
  }

  /** Puts a card on the board; the handle is how the card reports what happens to it. */
  add(card: DeckCard): DeckHandle {
    const deck: Deck = { ...card, at: 0, moves: 0, seen: false, held: false, busy: false, due: 0 };
    this.decks.add(deck);
    return {
      see: (seen, gone) => {
        if (seen && !deck.seen) deck.due = this.now() + DECK.ms + (deck.order % 3) * (DECK.ms / 3);
        deck.seen = seen;
        if (gone && (deck.at !== 0 || deck.moves !== 0 || deck.busy)) {
          deck.at = 0;
          deck.moves = 0;
          deck.busy = false;
          deck.rest();
        }
        this.tell();
      },
      hold: (held) => {
        deck.held = held;
      },
      settled: () => {
        deck.busy = false;
      },
      rested: () => rested(deck),
      drop: () => {
        this.decks.delete(deck);
        this.tell();
      },
    };
  }

  /** Steps every card whose slide is due, and pushes back the due time of every card that is held. */
  tick(): void {
    const now = this.now();
    for (const deck of this.decks) {
      if (!deck.seen || deck.held || this.paused || this.hidden || rested(deck)) {
        deck.due = Math.max(deck.due, now + DECK.ms / 3);
        continue;
      }
      if (deck.busy || now < deck.due) continue;
      deck.due = now + DECK.ms;
      deck.at = (deck.at + 1) % deck.count;
      deck.moves += 1;
      deck.busy = true;
      deck.show(deck.at);
    }
    this.tell();
  }

  /** The tab was hidden or shown again. */
  hide(hidden: boolean): void {
    this.hidden = hidden;
  }

  /**
   * The button was pressed: with every card in view rested it plays them again, else it pauses or plays on. Gives back
   * whether the slides are paused now, for the visit to keep.
   */
  press(): boolean {
    if (!this.paused && this.label().words === 'Play slides') {
      const now = this.now();
      for (const deck of this.decks)
        if (deck.seen && rested(deck)) {
          deck.moves = 0;
          deck.due = now + DECK.ms / 2;
        }
    } else this.paused = !this.paused;
    this.tell();
    return this.paused;
  }

  /** Play slides while paused, or while at least one card is in view and every card in view has rested; else Pause slides. */
  label(): BoardLabel {
    const shown = [...this.decks].filter((deck) => deck.seen);
    const idle = this.paused || (shown.length > 0 && shown.every(rested));
    return { words: idle ? 'Play slides' : 'Pause slides', pressed: this.paused };
  }

  /** Runs the ticker until the stop it hands back is called. */
  start(): () => void {
    const timer = setInterval(() => this.tick(), TICK_MS);
    return () => clearInterval(timer);
  }

  private tell(): void {
    const label = this.label();
    if (label.words === this.said.words && label.pressed === this.said.pressed) return;
    this.said = label;
    this.onLabel(label);
  }
}
