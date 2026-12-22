/**
 * Does:      Holds every word of the block that says what the site is, on both sales pages' first screen under the hello
 *            or the lede (ADR: The site says what it is on its first screen): the lead, its bold opening, and the six
 *            doors the home page draws under it (key, label, line, address, whether it leaves the site), in the
 *            picture's order. Fills a door's line with the live counts the page already holds, and before a count's
 *            answer lands the line reads without it, never a 0, as tourLine (reviewStops.ts) does.
 * Does not:  Hold a typed count (every number is read: the recommendations, the posts, the records and the store's
 *            vehicles), read an answer or draw anything (components/shared/WhatThisIs does); no React in here.
 * Used by:   WhatThisIs.tsx, LandingHead.tsx, InventoryView.tsx, whatThisIs.test.ts.
 */

/** The lead's last sentence, which the inventory's head says too (ADR: One layout on every page). */
export const SAMPLE_DATA = 'The vehicles are sample data and nothing here is for sale.';

/** The lead, in two parts: the bold opening and the sentences after it. */
export const WHAT_THIS_IS = {
  label: 'What this is:',
  lead: `my portfolio. The Yard is a demo car auction I built and run on Azure to show how I work. ${SAMPLE_DATA}`,
} as const;

/** The live counts a door's line may carry, each written once in its line as {name}. */
export type WhatThisIsCount = 'recommendations' | 'posts' | 'records' | 'vehicles';

/** The counts in words ("13", "100,000"), or "" before the answer that carries one. */
export type WhatThisIsCounts = Record<WhatThisIsCount, string>;

/** One door under the lead: its words, where it goes, and whether it leaves the site (a new tab). */
export type WhatThisIsDoor = {
  key: 'review' | 'blog' | 'code' | 'auction' | 'azure' | 'built';
  label: string;
  /** The line under the label; a {count} in it is filled by doorLine. */
  line: string;
  href: string;
  outside: boolean;
};

// #region what-this-is-doors
export const WHAT_THIS_IS_DOORS: readonly WhatThisIsDoor[] = [
  {
    key: 'review',
    label: 'Resume and recommendations',
    line: 'the two-minute read, {recommendations} recommendations by name',
    href: '/?view=review',
    outside: false,
  },
  {
    key: 'blog',
    label: 'Blog',
    line: '{posts} engineering posts, with the code',
    href: '/?view=blog',
    outside: false,
  },
  {
    key: 'code',
    label: 'The code',
    line: 'on GitHub, {records} decisions recorded',
    href: 'https://github.com/SteveStout/TheYard',
    outside: true,
  },
  {
    key: 'auction',
    label: 'Car auction demo',
    line: '{vehicles} sample vehicles, live bids',
    href: '/?view=inventory',
    outside: false,
  },
  {
    key: 'azure',
    label: 'Azure management demo',
    line: 'uptime, speed, cost, errors, live',
    href: '/?view=admin',
    outside: false,
  },
  {
    key: 'built',
    label: 'How it is built',
    line: 'with AI, behind quality gates',
    href: '/?doc=built-with-ai',
    outside: false,
  },
];
// #endregion what-this-is-doors

/** One run of a filled line: plain words, or a live count the page draws on its own. */
export type LinePart = { text: string; count: boolean };

const TOKEN = /\{(recommendations|posts|records|vehicles)\} /;

/**
 * A door's line in runs, its count marked so the page can draw it apart: "the two-minute read, " then "13" then
 * " recommendations by name". A count not read yet leaves the line without it and its space, so it reads "the
 * two-minute read, recommendations by name"; a line with no count is one run.
 */
export function doorLine(line: string, counts: WhatThisIsCounts): LinePart[] {
  const found = TOKEN.exec(line);
  if (found === null) return [{ text: line, count: false }];
  const before = line.slice(0, found.index);
  const after = line.slice(found.index + found[0].length);
  const value = counts[found[1] as WhatThisIsCount];
  if (value === '') return [{ text: before + after, count: false }];
  return [
    ...(before === '' ? [] : [{ text: before, count: false }]),
    { text: value, count: true },
    { text: ` ${after}`, count: false },
  ];
}

/** A count in words for a line: "" for none yet, and for a zero, which no line ever prints. */
export function countWords(count: number | null, words: (count: number) => string): string {
  return count === null || count === 0 ? '' : words(count);
}
