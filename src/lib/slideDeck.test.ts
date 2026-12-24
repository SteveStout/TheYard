import { describe, expect, it } from 'vitest';
import { DECK, SlideBoard, type DeckHandle } from './slideDeck';

/** A board on a hand-moved clock, and a card on it that records every slide it was asked to show. */
function setUp(paused = false) {
  let time = 0;
  const board = new SlideBoard({ now: () => time, paused });
  const at = (ms: number) => {
    time = ms;
    board.tick();
  };
  const card = (order: number, count: number, settles = true) => {
    const shown: number[] = [];
    let rests = 0;
    const handle: DeckHandle = board.add({
      order,
      count,
      show: (slide) => {
        shown.push(slide);
        if (settles) handle.settled();
      },
      rest: () => rests++,
    });
    return { handle, shown, rests: () => rests };
  };
  /** Moves the clock a step at a time, a fifth of a slide each, as the page's ticker does. */
  const run = (from: number, to: number) => {
    for (let t = from; t <= to; t += DECK.ms / 20) at(t);
  };
  return { board, at, card, run };
}

describe('the moving slides on the blog grid', () => {
  it('shows each slide 4 seconds and plays a deck three times', () => {
    expect(DECK).toEqual({ ms: 4000, runs: 3 });
  });

  it('plays a card in view through its deck three times, then rests on the cover', () => {
    const { card, run } = setUp();
    const deck = card(0, 3);
    deck.handle.see(true, false);
    run(0, 3 * 3 * DECK.ms + DECK.ms * 10);
    expect(deck.shown).toEqual([1, 2, 0, 1, 2, 0, 1, 2, 0]);
    expect(deck.handle.rested()).toBe(true);
  });

  it('takes its first step a slide after it is seen, the columns a third of a slide apart', () => {
    const { card, at } = setUp();
    const cards = [card(0, 4), card(1, 4), card(2, 4), card(3, 4)];
    for (const each of cards) each.handle.see(true, false);
    at(DECK.ms - 1);
    expect(cards.map((each) => each.shown.length)).toEqual([0, 0, 0, 0]);
    at(DECK.ms);
    expect(cards.map((each) => each.shown.length)).toEqual([1, 0, 0, 1]);
    at(DECK.ms + DECK.ms / 3);
    expect(cards.map((each) => each.shown.length)).toEqual([1, 1, 0, 1]);
    at(DECK.ms + (2 * DECK.ms) / 3);
    expect(cards.map((each) => each.shown.length)).toEqual([1, 1, 1, 1]);
  });

  it('never moves a card that is not a quarter in view', () => {
    const { card, run } = setUp();
    const deck = card(0, 3);
    run(0, DECK.ms * 5);
    expect(deck.shown).toEqual([]);
  });

  it('holds a card under the pointer or the keyboard, and waits a third of a slide after it is let go', () => {
    const { card, at, run } = setUp();
    const deck = card(0, 3);
    deck.handle.see(true, false);
    deck.handle.hold(true);
    run(0, DECK.ms * 3);
    expect(deck.shown).toEqual([]);
    deck.handle.hold(false);
    at(DECK.ms * 3 + DECK.ms / 3 - 1);
    expect(deck.shown).toEqual([]);
    at(DECK.ms * 3 + DECK.ms / 3);
    expect(deck.shown).toEqual([1]);
  });

  it('holds every card while the tab is hidden', () => {
    const { board, card, run } = setUp();
    const decks = [card(0, 3), card(1, 3)];
    for (const each of decks) each.handle.see(true, false);
    board.hide(true);
    run(0, DECK.ms * 4);
    expect(decks.flatMap((each) => each.shown)).toEqual([]);
    board.hide(false);
    run(DECK.ms * 4, DECK.ms * 6);
    expect(decks.every((each) => each.shown.length > 0)).toBe(true);
  });

  it('starts again from the cover after a card leaves the window entirely and comes back', () => {
    const { card, run } = setUp();
    const deck = card(0, 2);
    deck.handle.see(true, false);
    run(0, DECK.ms * 20);
    expect(deck.handle.rested()).toBe(true);
    deck.handle.see(false, true);
    expect(deck.rests()).toBe(1);
    expect(deck.handle.rested()).toBe(false);
    deck.handle.see(true, false);
    deck.shown.length = 0;
    run(DECK.ms * 20, DECK.ms * 40);
    expect(deck.shown).toEqual([1, 0, 1, 0, 1, 0]);
  });

  it('keeps its place when it is under a quarter in view but not gone', () => {
    const { card, run } = setUp();
    const deck = card(0, 3);
    deck.handle.see(true, false);
    run(0, DECK.ms);
    deck.handle.see(false, false);
    run(DECK.ms, DECK.ms * 4);
    expect(deck.shown).toEqual([1]);
    expect(deck.rests()).toBe(0);
  });

  it('never asks a card for its next slide before the last one is drawn', () => {
    const { card, run } = setUp();
    const deck = card(0, 3, false);
    deck.handle.see(true, false);
    run(0, DECK.ms * 4);
    expect(deck.shown).toEqual([1]);
    deck.handle.settled();
    run(DECK.ms * 4, DECK.ms * 5);
    expect(deck.shown).toEqual([1, 2]);
  });

  it('never moves a deck of one slide, which counts as resting', () => {
    const { card, run } = setUp();
    const deck = card(0, 1);
    deck.handle.see(true, false);
    run(0, DECK.ms * 4);
    expect(deck.shown).toEqual([]);
    expect(deck.handle.rested()).toBe(true);
  });

  it('reads Pause slides with no card in view, and Play slides once every card in view has rested', () => {
    const { board, card, run } = setUp();
    expect(board.label()).toEqual({ words: 'Pause slides', pressed: false });
    const first = card(0, 2);
    const second = card(1, 2);
    first.handle.see(true, false);
    expect(board.label().words).toBe('Pause slides');
    run(0, DECK.ms * 30);
    expect(board.label().words).toBe('Play slides');
    // A card that comes into view later and has not played yet makes it Pause slides again.
    second.handle.see(true, false);
    expect(board.label().words).toBe('Pause slides');
  });

  it('replays the rested cards in view when Play slides is pressed', () => {
    const { board, card, at, run } = setUp();
    const deck = card(0, 2);
    deck.handle.see(true, false);
    run(0, DECK.ms * 30);
    deck.shown.length = 0;
    expect(board.press()).toBe(false);
    expect(board.label()).toEqual({ words: 'Pause slides', pressed: false });
    at(DECK.ms * 30 + DECK.ms / 2);
    expect(deck.shown).toEqual([1]);
  });

  it('pauses every card when Pause slides is pressed, and plays on when pressed again', () => {
    const { board, card, run } = setUp();
    const deck = card(0, 3);
    deck.handle.see(true, false);
    expect(board.press()).toBe(true);
    expect(board.label()).toEqual({ words: 'Play slides', pressed: true });
    run(0, DECK.ms * 4);
    expect(deck.shown).toEqual([]);
    expect(board.press()).toBe(false);
    run(DECK.ms * 4, DECK.ms * 6);
    expect(deck.shown.length).toBeGreaterThan(0);
  });

  it('starts paused when the visit was paused before', () => {
    const { board, card, run } = setUp(true);
    const deck = card(0, 3);
    deck.handle.see(true, false);
    run(0, DECK.ms * 4);
    expect(deck.shown).toEqual([]);
    expect(board.label()).toEqual({ words: 'Play slides', pressed: true });
  });

  it('tells its watcher when the button’s words change, and only then', () => {
    let time = 0;
    const heard: string[] = [];
    const board = new SlideBoard({
      now: () => time,
      paused: false,
      onLabel: (label) => heard.push(label.words),
    });
    const handle: DeckHandle = board.add({
      order: 0,
      count: 2,
      show: () => handle.settled(),
      rest: () => {},
    });
    handle.see(true, false);
    for (time = 0; time <= DECK.ms * 30; time += 200) board.tick();
    expect(heard).toEqual(['Play slides']);
  });

  it('forgets a card that is dropped', () => {
    const { board, card } = setUp();
    const deck = card(0, 2);
    deck.handle.see(true, false);
    deck.handle.drop();
    expect(board.label().words).toBe('Pause slides');
  });
});
