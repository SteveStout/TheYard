/**
 * Does:      Holds the Strengths section's words (ADR-142, the addendum on Strengths), word for word from the strengths1201
 *            picture: its title, its lede and the ten strengths, each a key, a name, its proof and the one door to that
 *            proof. Fills each proof's live number from the source the site already prints it from: the quality numbers,
 *            the run of releases with none worse and the versions measured from the build's quality digest (the home
 *            hook's own), the named recommendations from data/recommendations.json, the decision records from the
 *            library, and the published posts from the blog list's total, which the page reads.
 * Does not:  Read the blog (useBlogPosts.ts does) or draw anything (components/shared/Strengths does); no React in here.
 * Used by:   Strengths.tsx, LandingHead.tsx, strengths.test.ts.
 */
import RELEASES from 'virtual:release-facts';
import file from '../../data/recommendations.json';
import { RECORDS } from '../library/records';
import { withCounts } from './pageHooks';

/** The section's anchor, so /?view=review#strengths lands on it. */
export const STRENGTHS_ID = 'strengths';

/** The heading's id, which the section is labelled by and Verified's way on lands on. */
export const STRENGTHS_TITLE_ID = 'strengths-title';

/** The section head's title. */
export const STRENGTHS_TITLE = 'Strengths';

/** The one line over the ten. */
export const STRENGTHS_LEDE =
  'Ten strengths, each with the proof beside it. The numbers match my resume and LinkedIn, and the live ones are read from this site as you look.';

/** Each strength's name in code, the data-strength a check reads. */
export type StrengthKey =
  | 'production'
  | 'simplify'
  | 'devinfra'
  | 'data'
  | 'aicode'
  | 'resourceful'
  | 'people'
  | 'fromnothing'
  | 'writing'
  | 'decisions';

/** One strength as the page draws it: its proof filled in. */
export type Strength = {
  key: StrengthKey;
  name: string;
  proof: string;
  door: string;
  href: string;
};

/** The live numbers the proofs print; null where the source has no answer now. */
export type StrengthCounts = {
  measures: number;
  versions: number;
  releases: number | null;
  recommendations: number;
  records: number;
  posts: number | null;
};

/**
 * The ten, in the picture's order: the first a manager reads say what level he works at (levelanchor1208), and the
 * words are unchanged. A {name} in a proof is filled from StrengthCounts.
 */
const ITEMS: readonly Strength[] = [
  {
    key: 'simplify',
    name: 'Simplifies messy systems',
    proof:
      'Four ASP.NET applications onto one .NET 10 platform on Azure, and a release cycle 50% shorter.',
    door: 'See the Storee work',
    href: '/?view=review#case-storee',
  },
  {
    key: 'people',
    name: 'Builds people up',
    proof:
      'Hired and mentored a four-person team. {recommendations} colleagues recommend me by name.',
    door: 'Read the recommendations',
    href: '/?view=recommendations',
  },
  {
    key: 'decisions',
    name: 'Owns decisions',
    proof: '{records} decision records, each with its tradeoff and the call I made.',
    door: 'See the decision records',
    href: '/?doc=adr-records',
  },
  {
    key: 'aicode',
    name: 'Keeps AI-written code honest',
    proof:
      '{measures} quality numbers that may only improve: {releases} releases in a row with none worse.',
    door: 'See the quality numbers',
    href: '/?doc=quality',
  },
  {
    key: 'production',
    name: 'Keeps production alive',
    proof:
      '200+ releases on a live financial platform, and none took it down. Sole engineer for the first three years.',
    door: 'See the Conway work',
    href: '/?view=review#case-conway',
  },
  {
    key: 'devinfra',
    name: 'Marries dev and infrastructure',
    proof:
      'Blue-green releases at Conway that flipped in about 5 seconds with nobody signed out, and Azure Front Door at two employers.',
    door: "See this site's cloud",
    href: '/api/docs/diagrams/cloud-infrastructure',
  },
  {
    key: 'data',
    name: 'Designs data that holds up',
    proof:
      'White-label clients on one shared database, the isolation built into the data, and no cross-client issues.',
    door: 'See the Conway work',
    href: '/?view=review#case-conway',
  },
  {
    key: 'resourceful',
    name: 'Resourceful',
    proof:
      "$30,000+ cut from Azure and vendor spend at Conway. This site's Azure bill is public, resource by resource.",
    door: 'See the bill',
    href: '/?view=admin&card=spend',
  },
  {
    key: 'fromnothing',
    name: 'Takes ideas to production',
    proof:
      'This site: designed, built and run solo, with {versions} versions measured through one gate.',
    door: 'How it was built',
    href: '/?doc=built-with-ai',
  },
  {
    key: 'writing',
    name: 'Writes clearly',
    proof: '{posts} posts on real engineering problems, in plain words.',
    door: 'Read the blog',
    href: '/?view=blog',
  },
];

/** The proofs said without their number, while the source has none: before the blog answers, or a build with no reading. */
const UNCOUNTED: Partial<Record<StrengthKey, string>> = {
  aicode: '{measures} quality numbers that may only improve.',
  writing: 'Posts on real engineering problems, in plain words.',
};

/** The numbers the build carries; the posts are the page's to read. */
export const BUILD_COUNTS: Omit<StrengthCounts, 'posts'> = {
  measures: RELEASES.quality.measures,
  versions: RELEASES.quality.versions,
  releases: RELEASES.quality.held?.releases ?? null,
  recommendations: file.recommendations.length,
  records: Object.keys(RECORDS).length,
};

/** The ten strengths with every proof's number filled in, or said without it when its source has no answer. */
export function strengths(counts: StrengthCounts): Strength[] {
  const missing = new Set<StrengthKey>();
  if (counts.releases === null) missing.add('aicode');
  if (counts.posts === null || counts.posts === 0) missing.add('writing');
  const filled: Record<string, number> = {
    measures: counts.measures,
    versions: counts.versions,
    releases: counts.releases ?? 0,
    recommendations: counts.recommendations,
    records: counts.records,
    posts: counts.posts ?? 0,
  };
  return ITEMS.map((item) => ({
    ...item,
    proof: withCounts(missing.has(item.key) ? UNCOUNTED[item.key]! : item.proof, filled),
  }));
}

/** The anchor a door names on the page it is on (case-conway), or null for a door that opens another page. */
export function doorAnchor(href: string): string | null {
  const hash = href.indexOf('#');
  return hash < 0 ? null : href.slice(hash + 1);
}
