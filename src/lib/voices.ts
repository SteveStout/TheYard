/**
 * Does:      Names whose words stand beside each claim (ADR: The review route gives a reason before it asks, the
 *            addendum on named voices, and the one on the voices band): one list for the review route's band of six,
 *            each its own card and none attached to a question, the two at the head of home and the review route, the
 *            home page's four (no name in two places on one page), About's six, and the picker that finds a name's
 *            entry in the /api/recommendations answer, and the rest of an entry's words beside its pull for the head's
 *            two cards, which the stylesheet cuts to the room the side has.
 * Does not:  Hold anybody's words (the API answers them whole, and a test holds that no source file types them),
 *            read anything or draw anything.
 * Used by:   Voice.tsx, ReviewLeadQuote.tsx, ReviewVoices.tsx, ReviewVerdict.tsx, LandingHead.tsx, LandingVoices.tsx,
 *            voices.test.ts.
 */
import type { Recommendation } from './recommendations';

/** Who speaks where, by name, in the order each place draws them. */
export const VOICES = {
  /**
   * The review route's band: six, none of them the head's, so no voice is said twice; Drew Dell and Micah Johnson take
   * the places Henry Crans and Khushbu Shah left when they went up to the head (levelanchor1208).
   */
  band: [
    'Drew Dell',
    'Sarah Sebestyen',
    'Meagan Colley',
    'Sean Whitesell',
    'Micah Johnson',
    'Anthony Fortner',
  ],
  /**
   * The head of home and of the review route: the lead quote, Henry Crans, who names him the lead, then the one voice
   * under it (H4, profileaudit1127; levelanchor1208).
   */
  hero: ['Henry Crans', 'Khushbu Shah'],
  /** The home page's "What colleagues say": four more, none of them the head's, so no voice is said twice. */
  home: ['Cliff True', 'Sanders Crosby', 'Drew Dell', 'Anthony Fortner'],
  /** About's two runs of three, the six it has always drawn, whatever the review route's band holds. */
  about: [
    'Henry Crans',
    'Sarah Sebestyen',
    'Meagan Colley',
    'Sean Whitesell',
    'Khushbu Shah',
    'Anthony Fortner',
  ],
} as const;

/** A place a voice is drawn. */
export type VoicePlace = keyof typeof VOICES;

/** "Read it in full", the voice's last words, at the right of its signature. */
export const READ_IN_FULL = 'Read it in full';

/** A name's entry in the answer, or null before the answer or when the answer does not hold the name. */
export function voiceOf(
  entries: readonly Recommendation[] | null,
  name: string
): Recommendation | null {
  return entries?.find((entry) => entry.name === name) ?? null;
}

/**
 * The rest of a recommendation beside its pull (ADR: Square on a desk, the addendum on the side's spare height): the
 * paragraphs joined by one space with the pull taken off, only when the pull opens or ends that text, so the rest is one
 * unbroken run of the writer's own words. A pull in the middle, a pull not found or nothing left over gives null. The
 * words are never reworded or shortened here; only the space that joined them to the pull goes.
 */
export function restOf(entry: Recommendation): string | null {
  const whole = entry.paragraphs.join(' ');
  const at = whole.indexOf(entry.pull);
  let rest = '';
  if (at === 0) rest = whole.slice(entry.pull.length);
  else if (at > 0 && at + entry.pull.length === whole.length) rest = whole.slice(0, at);
  rest = rest.trim();
  return rest.length > 0 ? rest : null;
}
