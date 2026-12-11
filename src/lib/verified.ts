/**
 * Does:      Holds every word of the Verified section both sales pages open with under their first screen (ADR-142, the
 *            addendum on Verified), word for word from the whole-page pictures: the title, his line under the seal, the
 *            seal's name for a screen reader, the list's name, the rows with their doors, and the way on. Reads the two
 *            switches from data/verified.json, and builds the rows for any pair of them, so a test holds all four states
 *            without touching the file. Who I am closes the rows, after the running system, with one door to About
 *            Steven that stays on the site (ADR: The site says what it is on its first screen). Picks the version the Running system row prints: the running API's once it has
 *            answered with a real one, else the build's own, so the number is there on the first draw.
 * Does not:  Draw anything (components/shared/Verified does), ask the API (useRunningBuild.ts does) or turn a switch on:
 *            the Checkr door waits for a profile address and the Code row for signed commits on main; no React in here.
 * Used by:   Verified.tsx, verified.test.ts.
 */
import file from '../../data/verified.json';
import { LINKS } from '../library/sections';
import { ABOUT_ADDRESS } from './aboutPage';
import { stopAddress } from './reviewPath';
import { LINKEDIN_ADDRESS } from './reviewVerdict';

/** The section's anchor, which a tagged address names (…#verified) and the page lands on. */
export const VERIFIED_ID = 'verified';

/** The words around the rows. */
export const VERIFIED = {
  title: 'Verified',
  claim: 'A real person, and the work is mine.',
  seal: 'Identity verified, see it on LinkedIn',
  photoAlt: 'Steven Stout',
  list: 'The proof',
  next: "That's who I am. Here's how I work.",
} as const;

/**
 * What LinkedIn's own panel says it checked, read off his profile before this section shipped: "Verified using
 * government ID". The other sentence is the one to use if the panel ever names no document.
 */
export const IDENTITY_SENTENCES = [
  'LinkedIn verified my government ID.',
  'LinkedIn verified my identity.',
] as const;

/** The sentence the Identity row says. */
export const IDENTITY_SENTENCE: (typeof IDENTITY_SENTENCES)[number] = IDENTITY_SENTENCES[0];

/** The two switches: an empty profile address means no Checkr door; false means no Code row. */
export type VerifiedSwitches = { checkrProfile: string; commitsSigned: boolean };

/** The switches as data/verified.json sets them. */
export const VERIFIED_SWITCHES: VerifiedSwitches = file;

/** One door under a row: its words, where it goes, and whether it leaves the site (a new tab and ↗) or stays (→). */
export type VerifiedDoor = {
  key: 'linkedin' | 'checkr' | 'commits' | 'gates' | 'about';
  label: string;
  href: string;
  outside: boolean;
};

/** One row of the proof: its key, its label, one bold heading, one sentence and its doors. */
export type VerifiedRow = {
  key: 'identity' | 'code' | 'running' | 'about';
  label: string;
  head: string;
  /** The sentence; for the Running system row, the part after the version's sentence. */
  line: string;
  /** The Running system row only: the version, printed bold inside "Version … is live.". */
  version?: string;
  doors: VerifiedDoor[];
};

/** The words either side of the version in the Running system row's first sentence. */
export const RUNNING_FACT = ['Version ', ' is live.'] as const;

/** What the running API says about itself, as far as this section reads it; null until it answers. */
export type RunningVersion = { version: string } | null;

/** A version as the footer and the changelog write it, four numbers. */
const REAL_VERSION = /^\d+\.\d+\.\d+\.\d+$/;

/**
 * The version the Running system row prints: the API's when it has answered with a real one (a roll in progress shows
 * the new one), else the build's own, read from the changelog's top line at build time. Never empty in a built page.
 */
export function liveVersion(running: RunningVersion, built: string): string {
  return running !== null && REAL_VERSION.test(running.version) ? running.version : built;
}

/** The last row: who he is, after the proof, with the one door to his About page. */
const ABOUT: VerifiedRow = {
  key: 'about',
  label: 'Who I am',
  head: 'Staff .NET engineer, twelve years, seven of them remote.',
  line: 'St. Louis area, Central time. Outside work I build in my garage woodshop and read a lot of Roman history. Katie and I have two rabbits and too many house plants.',
  doors: [{ key: 'about', label: 'About Steven', href: ABOUT_ADDRESS, outside: false }],
};

/**
 * The rows, top to bottom, for any pair of switches: Identity, then Code when commits are signed, then Running system,
 * then Who I am.
 */
export function verifiedRows(
  switches: VerifiedSwitches,
  sentence: string,
  version: string
): VerifiedRow[] {
  const checkr = switches.checkrProfile !== '';
  const identity: VerifiedRow = {
    key: 'identity',
    label: 'Identity',
    head: checkr ? 'Checked by two companies, not by me.' : 'Checked by LinkedIn, not by me.',
    line: checkr ? `${sentence} Checkr matched my photo to my ID.` : sentence,
    doors: [
      { key: 'linkedin', label: 'LinkedIn profile', href: LINKEDIN_ADDRESS, outside: true },
      ...(checkr
        ? [
            {
              key: 'checkr' as const,
              label: 'Checkr profile',
              href: switches.checkrProfile,
              outside: true,
            },
          ]
        : []),
    ],
  };
  const code: VerifiedRow = {
    key: 'code',
    label: 'Code',
    head: 'Every new commit is signed with my key.',
    line: 'GitHub marks each new commit to TheYard as Verified, so the work ties back to one account.',
    doors: [
      {
        key: 'commits',
        label: 'See the commits on GitHub',
        href: LINKS.commits.href,
        outside: true,
      },
    ],
  };
  const running: VerifiedRow = {
    key: 'running',
    label: 'Running system',
    head: 'You are looking at it.',
    line: 'Nothing ships unless it passes the automated gates first.',
    version,
    doors: [
      { key: 'gates', label: 'See the gates', href: stopAddress('gate', null), outside: false },
    ],
  };
  return switches.commitsSigned ? [identity, code, running, ABOUT] : [identity, running, ABOUT];
}
