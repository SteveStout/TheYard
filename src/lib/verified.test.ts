import { describe, expect, it } from 'vitest';
import file from '../../data/verified.json';
import { LINKS } from '../library/sections';
import { ABOUT_ADDRESS } from './aboutPage';
import { stopAddress } from './reviewPath';
import { LINKEDIN_ADDRESS } from './reviewVerdict';
import {
  IDENTITY_SENTENCE,
  IDENTITY_SENTENCES,
  liveVersion,
  RUNNING_FACT,
  VERIFIED,
  VERIFIED_ID,
  VERIFIED_SWITCHES,
  verifiedRows,
  type VerifiedRow,
} from './verified';

const OFF = { checkrProfile: '', commitsSigned: false };
const CHECKR = 'https://personal.checkr.com/profiles/example';

/** Every word a row says, so a test can read the lot in one string. */
const words = (rows: VerifiedRow[]) =>
  rows.flatMap((row) => [row.label, row.head, row.line, ...row.doors.map((door) => door.label)]);

describe('Verified, the section both sales pages open with', () => {
  it('says the words the whole-page pictures print, word for word, under the anchor a tagged address names', () => {
    expect(VERIFIED_ID).toBe('verified');
    expect(VERIFIED).toEqual({
      title: 'Verified',
      claim: 'A real person, and the work is mine.',
      seal: 'Identity verified, see it on LinkedIn',
      photoAlt: 'Steven Stout',
      list: 'The proof',
      next: "That's who I am. Here's how I work.",
    });
    expect(RUNNING_FACT.join('1.0.5.200')).toBe('Version 1.0.5.200 is live.');
  });

  it('ships with both switches off: no Checkr door and no Code row until their proof exists', () => {
    expect(file).toEqual(OFF);
    expect(VERIFIED_SWITCHES).toEqual(OFF);
  });

  it('says one of the two sentences the LinkedIn proof allows, and the one its panel read: a government ID', () => {
    expect(IDENTITY_SENTENCES).toContain(IDENTITY_SENTENCE);
    expect(IDENTITY_SENTENCE).toBe('LinkedIn verified my government ID.');
  });

  it('draws Identity by LinkedIn alone, Running system and Who I am when both switches are off', () => {
    const rows = verifiedRows(OFF, IDENTITY_SENTENCE, '1.0.5.200');
    expect(rows.map((row) => row.key)).toEqual(['identity', 'running', 'about']);
    expect(rows[0]).toEqual({
      key: 'identity',
      label: 'Identity',
      head: 'Checked by LinkedIn, not by me.',
      line: 'LinkedIn verified my government ID.',
      doors: [
        { key: 'linkedin', label: 'LinkedIn profile', href: LINKEDIN_ADDRESS, outside: true },
      ],
    });
    expect(rows[1]).toEqual({
      key: 'running',
      label: 'Running system',
      head: 'You are looking at it.',
      line: 'Nothing ships unless it passes the automated gates first.',
      version: '1.0.5.200',
      doors: [
        { key: 'gates', label: 'See the gates', href: stopAddress('gate', null), outside: false },
      ],
    });
    expect(words(rows).join(' ')).not.toMatch(/two companies|Checkr|commit/i);
  });

  it('closes every state with Who I am, the redraw’s words, and one door that stays on the site', () => {
    const about = {
      key: 'about',
      label: 'Who I am',
      head: 'Staff .NET engineer, twelve years, seven of them remote.',
      line: 'St. Louis area, Central time. Outside work I build in my garage woodshop and read a lot of Roman history. Katie and I have two rabbits and too many house plants.',
      doors: [{ key: 'about', label: 'About Steven', href: ABOUT_ADDRESS, outside: false }],
    };
    for (const switches of [
      OFF,
      { checkrProfile: CHECKR, commitsSigned: false },
      { checkrProfile: '', commitsSigned: true },
      { checkrProfile: CHECKR, commitsSigned: true },
    ]) {
      const rows = verifiedRows(switches, IDENTITY_SENTENCE, '1');
      expect(rows.at(-1)).toEqual(about);
      expect(rows.at(-2)!.key).toBe('running');
      expect(rows[0]!.key).toBe('identity');
    }
    expect(ABOUT_ADDRESS).toBe('/?view=about');
  });

  it('names two companies and adds the Checkr door only once a Checkr profile address is set', () => {
    const rows = verifiedRows(
      { checkrProfile: CHECKR, commitsSigned: false },
      IDENTITY_SENTENCE,
      '1'
    );
    expect(rows.map((row) => row.key)).toEqual(['identity', 'running', 'about']);
    expect(rows[0]!.head).toBe('Checked by two companies, not by me.');
    expect(rows[0]!.line).toBe(
      'LinkedIn verified my government ID. Checkr matched my photo to my ID.'
    );
    expect(rows[0]!.doors.map((door) => [door.key, door.href, door.outside])).toEqual([
      ['linkedin', LINKEDIN_ADDRESS, true],
      ['checkr', CHECKR, true],
    ]);
  });

  it('adds the Code row between the two only once commits on main are signed, its door from LINKS', () => {
    const rows = verifiedRows({ checkrProfile: '', commitsSigned: true }, IDENTITY_SENTENCE, '1');
    expect(rows.map((row) => row.key)).toEqual(['identity', 'code', 'running', 'about']);
    expect(rows[0]!.head).toBe('Checked by LinkedIn, not by me.');
    expect(rows[1]).toEqual({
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
    });
    expect(LINKS.commits.href).toBe('https://github.com/SteveStout/TheYard/commits/main');
  });

  it('draws all four rows and both identity doors with both switches on', () => {
    const rows = verifiedRows(
      { checkrProfile: CHECKR, commitsSigned: true },
      IDENTITY_SENTENCE,
      '1'
    );
    expect(rows.map((row) => row.key)).toEqual(['identity', 'code', 'running', 'about']);
    expect(rows.flatMap((row) => row.doors.map((door) => door.key))).toEqual([
      'linkedin',
      'checkr',
      'commits',
      'gates',
      'about',
    ]);
  });

  it('keeps the gates door on this site, at the same address the review route’s second question opens', () => {
    expect(stopAddress('gate', null)).toBe('/?view=admin&card=tests');
  });

  it('carries no em dash, and no word for a badge, a certification or a hiring manager, in any state', () => {
    const all = [
      ...Object.values(VERIFIED),
      ...IDENTITY_SENTENCES,
      ...RUNNING_FACT,
      ...words(
        verifiedRows({ checkrProfile: CHECKR, commitsSigned: true }, IDENTITY_SENTENCE, '1')
      ),
    ].join(' ');
    expect(all).not.toContain(String.fromCodePoint(0x2014));
    expect(all).not.toMatch(/badge|certif|hiring manager|recruiter/i);
  });

  it('prints the API’s version once it answers with a real one, else the build’s own, never empty', () => {
    expect(liveVersion(null, '1.0.5.199')).toBe('1.0.5.199');
    expect(liveVersion({ version: '1.0.5.200' }, '1.0.5.199')).toBe('1.0.5.200');
    expect(liveVersion({ version: 'dev' }, '1.0.5.199')).toBe('1.0.5.199');
    expect(liveVersion({ version: '' }, '1.0.5.199')).toBe('1.0.5.199');
  });
});
