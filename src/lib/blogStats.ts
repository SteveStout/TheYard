/**
 * Does:      Words the Admin tab's Blog analytics card (ADR: Every LinkedIn post is also a blog post): what each source a
 *            read came from is called, where readers came from as whole-percent shares, and the pictures line.
 * Does not:  Read the stats (BlogCard reads /api/admin/blog through useRead) or draw anything; no React in here. Kept
 *            apart from blog.ts so the blog's own pages, which show no source, do not carry these words in their
 *            scripts.
 * Used by:   BlogCard, blogStats.test.ts.
 */
import type { BlogStats } from './blog';

/** The Blog analytics card's pictures line: "4 pictures kept, 0.9 MB". */
export function picturesLine(pictures: NonNullable<BlogStats['pictures']>): string {
  if (pictures.count === null) return `Pictures: not read (${pictures.source}).`;
  const size =
    pictures.bytes < 1_000_000
      ? `${Math.round(pictures.bytes / 1000)} KB`
      : `${(pictures.bytes / 1_000_000).toFixed(1)} MB`;
  return `${pictures.count === 1 ? '1 picture' : `${pictures.count} pictures`} kept, ${size}.`;
}

/** What a source is called on the page. */
export const SOURCE_WORDS: Record<string, string> = {
  linkedin: 'LinkedIn',
  ref: 'Tagged links',
  search: 'Search',
  direct: 'Direct',
};

/** Where readers came from, largest first, each a whole percent of the reads; empty when nothing was read. */
export function sourceShares(
  sources: { source: string; reads: number }[]
): { source: string; label: string; reads: number; share: number }[] {
  const total = sources.reduce((sum, s) => sum + s.reads, 0);
  if (total === 0) return [];
  return [...sources]
    .filter((s) => s.reads > 0)
    .sort((a, b) => b.reads - a.reads || a.source.localeCompare(b.source))
    .map((s) => ({
      source: s.source,
      label: SOURCE_WORDS[s.source] ?? s.source,
      reads: s.reads,
      share: Math.round((s.reads * 100) / total),
    }));
}
