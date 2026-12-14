import { describe, expect, it } from 'vitest';
import { addressOf, viewSearch } from './viewAddress';
import { reportPath, pageOpenReport } from './links';
import { readFirstAddress } from '../app/firstAddress';

// ADR: Search engines are told about every post, the addendum on one address for one page.
describe('the address as the views read it', () => {
  it('reads the query alone off the blog path, with or without its "?"', () => {
    expect(viewSearch('/', '')).toBe('');
    expect(viewSearch('/', '?view=about&r=abc123')).toBe('view=about&r=abc123');
    expect(viewSearch('/', 'doc=readme')).toBe('doc=readme');
    expect(viewSearch('/about', '')).toBe('');
  });

  it('reads /blog as the blog and /blog/<slug> as the post, the query after them', () => {
    expect(viewSearch('/blog', '')).toBe('view=blog');
    expect(viewSearch('/blog/', '?topic=azure')).toBe('view=blog&topic=azure');
    expect(viewSearch('/blog/cqrs-for-beginners', '')).toBe('view=blog&post=cqrs-for-beginners');
    expect(viewSearch('/blog/cqrs-for-beginners/', '?slide=3&r=zj5zah')).toBe(
      'view=blog&post=cqrs-for-beginners&slide=3&r=zj5zah'
    );
  });

  it('names a segment that is not a slug as the post, so the blog calls it unknown, never home', () => {
    const first = readFirstAddress(viewSearch('/blog/Not%20One', ''));
    expect(first.blog).toBe(true);
    expect(first.blogPost).toBeNull();
    expect(new URLSearchParams(viewSearch('/blog/Not%20One', '')).get('post')).toBe('Not One');
    // Two segments are no page of the blog's: the pictures live there and the API serves them.
    expect(viewSearch('/blog/images/41caf07d0db72552.webp', '')).toBe('');
  });

  it('opens the post a /blog path names exactly as its query twin opens it', () => {
    const atPath = readFirstAddress(viewSearch('/blog/a-post', '?slide=2'));
    const atQuery = readFirstAddress('?view=blog&post=a-post&slide=2');
    expect(atPath).toEqual(atQuery);
  });

  it('keeps a tagged open under /blog when the post is opened at its path', () => {
    const search = viewSearch('/blog/a-post', '?r=zj5zah');
    expect(pageOpenReport(search, reportPath(search, '/'))).toBe(
      '/api/links/open?r=zj5zah&path=/blog'
    );
  });

  it('writes the blog and a post at their paths, any other view at the root, and the root alone for home', () => {
    expect(addressOf('')).toBe('/');
    expect(addressOf('view=about')).toBe('/?view=about');
    expect(addressOf('doc=readme&view=blog')).toBe('/blog?doc=readme');
    expect(addressOf('view=blog')).toBe('/blog');
    expect(addressOf('view=blog&topic=azure&sort=read')).toBe('/blog?topic=azure&sort=read');
    expect(addressOf('view=blog&post=a-post')).toBe('/blog/a-post');
    expect(addressOf('view=blog&post=a-post&slide=3')).toBe('/blog/a-post?slide=3');
    // Read back, a written address is the query it was written from.
    for (const query of ['view=blog&post=a-post&slide=3', 'view=blog&topic=azure', 'view=about']) {
      const [path, search = ''] = addressOf(query).split('?');
      expect(viewSearch(path, search)).toBe(query);
    }
  });
});
