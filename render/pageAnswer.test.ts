import { describe, expect, it } from 'vitest';
import { isHome, isUnknownAddress, otherBuildPage, pagePath, robotsFor, VIEWS } from './pageAnswer';
import { NOT_FOUND, type ServedPage } from './page';
import firstAddressSource from '../src/app/firstAddress.ts?raw';
import inventorySource from '../src/lib/inventory.ts?raw';
import serverSource from './server.mjs?raw';

/** Every view the client compares ?view= with, read from the two files that read it. */
const firstAddressViews = [
  ...new Set(
    [...(firstAddressSource + inventorySource).matchAll(/get\('view'\) === '([a-z]+)'/g)].map(
      (match) => match[1]
    )
  ),
].sort();

const CANONICAL = '<link rel="canonical" href="https://theyard.stevenstout.biz/" />';
const PAGE: ServedPage = {
  html: `<head>${CANONICAL}</head><!-- #region root --><p>landing</p><!-- #endregion root -->after`,
  before: `<head>${CANONICAL}</head><!-- #region root -->`,
  after: '<!-- #endregion root -->after',
  version: '1',
  commit: 'a',
};
const POST = { slug: 'a-post', title: 'A post', summary: 'Its summary.' };

// ADR: Search engines are told about every post, the addendum on one address for one page.
describe('what an address answers besides its drawing', () => {
  it('knows the eight views the client reads, and only those', () => {
    expect([...VIEWS].sort()).toEqual(firstAddressViews);
    for (const view of VIEWS) expect(isUnknownAddress(`view=${view}`, null), view).toBe(false);
    expect(isUnknownAddress('view=nonsense', null)).toBe(true);
    expect(isUnknownAddress('?view=Blog', null)).toBe(true);
  });

  it("calls a document the catalogue does not know unknown, but never About Steven's old address or an empty value", () => {
    expect(isUnknownAddress('doc=readme', null)).toBe(false);
    expect(isUnknownAddress('doc=author', null)).toBe(false);
    expect(isUnknownAddress('doc=nonsense-xyz', null)).toBe(true);
    expect(isUnknownAddress('doc=', null)).toBe(false);
    expect(isUnknownAddress('view=', null)).toBe(false);
  });

  it('calls a post unknown when it is not a slug or the API said 404, never when its read missed', () => {
    expect(isUnknownAddress('view=blog&post=a-post', POST)).toBe(false);
    expect(isUnknownAddress('view=blog&post=a-post', null)).toBe(false);
    expect(isUnknownAddress('view=blog&post=a-post', NOT_FOUND)).toBe(true);
    expect(isUnknownAddress('view=blog&post=Not%20one', null)).toBe(true);
    expect(isUnknownAddress('view=blog&post=', null)).toBe(false);
    expect(isUnknownAddress('view=blog&topic=azure&r=abc123', null)).toBe(false);
    // Off the blog a post value names nothing the client reads, so it is not a page that is missing.
    expect(isUnknownAddress('post=a-post', NOT_FOUND)).toBe(false);
  });

  it('reads home as heads.ts does: no view and no document, a tagged home and the filters too', () => {
    expect(isHome('')).toBe(true);
    expect(isHome('?r=abc123')).toBe(true);
    expect(isHome('make=Ford')).toBe(true);
    expect(isHome('view=about')).toBe(false);
    expect(isHome('doc=readme')).toBe(false);
  });

  it('sends home as served and any other address with its own head and an empty #root while the builds differ', () => {
    expect(otherBuildPage(PAGE, '', null)).toBe(PAGE.html);
    const doc = otherBuildPage(PAGE, 'doc=readme', {
      title: 'README',
      description: 'The readme.',
      path: '/?doc=readme',
    });
    expect(doc).toContain('href="https://theyard.stevenstout.biz/?doc=readme"');
    expect(doc).toContain('<div id="root"></div>');
    expect(doc).not.toContain('landing');
    expect(doc.endsWith('after')).toBe(true);
    // An app screen keeps the build's head (heads.ts names no head for it) and still loses the landing.
    const screen = otherBuildPage(PAGE, 'view=inventory', null);
    expect(screen).toContain(CANONICAL);
    expect(screen).not.toContain('landing');
  });

  it('reads the site and the page from the path: the bare one, a site, and the blog under either', () => {
    expect(pagePath('/')).toEqual({ site: null, path: '/' });
    expect(pagePath('/site/sql')).toEqual({ site: 'sql', path: '/' });
    expect(pagePath('/site/cosmos/')).toEqual({ site: 'cosmos', path: '/' });
    expect(pagePath('/site/sql/blog')).toEqual({ site: 'sql', path: '/blog' });
    expect(pagePath('/site/cosmos/blog/a-post')).toEqual({ site: 'cosmos', path: '/blog/a-post' });
    expect(pagePath('/blog')).toEqual({ site: null, path: '/blog' });
    expect(pagePath('/blog/a-post/')).toEqual({ site: null, path: '/blog/a-post' });
    // A post's pictures are two segments under /blog and are the API's, never a page here.
    for (const path of [
      '/blog/images/a.webp',
      '/site/sql/blog/images/a.webp',
      '/api/version',
      '/site',
      '/x',
    ])
      expect(pagePath(path), path).toBeNull();
    // The main site's blog is as listable as its home; the bare door is the suite's.
    expect(robotsFor(pagePath('/site/sql/blog/a-post')!.site, 'sql')).toBeNull();
    expect(robotsFor(pagePath('/site/cosmos/blog')!.site, 'sql')).toBe('noindex');
  });

  it('keeps every page but the main site, asked by its own path, out of the index', () => {
    expect(robotsFor('sql', 'sql')).toBeNull();
    expect(robotsFor('cosmos', 'sql')).toBe('noindex');
    expect(robotsFor(null, 'sql')).toBe('noindex');
    expect(robotsFor('sql', undefined)).toBe('noindex');
    // The door asks it with the site its path names (null for the bare path) and the first name in YARD_SITES.
    expect(serverSource).toContain(
      'const robots = robotsFor(asked.site, sites.keys().next().value);'
    );
    expect(serverSource).toContain("if (robots) response.setHeader('x-robots-tag', robots);");
  });
});
