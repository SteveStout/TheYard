/**
 * Does:      Holds the Keep going row (ADR: One layout on every page, decision 6): which three doors each page draws
 *            directly above its close, and each door's words, address, picture and chip. Check my work and About
 *            Steven say what their Start here doors on the home page say (the site map holds those words); the
 *            Recommendations and Blog doors carry the live counts the page already holds, and before a count's answer
 *            lands the line reads without it and the chip is not drawn, never a 0 (doorLine, whatThisIs.ts).
 * Does not:  Read an answer or draw anything (components/shared/KeepGoing does); no React in here.
 * Used by:   KeepGoing.tsx, keepGoing.test.ts.
 */
import { figures } from './landingProof';
import { SITE_MAP, type BadgePhoto, type NavIcon } from './siteMap';
import { countWords, doorLine } from './whatThisIs';

/** The section's title, which the numbered path names too. */
export const KEEP_GOING = 'Keep going';

/** The anchor of the row's section, which the path's step scrolls to. */
export const KEEP_GOING_ID = 'keep-going';

/** The four doors a row draws three of. */
export type KeepGoingDoor = 'review' | 'author' | 'recommendations' | 'blog';

/** The pages that draw the row; home does not, its Start here doors are the same doors. */
export type KeepGoingPage = 'review' | 'about' | 'blog' | 'post' | 'recommendations' | 'stack';

/** Each page's three, in the row's order: never the page the reader is on. */
export const KEEP_GOING_DOORS: Record<KeepGoingPage, readonly KeepGoingDoor[]> = {
  review: ['recommendations', 'author', 'blog'],
  about: ['review', 'recommendations', 'blog'],
  blog: ['review', 'author', 'recommendations'],
  post: ['review', 'author', 'recommendations'],
  recommendations: ['review', 'author', 'blog'],
  stack: ['review', 'author', 'blog'],
};

/** The live counts a door may carry, null before their answer lands. */
export type KeepGoingCounts = { recommendations: number | null; posts: number | null };

/** One door as the row draws it. */
export type KeepGoingTile = {
  key: KeepGoingDoor;
  title: string;
  line: string;
  /** The chip at the door's foot, or null while its count is not read. */
  chip: string | null;
  href: string;
  icon: NavIcon;
  photo?: BadgePhoto;
};

const review = SITE_MAP.actions.find((action) => action.key === 'review')!;
const author = SITE_MAP.sections.find((section) => section.menu === 'author')!;

/** A line that lost its leading count starts with a capital, as a line does. */
const capital = (line: string) => line.charAt(0).toUpperCase() + line.slice(1);

/** A line with its {count} filled, or read without it before the answer lands. */
function filled(line: string, counts: KeepGoingCounts): string {
  const words = {
    recommendations: countWords(counts.recommendations, figures),
    posts: countWords(counts.posts, figures),
    records: '',
    vehicles: '',
  };
  return capital(
    doorLine(line, words)
      .map((part) => part.text)
      .join('')
  );
}

/** One door's words, address and picture, its counts filled from the ones the page holds. */
export function keepGoingTile(key: KeepGoingDoor, counts: KeepGoingCounts): KeepGoingTile {
  const recommendations = countWords(counts.recommendations, figures);
  const posts = countWords(counts.posts, figures);
  switch (key) {
    case 'review':
      return {
        key,
        title: review.label,
        line: review.blurb,
        chip: review.cost ?? null,
        href: '/?view=review',
        icon: review.icon,
      };
    case 'author':
      return {
        key,
        title: 'About Steven',
        line: author.blurb,
        chip: author.cost ?? null,
        href: '/?view=about',
        icon: author.icon,
        photo: author.badgePhoto,
      };
    case 'recommendations':
      return {
        key,
        title: 'Recommendations',
        line: filled(
          '{recommendations} recommendations by name, each one on the writer’s own LinkedIn page.',
          counts
        ),
        chip: recommendations === '' ? null : recommendations,
        href: '/?view=recommendations',
        icon: 'author',
      };
    case 'blog':
      return {
        key,
        title: 'Blog',
        line: filled('{posts} engineering posts, with the code.', counts),
        chip: posts === '' ? null : `${posts} posts`,
        href: '/?view=blog',
        icon: 'blog',
      };
  }
}

/** A page's three doors, in its order. */
export function keepGoingRow(page: KeepGoingPage, counts: KeepGoingCounts): KeepGoingTile[] {
  return KEEP_GOING_DOORS[page].map((key) => keepGoingTile(key, counts));
}
