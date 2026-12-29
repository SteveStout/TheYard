import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { NO_FILTER } from '../../../lib/blogFilter';
import { BlogFilters } from './BlogFilters';

// The keywords fold behind one pill (ADR-142, the addendum on the landing views) at every width, so the latest post
// shows sooner (ADR: Square on a desk, the addendum on the folded keywords): drawn hidden until the reader presses the
// pill, open when the address already presses one. The row is always in the page, so a crawler still reads every link.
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

  it('sit folded behind one pill that counts them, the row hidden but in the page with every chip', () => {
    const html = drawn(null);
    expect(html).toMatch(/aria-expanded="false"[^>]*>More keywords \(3\)<\/button>/);
    expect(html).toMatch(/<div id="blog-keywords" hidden="" data-mock="keywords-row"/);
    for (const keyword of keywords) expect(html).toContain(`>${keyword.label}<small>`);
  });

  it('stand open when the address already presses one of them', () => {
    const html = drawn('azure');
    expect(html).toContain('aria-expanded="true"');
    expect(html).toMatch(/<div id="blog-keywords" data-mock="keywords-row"/);
    expect(html).not.toContain('hidden=""');
  });
});
