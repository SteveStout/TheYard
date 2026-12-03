import { describe, expect, it } from 'vitest';
import { KEPT_POSTS, LATEST_LINKS, LATEST_MARK, keptLatest, keptPost, withLatest } from './page';

/** A stand-in for fetch that counts its reads per address and answers each post's route with that post, or a 404. */
function counting() {
  const reads = new Map<string, number>();
  const read = (async (url: string | URL | Request) => {
    const address = String(url);
    reads.set(address, (reads.get(address) ?? 0) + 1);
    const slug = address.split('/').pop()!;
    if (slug === 'no-such-post') return new Response('{}', { status: 404 });
    return new Response(
      JSON.stringify({
        slug,
        title: 't',
        summary: 'u',
        images: [{ position: 1, url: '/blog/images/a.webp' }],
      })
    );
  }) as typeof fetch;
  return { read, reads };
}

// The kept heads are a Map with a bound, one entry for each post a shared link names, never one for every address ever asked.
describe('the post heads the renderer keeps (ADR-132)', () => {
  it('reads a post once while its head is fresh, and keeps its first image', async () => {
    const { read, reads } = counting();
    const postAt = keptPost(read);
    expect((await postAt('https://a.example', 'a-post'))?.image?.url).toBe('/blog/images/a.webp');
    await postAt('https://a.example', 'a-post');
    expect(reads.get('https://a.example/api/blog/posts/a-post')).toBe(1);
    expect(await postAt('https://a.example', 'no-such-post')).toBeNull();
  });

  it('keeps at most KEPT_POSTS heads, dropping the one asked longest ago', async () => {
    const { read, reads } = counting();
    const postAt = keptPost(read);
    const slugs = Array.from({ length: KEPT_POSTS + 1 }, (_, n) => `post-${n}`);
    for (const slug of slugs) await postAt('https://a.example', slug);
    await postAt('https://a.example', slugs[1]);
    expect(reads.get('https://a.example/api/blog/posts/post-1')).toBe(1);
    await postAt('https://a.example', slugs[0]);
    expect(reads.get('https://a.example/api/blog/posts/post-0')).toBe(2);
  });
});

// The no-JavaScript summary lists the newest posts (ADR: Search engines are told about every post, the addendum on the
// feed and the ping): a crawler's first read of / or /?view=review links the newest writing with no release.
describe('the newest posts in the no-JavaScript summary', () => {
  const cards = [
    { slug: 'newest', title: 'Claude & the <eight> steps' },
    { slug: 'second', title: 'Second' },
    { slug: 'third', title: 'Third' },
    { slug: 'fourth', title: 'Fourth' },
  ];
  const after =
    '<noscript><main><ul><li>GitHub</li>\n          <!-- latest-posts -->\n        </ul></main></noscript>';

  it('reads the blog once a minute and keeps the newest three', async () => {
    let reads = 0;
    const read = (async () => {
      reads += 1;
      return new Response(JSON.stringify({ cards, total: 4 }));
    }) as unknown as typeof fetch;
    const latestAt = keptLatest(read);
    expect(await latestAt('https://a.example')).toEqual(cards.slice(0, LATEST_LINKS));
    await latestAt('https://a.example');
    expect(reads).toBe(1);
  });

  it('puts them in the summary list at its mark, escaped, at their canonical paths', () => {
    const html = withLatest(after, cards.slice(0, 3));
    expect(html).not.toContain(LATEST_MARK);
    expect(html).toContain(
      '<li><a href="/?view=blog&amp;post=newest">Claude &amp; the &lt;eight&gt; steps</a></li>'
    );
    expect(html.match(/view=blog&amp;post=/g)).toHaveLength(3);
    expect(html.indexOf('post=newest')).toBeLessThan(html.indexOf('post=third'));
  });

  it('leaves the page as it is with no posts or no mark', async () => {
    expect(withLatest(after, [])).toBe(after);
    expect(withLatest('<ul></ul>', cards)).toBe('<ul></ul>');
    const down = keptLatest(
      (async () => new Response('', { status: 503 })) as unknown as typeof fetch
    );
    expect(await down('https://a.example')).toEqual([]);
  });
});
