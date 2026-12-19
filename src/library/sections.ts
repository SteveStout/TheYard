/**
 * Does:      Says what each sidebar section holds: its documents in order (MENUS), and the rows that open in a new tab (LINKS, API_REFERENCE, DIAGRAMS).
 * Does not:  Order the sections or pick their icons (src/lib/siteMap.ts does), or hold a document itself (records.ts and pages.ts do).
 * Used by:   SideNav.tsx, Landing.tsx, LandingHead.tsx, LandingTile.tsx, ProofStrip.tsx, TechStack.tsx, ReviewTour.tsx,
 *            Header.tsx, verified.ts, sections.test.ts, verified.test.ts, strengths.test.ts.
 */
import type { MenuVariant } from '../lib/siteMap';
import type { DocKey } from './documents';
import { RECORDS } from './records';
import { RESUME_ADDRESS } from '../lib/reviewVerdict';

// The section names (MenuVariant), and their order, live in the site map
// (src/lib/siteMap.ts), which the sidebar and the landing page are both drawn from.
export type MenuEntry = { key: DocKey; sub?: boolean };

/** A row that leaves the app in a new tab rather than opening a document in the dialog. */
export type MenuLink = { label: string; href: string };

/** Links that sit beside the docs in the sidebar. */
export const LINKS = {
  ciRuns: { label: 'CI runs on GitHub', href: 'https://github.com/SteveStout/TheYard/actions' },
  // The one address every resume link in the app uses (ADR-099's addendum); /api/docs/resume still answers.
  resume: { label: "Steven's resume (PDF)", href: RESUME_ADDRESS },
  repo: { label: 'GitHub repository', href: 'https://github.com/SteveStout/TheYard' },
  // The Verified section's Code row opens main's commits, where GitHub marks each signed one.
  commits: {
    label: 'Commits on GitHub',
    href: 'https://github.com/SteveStout/TheYard/commits/main',
  },
} as const;

// #region api-reference
/**
 * The API's description of itself, two rows that leave the app in a new tab
 * (ADR: The API describes itself): the reference page a person reads, and the
 * document a tool reads. Links rather than documents because neither is
 * markdown: the page is Scalar's, served by the API, and the document is JSON.
 */
export const API_REFERENCE: readonly MenuLink[] = [
  { label: 'Browse the API reference', href: '/api/reference' },
  { label: 'The OpenAPI document (JSON)', href: '/api/openapi/v1.json' },
];
// #endregion api-reference

// #region diagrams
/**
 * Every drawing in the catalogue, on its own page (ADR: Every diagram opens on its own page, the
 * addendum on the section), in the order a reader meets the system: the whole, the data, the schema,
 * the two sites, a page drawn on the server, a container compiled ahead of time, the two stores, the
 * look, then the rings, a bid's walk through them and the port.
 * DocumentationCatalog.Diagrams on the server is the authority for which drawings exist, and a test
 * holds this list to it, so a drawing cannot have a page without a row or a row without a page.
 */
export const DIAGRAMS: readonly MenuLink[] = [
  { label: 'Infrastructure', href: '/api/docs/diagrams/infrastructure' },
  { label: 'Data flow', href: '/api/docs/diagrams/dataflow' },
  { label: 'The database', href: '/api/docs/diagrams/erd' },
  { label: 'The two sites', href: '/api/docs/diagrams/two-sites' },
  { label: 'How a request gets answered', href: '/api/docs/diagrams/request-path' },
  { label: 'The onion cut into vertical slices', href: '/api/docs/diagrams/vertical-slices' },
  { label: 'One shape for every deploy', href: '/api/docs/diagrams/deploy-shape' },
  { label: 'A page drawn on the server', href: '/api/docs/diagrams/server-page' },
  { label: 'Compiled before it ships', href: '/api/docs/diagrams/compiled-ahead' },
  { label: 'SQL Server vs Cosmos DB', href: '/api/docs/diagrams/sql-vs-cosmos' },
  { label: 'The UI, layer by layer', href: '/api/docs/diagrams/ui-architecture' },
  { label: 'The rings', href: '/api/docs/diagrams/rings' },
  { label: 'The textbook onion, and TheYard’s', href: '/api/docs/diagrams/onion-side-by-side' },
  { label: 'One bid through the rings', href: '/api/docs/diagrams/bid-walk' },
  { label: 'The port and its adapters', href: '/api/docs/diagrams/port-adapter' },
  { label: 'SOLID, in plain words', href: '/api/docs/diagrams/solid' },
  { label: 'The plan’s minute', href: '/api/docs/diagrams/plan-minute' },
  { label: 'Cloud infrastructure', href: '/api/docs/diagrams/cloud-infrastructure' },
  { label: 'One traffic cop for main', href: '/api/docs/diagrams/traffic-cop' },
  { label: 'Old folders are zipped, not kept', href: '/api/docs/diagrams/archive-job' },
];
// #endregion diagrams

export const MENUS: Record<
  MenuVariant,
  { label: string; lead?: readonly MenuLink[]; items: MenuEntry[]; links?: readonly MenuLink[] }
> = {
  /**
   * About is the project: its README and how it was built. The page about him is About
   * Steven, in the Author section below, one page for a person to read; /about stays a
   * served page for search engines and tools that do not run the app, and is not a row
   * here (ADR: The sidebar, the addendum on one page about him).
   */
  about: {
    label: 'About TheYard',
    items: [{ key: 'readme' }, { key: 'aiDevelopment' }],
  },
  /**
   * The person behind the site, as the last section, right under About (ADR:
   * The sidebar, the addendum on About Steven as a page). A view, not a
   * document, like the recommendations and the stack, so the section is one link
   * to it; the words are still the served document, which src/lib/author.ts
   * gives its shape, and /about stays the served page for tools.
   */
  author: {
    label: 'About Steven',
    items: [],
    links: [{ label: 'About Steven', href: '/?view=about' }],
  },
  // The recommendations page (ADR: The recommendations have a page): a view, not a document, so the
  // section is one link to it.
  recommendations: {
    label: 'Recommendations',
    items: [],
    links: [{ label: 'Every recommendation, in full', href: '/?view=recommendations' }],
  },
  // The stack page (ADR: The stack has a page of its own): a view, not a document, so the section is one link to it.
  stack: {
    label: 'Tech stack',
    items: [],
    links: [
      { label: 'The whole stack, with the file that proves each line', href: '/?view=stack' },
    ],
  },
  // #region architecture-menu
  architecture: {
    label: 'App Architecture',
    items: [
      { key: 'startHere' },
      { key: 'vscode' },
      { key: 'architecture' },
      { key: 'cleanArchitecture', sub: true },
      { key: 'solid', sub: true },
      { key: 'style', sub: true },
      { key: 'dataflow', sub: true },
      { key: 'projects', sub: true },
    ],
  },
  // #endregion architecture-menu
  /**
   * The HTTP surface, as a section of its own right under the architecture,
   * so a reader who came to see the API finds it without opening anything
   * (ADR: The API describes itself).
   */
  apiReference: {
    label: 'API Reference',
    items: [],
    links: API_REFERENCE,
  },
  // #region stores-menu
  /**
   * The two stores, side by side, as a section of its own beside Hosting: the
   * subject is as large as where the site runs, and a reader should not have
   * to know which record holds the comparison (ADR: The sidebar, addendum).
   * The records the page draws on stay in the Decision Records index.
   */
  stores: {
    label: 'SQL vs Cosmos DB',
    items: [{ key: 'sqlVsCosmos' }],
  },
  // #endregion stores-menu
  /**
   * The lowest resources and the millisecond speeds, as a section of its own
   * for the same reason the stores have one: it is the subject a reader asks
   * about first, and it should not have to be found inside a record. Two
   * overviews open it, the machines and then the page they
   * serve, ahead of the page that holds what each change moved.
   */
  performance: {
    label: 'Performance',
    items: [{ key: 'infrastructureOverview' }, { key: 'webOverview' }, { key: 'performance' }],
  },
  /** The drawings, one row per page; see DIAGRAMS above for why they are links. */
  diagrams: {
    label: 'Diagrams',
    items: [],
    links: DIAGRAMS,
  },
  /**
   * How the site looks, and the rules that keep it looking that way, as a
   * section of its own (ADR-016, the addenda on the style section and on its
   * four pages): the Style guide on top, then the colours, the ground, the
   * files the look is built from, and how the documents themselves are drawn,
   * each read from the build when the page is opened. The rules on them are held by the gate, so the
   * pages describe what the tests enforce.
   */
  // #region look-menu
  look: {
    label: 'Style',
    items: [
      { key: 'styleGuide' },
      { key: 'colorStyle', sub: true },
      { key: 'backgroundRibbon', sub: true },
      { key: 'uiArchitecture', sub: true },
      { key: 'documentStyle', sub: true },
    ],
  },
  // #endregion look-menu
  /**
   * Who comes, what is kept about them and how the site is found, as a section of its own
   * on the Style section's pattern (ADR-071 and ADR-053, the addenda): the
   * landing page on top, then its pages; the fourth, Search Console step by step.
   */
  traffic: {
    label: 'Site traffic',
    items: [
      { key: 'siteTraffic' },
      { key: 'trafficWho', sub: true },
      { key: 'trafficKept', sub: true },
      { key: 'trafficFound', sub: true },
      { key: 'trafficSearchConsole', sub: true },
    ],
  },
  hosting: {
    label: 'Hosting',
    items: [{ key: 'hosting' }, { key: 'whatIsWatched', sub: true }, { key: 'bicep', sub: true }],
  },
  /**
   * What the AI wrote, what the owner decided and what governed it, beside
   * Hosting rather than under About: a comparison or explanation page is not a
   * decision record, and a subject this size sits at the top level.
   */
  builtWithAi: {
    label: 'Built with AI',
    items: [{ key: 'builtWithAi' }],
  },
  /**
   * The evidence that quality held while the attention was elsewhere: the history of the ratchet's numbers, the
   * rules beside their tests and CodeRabbit's level (ADR-130). A page about evidence, so it sits at the top level.
   */
  quality: {
    label: 'Quality',
    items: [{ key: 'quality' }],
  },
  // #region shed-section
  /**
   * The Shed, a file and folder browser in this repository under samples/theshed with its own
   * site and deploy. Only links, so the landing tile opens the live app and the sidebar row
   * holds the code beside it.
   */
  shed: {
    label: 'The Shed',
    items: [],
    links: [
      { label: 'Open The Shed', href: 'https://theshed.stevenstout.biz' },
      {
        label: "The Shed's code",
        href: 'https://github.com/SteveStout/TheYard/tree/main/samples/theshed',
      },
    ],
  },
  // #endregion shed-section
  cicd: {
    label: 'CI/CD',
    items: [{ key: 'cicd' }],
    links: [LINKS.ciRuns],
  },
  practices: {
    label: 'Best Practices',
    items: [
      { key: 'practices' },
      { key: 'sealed' },
      { key: 'memory' },
      { key: 'onion' },
      { key: 'cqrs' },
      { key: 'security' },
      { key: 'reactServerRendering' },
      { key: 'aheadOfTimeCompilation' },
    ],
  },
  // #region records-menu
  /**
   * Every decision record, in the order they were decided, numbered to match the file
   * each one serves: a section of its own, because ninety rows under the topic sections
   * would be a wall. Every section in the sidebar is a closed details (SideNav.tsx).
   * Read from the records themselves in number order, so a new record is in the menu,
   * and in the landing page's count, the moment it is in records.ts.
   */
  records: {
    label: 'Decision Records',
    items: (Object.entries(RECORDS) as [DocKey, { number: string }][])
      .sort(([, a], [, b]) => a.number.localeCompare(b.number))
      .map(([key]) => ({ key })),
  },
  // #endregion records-menu
  /** Every red that lasted an hour, the index first (ADR: A red that lasts an hour gets a root cause analysis). */
  incidents: {
    label: 'Incidents',
    items: [{ key: 'incidents' }, { key: 'inc001' }],
  },
  // #region menu-changelog
  /** One item on purpose: one file, one sentence per version (ADR-012). */
  changelog: { label: 'Changelog', items: [{ key: 'changelog' }] },
  // #endregion menu-changelog
};
