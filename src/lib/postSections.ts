/**
 * Does:      Says what a post's panel lists beside its cover (ADR: Square on a desk): the post's own sections, read from
 *            the h3 headings of its body with their entities decoded and References left out, eight and a line for the
 *            rest when there are more than nine; and, for a post with fewer than three, the slides after the first, each
 *            by its alt text to the first full stop or colon.
 * Does not:  Draw the panel (PostPanel does), scroll to a heading or open a slide (the panel's buttons do), or change the
 *            body; no React and no DOM in here, so the server draws the same list.
 * Used by:   PostPanel.tsx, postSections.test.ts.
 */
import type { BlogImage } from './blog';

/** One row of the panel: a heading of the body, counted among the listed ones, or a slide by its position. */
export type SectionRow =
  | { kind: 'heading'; text: string; index: number }
  | { kind: 'slide'; text: string; position: number };

/** The panel's list: its label, its rows, and how many headings were left for the post to show. */
export type PostSections = { label: string; rows: SectionRow[]; more: number };

/** The label over a post's own sections, and over its slides when it has too few. */
export const IN_THIS_POST = 'In this post';
export const IN_THE_SLIDES = 'In the slides';

/** More than this many sections and the panel shows the first eight and a line for the rest. */
const MOST = 9;
const SHOWN = 8;
/** Fewer than this many and the slides stand in for them. */
const FEWEST = 3;

const NAMED: Record<string, string> = {
  amp: '&',
  lt: '<',
  gt: '>',
  quot: '"',
  apos: "'",
  nbsp: '\u00a0',
  rsquo: '\u2019',
  lsquo: '\u2018',
  rdquo: '\u201d',
  ldquo: '\u201c',
  ndash: '\u2013',
  mdash: '\u2014',
  hellip: '\u2026',
};

/** A heading's text as a reader sees it: its tags dropped, its entities decoded, its spaces made one. */
export function plainText(html: string): string {
  return html
    .replace(/<[^>]*>/g, '')
    .replace(/&(#x[0-9a-f]+|#\d+|[a-z]+);/gi, (whole, name: string) => {
      if (name[0] === '#') {
        const code =
          name[1] === 'x' || name[1] === 'X' ? parseInt(name.slice(2), 16) : Number(name.slice(1));
        return Number.isFinite(code) && code > 0 ? String.fromCodePoint(code) : whole;
      }
      return NAMED[name.toLowerCase()] ?? whole;
    })
    .replace(/\s+/g, ' ')
    .trim();
}

/** True for a heading the panel lists: one with words, and not References. */
export function isSection(text: string): boolean {
  return text !== '' && text.toLowerCase() !== 'references';
}

/** The body's h3 texts in order, References left out. */
export function headingsOf(bodyHtml: string): string[] {
  return [...bodyHtml.matchAll(/<h3\b[^>]*>([\s\S]*?)<\/h3>/gi)]
    .map((match) => plainText(match[1]))
    .filter(isSection);
}

/** A slide's row: its alt text without "Slide n:", up to its first full stop or colon. */
export function slideLine(altText: string): string {
  return altText
    .replace(/^Slide \d+:\s*/i, '')
    .split(/[.:](?=\s|$)/)[0]
    .trim();
}

/** What the panel lists for a post: its sections, or its slides after the first when it has fewer than three. */
export function postSections(bodyHtml: string, images: readonly BlogImage[]): PostSections {
  const headings = headingsOf(bodyHtml);
  if (headings.length < FEWEST) {
    return {
      label: IN_THE_SLIDES,
      rows: images
        .slice(1)
        .map((image) => ({
          kind: 'slide' as const,
          text: slideLine(image.alt_text),
          position: image.position,
        }))
        .filter((row) => row.text !== ''),
      more: 0,
    };
  }
  const shown = headings.length > MOST ? headings.slice(0, SHOWN) : headings;
  return {
    label: IN_THIS_POST,
    rows: shown.map((text, index) => ({ kind: 'heading' as const, text, index })),
    more: headings.length - shown.length,
  };
}
