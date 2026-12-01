/**
 * Does:      Reads a served document's head out of its markdown: its H1 as the title and its first paragraph of prose as
 *            the description, both as plain text, so a document's page tells a search engine what it is (ADR: Search
 *            engines are told about every post, the addendum on the documents).
 * Does not:  Read the document (page.ts keeps it) or write any tag (heads.ts does).
 */

/** What a document lends its page's head: its own title and a sentence of its own. */
export type DocHead = { slug: string; title: string; description: string };

/** A markdown span as the words a reader sees: links and pictures to their words, marks and tags dropped. */
export function plainText(markdown: string): string {
  return markdown
    .replace(/!\[([^\]]*)\]\([^)]*\)/g, '$1')
    .replace(/\[([^\]]*)\]\([^)]*\)/g, '$1')
    .replace(/\{\{[^}]*\}\}/g, '')
    .replace(/<[^>]+>/g, '')
    .replace(/`([^`]*)`/g, '$1')
    .replace(/(\*\*|__)(.+?)\1/g, '$2')
    .replace(/(^|[\s(])\*(\S(?:.*?\S)?)\*(?=[\s).,;:!?]|$)/g, '$1$2')
    .replace(/&nbsp;/g, ' ')
    .replace(/&amp;/g, '&')
    .replace(/\s+/g, ' ')
    .trim();
}

/** A block that is not a paragraph of prose: a heading, a list, a quote, a table, a fence, a picture, a tag or a reading. */
const NOT_PROSE = /^(#|>|[-*+] |\d+[.)] |\||```|~~~|!\[|<|\{\{|Status:)/;

/**
 * The document's head, or null when the markdown has no H1 to title it.
 * @param slug the document's slug, its address's ?doc= value
 * @param markdown the document as /api/docs/<slug> serves it
 */
export function docHeadFrom(slug: string, markdown: string): DocHead | null {
  const heading = /^#[ \t]+(.+?)[ \t]*#*[ \t]*$/m.exec(markdown);
  if (!heading) return null;
  const title = plainText(heading[1]);
  const after = markdown.slice(heading.index + heading[0].length);
  const paragraph = after
    .split(/\n[ \t]*\n/)
    .map((block) => block.trim())
    .find((block) => block !== '' && !NOT_PROSE.test(block) && plainText(block) !== '');
  return title === '' ? null : { slug, title, description: clipUnder(plainText(paragraph ?? '')) };
}

/** Cut at a word so the description stays under 160 characters, the most a search result shows. */
export function clipUnder(text: string, limit = 160): string {
  if (text.length < limit) return text;
  const cut = text.slice(0, limit - 3);
  const space = cut.lastIndexOf(' ');
  return `${(space > 0 ? cut.slice(0, space) : cut).replace(/[\s,;:.]+$/, '')}...`;
}
