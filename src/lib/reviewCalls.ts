/**
 * Does:      Holds the review route's Five calls card, the last card inside "03 The work" (ADR-142, the addendum "the
 *            calls behind the work"): its eyebrow, title, line, the door to every decision record with the record count
 *            the build carries, and the five calls, each its key, name, line and one door to its proof, word for word
 *            from the judgment1218 picture. Every address is made from the post's slug or the document's key, never typed.
 * Does not:  Read anything or draw anything; no React in here.
 * Used by:   CallsCard.tsx, reviewCalls.test.ts.
 */
import { docSlug } from '../library/addresses';
import type { DocKey } from '../library/documents';
import { postLink } from './blog';
import { BUILD_COUNTS } from './strengths';

/** The card's own anchor, /?view=review#calls lands on it. */
export const CALLS_ID = 'calls';

/** The title's id, which the card is labelled by. */
export const CALLS_TITLE_ID = 'calls-title';

/** The card's head and line. */
export const CALLS = {
  eyebrow: 'The calls behind the work',
  title: 'Five calls, each one click from its proof',
  lede: 'What shipped is above. These are five decisions behind it: two at Conway and three on this site.',
} as const;

/** The five calls' keys, in the card's order: the two employer calls first. */
export type CallKey = 'keyvault' | 'onedatabase' | 'aicatch' | 'bluegreen' | 'ownmiss';

/** Where a call's door goes: a post opened in the blog, or a document opened in its window. */
export type CallProof = { kind: 'post'; slug: string } | { kind: 'doc'; key: DocKey };

/** One call: its key, its name, its line, the words on its door and what the door opens. */
export type Call = {
  key: CallKey;
  name: string;
  line: string;
  door: string;
  proof: CallProof;
};

/** The door to every decision record, the records index. */
export const ALL_RECORDS: DocKey = 'adrRecords';

/** The five, in the picture's order. */
export const CALL_LIST: readonly Call[] = [
  {
    key: 'keyvault',
    name: 'Wrote the fix down before the outage',
    line: 'At Conway, I traced a Thanksgiving failure to a Key Vault security change and sent the team the fix. When it reached production, it took 30 minutes.',
    door: 'Read the post',
    proof: { kind: 'post', slug: 'the-thanksgiving-outage-that-took-30-minutes-to-fix' },
  },
  {
    key: 'onedatabase',
    name: 'Kept one database for every client',
    line: 'At Conway, every new white-label client could have needed its own database. I kept one, the isolation built into the data, and no cross-client issues.',
    door: 'Read the post',
    proof: { kind: 'post', slug: 'every-new-client-could-have-needed-its-own-database-none-did' },
  },
  {
    key: 'aicatch',
    name: 'Caught what the AI missed',
    line: "On this site, the AI's first design held 100,000 vehicles in memory. I moved the work into the database, and memory fell from 82 per cent to 68.",
    door: 'Read the decision record',
    proof: { kind: 'doc', key: 'adrTheStoreDoesTheWork' },
  },
  {
    key: 'bluegreen',
    name: 'Priced blue-green, then held it',
    line: 'On this site, blue-green priced out at $13 to $56 a month. I measured the deploys first, shipped the $0 fix, and wrote down what would bring it back.',
    door: 'Read the decision record',
    proof: { kind: 'doc', key: 'adrBlueGreenMeasuredAndHeld' },
  },
  {
    key: 'ownmiss',
    name: 'Wrote up my own miss',
    line: 'On this site, a file share cost $49.29 in four days and no dashboard went red. I published what happened and put an alarm on the meter.',
    door: 'Read the incident',
    proof: { kind: 'doc', key: 'inc001' },
  },
];

/** A document's address on this site, the one its window opens at. */
export function docAddress(key: DocKey): string {
  return `/?doc=${docSlug(key)}`;
}

/** The address a call's door carries, so a modified click opens the same proof in a new tab. */
export function callHref(proof: CallProof): string {
  return proof.kind === 'post' ? postLink(proof.slug) : docAddress(proof.key);
}

/** "All 159 decision records": the count Strengths 03 prints on the same page, from the same build value. */
export function allRecordsLabel(records: number = BUILD_COUNTS.records): string {
  return `All ${records} decision records`;
}
