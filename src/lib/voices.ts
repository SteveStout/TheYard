/**
 * Does:      Names whose words stand beside each claim (ADR: The review route gives a reason before it asks, the
 *            addendum on named voices, and the one on the voices band): one list for the review route's band of six,
 *            each its own card and none attached to a question, the home page head's two and the home page's four
 *            (no name in both), and the picker that finds a name's entry in the /api/recommendations answer.
 * Does not:  Hold anybody's words (the API answers them whole, and a test holds that no source file types them),
 *            read anything or draw anything.
 * Used by:   Voice.tsx, ReviewVoices.tsx, LandingHead.tsx, LandingVoices.tsx, voices.test.ts.
 */
import type { Recommendation } from './recommendations';

/** Who speaks where, by name, in the order each place draws them. */
export const VOICES = {
  /** The review route's band: the three that stood under the questions, in their order, then the pair, then the close's. */
  band: [
    'Henry Crans',
    'Sarah Sebestyen',
    'Meagan Colley',
    'Sean Whitesell',
    'Khushbu Shah',
    'Anthony Fortner',
  ],
  /** The home page's head: the lead quote, then the one voice under it (H4, profileaudit1127). */
  hero: ['Khushbu Shah', 'Micah Johnson'],
  /** The home page's "What colleagues say": four more, none of them the head's, so no voice is said twice. */
  home: ['Cliff True', 'Sanders Crosby', 'Drew Dell', 'Anthony Fortner'],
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
