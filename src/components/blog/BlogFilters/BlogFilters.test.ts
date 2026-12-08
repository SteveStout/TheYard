import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { NO_FILTER } from '../../../lib/blogFilter';
import { BlogFilters } from './BlogFilters';

// The keywords fold behind one pill (ADR-142, the addendum on the landing views); until the reader presses it the
// width decides, open from 1280 and folded under it, by the stylesheet, since the server does not know the width (ADR:
// Square on a desk). The row is always in the page, so a crawler still reads every link.
describe("the blog's keywords", () => {
  const keywords = ['dotnet', 'azure', 'sql'].map((key) => ({ key, label: key, count: 1 }));
  const drawn = (keyword: string | null) =>
    renderToStaticMarkup(
      createElement(BlogFilters, {
        filter: { ...NO_FILTER, keyword },
        topics: [],
        keywords,
        months: [],
        showing: 3,
        of: 3,
        onChange: () => {},
      })
    );

  it('sit behind one pill that counts them, the row in the page and left to the width, not hidden', () => {
    const html = drawn(null);
    expect(html).toMatch(/aria-expanded="false"[^>]*>More keywords \(3\)<\/button>/);
    expect(html).toMatch(/<div id="blog-keywords" class="[^"]+" data-mock="keywords-row"/);
    expect(html).not.toContain('hidden=""');
    for (const keyword of keywords) expect(html).toContain(`>${keyword.label}<small>`);
  });

  it('stand open when the address already presses one of them', () => {
    const html = drawn('azure');
    expect(html).toContain('aria-expanded="true"');
    expect(html).toMatch(/<div id="blog-keywords" data-mock="keywords-row"/);
  });
});
