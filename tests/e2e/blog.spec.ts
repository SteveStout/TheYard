import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region blog
/**
 * The blog (ADR: Every LinkedIn post is also a blog post): its row in the side nav directly under
 * Home with NEW POST while the newest post is under a week old, its own page with the newest post
 * in full and the older ones short, one post at its own address with Back to the list, the home
 * page's Latest posts band, and what a reader does reported as events. The posts here are made up
 * and answered by the test, so the layout is checked whatever the local store holds; the last test
 * asks the real API, so the route and the store behind it are checked too.
 */
const POSTS = [
  made('a-made-up-newest-post', 'A made-up newest post', 1, { reads: 12, reads7d: 12 }),
  made('a-made-up-second-post', 'A made-up second post', 5, { reads: 30, reads7d: 30 }),
  made('a-made-up-third-post', 'A made-up third post', 9, { reads: 4, reads7d: 4 }),
  made('a-made-up-fourth-post', 'A made-up fourth post', 20, { reads: 2, reads7d: 2 }),
];

/** Start here's titles, as blogStart.ts holds them. */
const START_TITLES = [
  'Claude writes my code. The other eight steps come with receipts.',
  'Every new client could have needed its own database. None did.',
  'The Thanksgiving outage that took 30 minutes to fix',
];

async function answerPosts(page: Page, posts = POSTS) {
  await answerBlog(page, posts);
}

for (const viewport of [
  { width: 1440, height: 900 },
  { width: 390, height: 844 },
]) {
  test(`the blog page draws the newest post in full and the rest short at ${viewport.width}`, async ({
    page,
  }) => {
    await page.setViewportSize(viewport);
    await answerPosts(page);
    await openTheYard(page, '/?view=blog');
    const blog = page.getByTestId('blog-page');
    await expect(blog.getByRole('heading', { level: 1, name: 'Blog' })).toBeVisible();
    await expect(blog.getByTestId('blog-post')).toHaveCount(1);
    await expect(blog.getByTestId('blog-post')).toContainText('A made-up newest post');
    await expect(blog.getByTestId('blog-mini')).toHaveCount(3);
    // Start here's three picks: the side's copy from 1280, the copy over the filters under it, one shown at a time.
    const [shown, hidden] =
      viewport.width >= 1280
        ? ['[data-mock="start-here"]', '[data-mock="start-here-phone"]']
        : ['[data-mock="start-here-phone"]', '[data-mock="start-here"]'];
    await expect(blog.locator(shown)).toBeVisible();
    await expect(blog.locator(hidden)).toBeHidden();
    await expect(blog.locator(shown).locator('[data-mock="start-title"]')).toHaveText(START_TITLES);
    // No count under 100 and no traffic source: the made-up posts are read 30 times at most.
    await expect(blog.getByTestId('blog-post-reads')).toHaveCount(0);
    await expect(blog.locator('[data-mock="page-side"]')).not.toContainText('reads');
    await expect(blog.locator('[data-mock="page-side"]')).not.toContainText('%');
    const sideways = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth
    );
    expect(sideways).toBeLessThanOrEqual(0);
  });
}

test('every post title on the list is a link to its own address that looks like the title, and a plain click opens the post in place (ADR: Search engines are told about every post)', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerPosts(page);
  await openTheYard(page, '/?view=blog');
  const blog = page.getByTestId('blog-page');
  const titles = blog.locator('[data-mock="post-title-link"]');
  await expect(titles).toHaveCount(POSTS.length);
  for (const [index, post] of POSTS.entries()) {
    await expect(titles.nth(index)).toHaveAttribute('href', `/blog/${post.slug}`);
  }
  // The heading stays a heading, its link inside it, with the heading's own colour and weight and no underline.
  const lead = blog.getByRole('heading', { level: 2, name: 'A made-up newest post' });
  await expect(lead.getByRole('link', { name: 'A made-up newest post' })).toBeVisible();
  const second = blog.getByRole('heading', { level: 3, name: 'A made-up second post' });
  const link = second.getByRole('link', { name: 'A made-up second post' });
  const looks = (element: Element) => {
    const style = getComputedStyle(element);
    return [style.color, style.fontWeight, style.fontSize].join(' ');
  };
  expect(await link.evaluate(looks)).toBe(await second.evaluate(looks));
  await expect(link).toHaveCSS('text-decoration-line', 'none');
  await link.hover();
  await expect(link).toHaveCSS('text-decoration-line', 'underline');
  // A plain click opens the post in this page, as Read the post does: no new document is loaded.
  await page.evaluate(() => ((window as unknown as { stayed?: boolean }).stayed = true));
  await link.click();
  await expect(page).toHaveURL(/\/blog\/a-made-up-second-post$/);
  await expect(page.getByTestId('blog-post')).toContainText('A made-up second post');
  expect(await page.evaluate(() => (window as unknown as { stayed?: boolean }).stayed)).toBe(true);
  await page.goBack();
  await expect(page).toHaveURL(/\/blog$/);
  await expect(blog.getByTestId('blog-mini')).toHaveCount(POSTS.length - 1);
});

test('the Blog row sits third, under Home and the review route, and says NEW POST for a post under a week old', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerPosts(page);
  await openTheYard(page, '/');
  const rail = page.getByTestId('side-rail');
  // Home is a landing view, so the rail opens closed (ADR-142); the rows and their words are the open rail's.
  await rail.getByRole('button', { name: 'Expand the sidebar' }).click();
  const rows = await rail.locator('button, a').allInnerTexts();
  const home = rows.findIndex((text) => text.trim() === 'Home');
  // Third since the review route took the row under Home (ADR: Ten minutes, seven stops).
  expect(rows[home + 1]).toBe('Check my work');
  expect(rows[home + 2]).toContain('Blog');
  await expect(rail.getByTestId('rail-new-post')).toHaveText('NEW POST');
  await rail.getByRole('button', { name: /Blog/ }).click();
  await expect(page).toHaveURL(/\/blog$/);
  await expect(page.getByTestId('view-announcement')).toHaveText('Blog');
});

test('no NEW POST when the newest post is over a week old', async ({ page }) => {
  await answerPosts(page, [made('an-older-post', 'An older post', 8)]);
  await openTheYard(page, '/');
  await expect(page.getByTestId('landing-latest')).toBeVisible();
  await page.getByTestId('side-rail').getByRole('button', { name: 'Expand the sidebar' }).click();
  await expect(page.getByTestId('side-rail')).toHaveAttribute('data-collapsed', 'false');
  await expect(page.getByTestId('rail-new-post')).toHaveCount(0);
});

test('the home page shows the three newest posts, and one opens at its own address with Back home', async ({
  page,
}) => {
  await answerPosts(page);
  await openTheYard(page, '/');
  const band = page.getByTestId('landing-latest');
  await expect(band.getByRole('heading', { level: 2, name: 'Latest posts' })).toBeVisible();
  await expect(band.getByTestId('blog-mini')).toHaveCount(3);
  await band
    .getByTestId('blog-mini')
    .nth(1)
    .getByRole('button', { name: /Read the post/ })
    .click();
  await expect(page).toHaveURL(/\/blog\/a-made-up-second-post$/);
  await expect(page.getByTestId('blog-post')).toContainText('A made-up second post');
  await page.goBack();
  await expect(page.getByTestId('landing')).toBeVisible();
});

test('a read and what the reader does are reported: a link in the body, see more once', async ({
  page,
}) => {
  await answerPosts(page);
  const reads: unknown[] = [];
  const events: { type: string; value: string }[] = [];
  await page.route('**/api/blog/reads', async (route) => {
    reads.push(route.request().postDataJSON());
    await route.fulfill({ json: { source: 'direct' } });
  });
  await page.route('**/api/blog/events', async (route) => {
    events.push(route.request().postDataJSON() as { type: string; value: string });
    await route.fulfill({ status: 204 });
  });
  await openTheYard(page, '/?view=blog&post=a-made-up-third-post');
  await expect(page.getByTestId('blog-post')).toContainText('A made-up third post');
  await expect.poll(() => reads.length).toBe(1);
  // A post at its own address opens in full; on the list the newest post is clamped, with "see more".
  await expect(page.getByRole('button', { name: '…see more' })).toHaveCount(0);
  // The link opens a new tab; the test reaches no site but this one.
  await page.context().route('https://github.com/**', (route) => route.abort());
  await page.getByTestId('blog-post').getByRole('link', { name: 'GitHub' }).click();
  await expect
    .poll(() => events.filter((e) => e.type === 'click' && e.value === 'body:github.com').length)
    .toBe(1);
  await openTheYard(page, '/?view=blog');
  await page.getByRole('button', { name: '…see more' }).click();
  await expect(page.getByRole('button', { name: '…see more' })).toHaveCount(0);
  await expect.poll(() => events.filter((e) => e.type === 'more').length).toBe(1);
  await page
    .getByTestId('blog-mini')
    .first()
    .getByRole('button', { name: /Read the post/ })
    .click();
  await page.getByRole('button', { name: 'All posts' }).click();
  await expect(page).toHaveURL(/\/blog$/);
});

// #region blog-holds-still
/**
 * The blog holds still on a phone while its reads arrive (ADR-113, the addendum of 1.0.5.44): the posts are held back
 * a second and a half, Start here waits for nothing, and the page and a post at 390 by 844 move no more than the
 * 0.1 of layout shift Google counts as good. Both reads are held on every run, so a page that moves fails every time.
 */
for (const address of ['/?view=blog', '/?view=blog&post=a-made-up-second-post']) {
  test(`${address} holds still at 390 by 844 while its reads arrive`, async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await answerBlog(page, POSTS, 1_500);
    await page.addInitScript(() => {
      (window as unknown as { shift: number }).shift = 0;
      new PerformanceObserver((list) => {
        for (const entry of list.getEntries() as unknown as {
          value: number;
          hadRecentInput: boolean;
        }[]) {
          if (!entry.hadRecentInput) (window as unknown as { shift: number }).shift += entry.value;
        }
      }).observe({ type: 'layout-shift', buffered: true });
    });

    await openTheYard(page, address);
    await expect(page.getByTestId('blog-list').locator('article').first()).toBeVisible({
      timeout: 10_000,
    });
    await expect(page.locator('[data-mock^="start-here"]:visible')).toHaveCount(1);
    await page.waitForTimeout(500);

    expect(
      await page.evaluate(() => (window as unknown as { shift: number }).shift)
    ).toBeLessThanOrEqual(0.1);
  });
}
test('neither the list nor a post asks the Admin route for its counts and sources', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  const asked: string[] = [];
  page.on('request', (request) => {
    if (new URL(request.url()).pathname === '/api/admin/blog') asked.push(request.url());
  });
  await openTheYard(page, '/?view=blog');
  await expect(page.getByTestId('blog-post')).toBeVisible();
  await openTheYard(page, '/?view=blog&post=a-made-up-second-post');
  await expect(page.getByTestId('blog-post')).toContainText('A made-up second post');
  await page.waitForTimeout(1_000);
  expect(asked).toEqual([]);
});
// #endregion blog-holds-still

// #region start-here
/**
 * Start here (ADR: Every LinkedIn post is also a blog post, the addendum on the five blog changes): three posts picked
 * for a hiring manager, each its reason over its title, and each title opens its post, on the list at a desk and on a
 * phone and from a post's side.
 */
const PICKS = [
  made('claude-writes-my-code-the-other-eight-steps-come-with-receipts', START_TITLES[0], 26),
  made('every-new-client-could-have-needed-its-own-database-none-did', START_TITLES[1], 27),
  made('the-thanksgiving-outage-that-took-30-minutes-to-fix', START_TITLES[2], 28),
];

for (const [width, address, box] of [
  [1440, '/?view=blog', 'start-here'],
  [390, '/?view=blog', 'start-here-phone'],
  [1440, '/?view=blog&post=a-made-up-second-post', 'start-here'],
] as const) {
  test(`Start here at ${width} on ${address} holds three picks, and each opens its post`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await answerBlog(page, [...POSTS, ...PICKS]);
    for (const [n, pick] of PICKS.entries()) {
      await openTheYard(page, address);
      const start = page.locator(`[data-mock="${box}"]`);
      await expect(start).toBeVisible();
      await expect(start.getByRole('heading', { name: 'Start here' })).toBeVisible();
      await expect(start.locator('[data-mock="start-pick"]')).toHaveCount(3);
      await expect(start.locator('[data-mock="start-why"]')).toHaveText([
        'How I ship with AI',
        'How I design',
        'How I handle an outage',
      ]);
      await start.locator('[data-mock="start-title"]').nth(n).click();
      await expect(page).toHaveURL(new RegExp(`/blog/${pick.slug}$`));
      await expect(page.getByRole('heading', { level: 1, name: pick.title })).toBeVisible();
    }
  });
}

test('a post draws one Start here, in its side, and no second copy', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=blog&post=a-made-up-second-post');
  await expect(page.getByTestId('blog-post')).toBeVisible();
  await expect(page.locator('[data-mock="page-side"] [data-mock="start-here"]')).toBeVisible();
  await expect(page.locator('[data-mock="start-here-phone"]')).toHaveCount(0);
});
// #endregion start-here

test('the blog route answers from the store behind it', async ({ request }) => {
  const answer = await request.get('http://localhost:5210/api/blog/posts');
  expect([200, 503]).toContain(answer.status());
  if (answer.status() === 200) {
    const list = (await answer.json()) as { cards: unknown[]; total: number; terms: unknown[] };
    expect(Array.isArray(list.cards)).toBe(true);
    expect(list.total).toBeGreaterThanOrEqual(list.cards.length);
  }
  // The filter rides in the address, and an answer for it is a page of cards with the widened terms beside it.
  const searched = await request.get('http://localhost:5210/api/blog/posts?q=copilot&topic=ai');
  expect([200, 503]).toContain(searched.status());
  if (searched.status() === 200) {
    // In ordinal order since the synonyms are data (ADR: Tags and synonyms are data).
    expect(((await searched.json()) as { terms: string[] }).terms).toEqual([
      'copilot',
      'github copilot',
      'microsoft copilot',
    ]);
    expect(searched.headers()['cache-control']).toBe(
      'public, max-age=60, stale-while-revalidate=600'
    );
    expect(searched.headers()['etag']).toMatch(/^"b-[0-9a-f]{16}"$/);
  }
});

// #region blog-pictures
/**
 * The posts' pictures (ADR-113, the addendum on where the pictures live): a post with slides draws its
 * strip, every picture answers 200 from the site's own address with a year's immutable cache, and the
 * page is axe clean with every picture's alt text. It reads the real store, so it runs where a post has
 * pictures (both public names once the slides are in); where none has, it holds the route's 404 problem instead.
 */
test('a post with slides draws them from the site and every picture answers with a year of cache', async ({
  page,
  request,
}) => {
  const answer = await request.get('/api/blog/posts');
  const cards =
    answer.status() === 200
      ? ((await answer.json()) as { cards: { slug: string; slides: number }[] }).cards
      : [];
  const withSlides = cards.find((card) => card.slides > 1);
  const post = withSlides
    ? ((await (await request.get(`/api/blog/posts/${withSlides.slug}`)).json()) as {
        slug: string;
        images: { url: string; thumb_url: string; alt_text: string }[];
      })
    : undefined;
  if (post === undefined) {
    // No post here has its slides yet (a local store): the picture route still answers a name it does not keep
    // with a 404 problem, never the page, and a made-up post's strip is held to the same look and axe.
    const missing = await request.get('/blog/images/0123456789abcdef.webp');
    expect(missing.status()).toBe(404);
    expect(missing.headers()['content-type']).toContain('application/problem+json');
    await answerPosts(page);
    await openTheYard(page, '/?view=blog&post=a-made-up-newest-post');
    await expect(page.getByTestId('blog-slides-strip')).toHaveAttribute('tabindex', '0');
    const madeUp = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
      .analyze();
    expect(madeUp.violations.map((v) => v.id)).toEqual([]);
    return;
  }
  for (const image of post.images) {
    expect(image.url).toMatch(/^\/blog\/images\/[0-9a-f]{16}\.(webp|png|jpg)$/);
    expect(image.alt_text.trim().length).toBeGreaterThan(0);
    const served = await request.get(image.url);
    expect(served.status()).toBe(200);
    expect(served.headers()['cache-control']).toBe('public, max-age=31536000, immutable');
  }
  await openTheYard(page, `/?view=blog&post=${post.slug}`);
  const strip = page.getByRole('region', { name: `The slides (${post.images.length})` });
  await expect(strip.locator('img')).toHaveCount(post.images.length);
  await expect(strip.getByRole('button', { name: /^Open slide 1 of / })).toBeVisible();
  const results = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
    .analyze();
  expect(results.violations.map((v) => v.id)).toEqual([]);
});
// #endregion blog-pictures

// #region blog-post-width
/**
 * Left, right and width of the first element a selector finds, with the right padding and border of every box it sits
 * in up to the content area, the blog page's box: how far in from that edge a part that fills its card may end.
 */
function widths(page: Page, selectors: string[]) {
  return page.evaluate((asked) => {
    const content = document.querySelector('[data-testid="blog-page"]')!;
    const box = (element: Element | null) => {
      const at = element!.getBoundingClientRect();
      let inset = 0;
      for (let up = element!.parentElement; up && up !== content; up = up.parentElement) {
        const style = getComputedStyle(up);
        inset += parseFloat(style.paddingRight) + parseFloat(style.borderRightWidth);
      }
      return { left: at.left, right: at.right, width: at.width, inset };
    };
    const area = box(content);
    return {
      area,
      parts: asked.map((selector) => [selector, box(document.querySelector(selector))] as const),
      sideways: document.documentElement.scrollWidth - innerWidth,
    };
  }, selectors);
}

const COLUMN = [
  '[data-mock="page-full"]',
  '[data-mock="page-full"] [data-mock="section"]',
  '[data-testid="blog-post"]',
  '[data-mock="post-read"]',
  '[data-testid="blog-related"]',
];

for (const width of [1568, 1280]) {
  test(`a post's column fills the content area at ${width}, and what sits beside the side spans it with the side`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 });
    await answerBlog(page, [
      made('a-wide-post', 'A wide post', 1, { slides: 4, sections: 5 }),
      ...POSTS,
    ]);
    await openTheYard(page, '/?view=blog&post=a-wide-post');
    await expect(page.getByTestId('blog-related')).toBeVisible();
    const at = await widths(page, [
      ...COLUMN,
      '[data-mock="inside"]',
      '[data-mock="page-head"] > :last-child',
      '[data-mock="post-text"]',
      '[data-mock="post-slides"]',
    ]);
    for (const [selector, part] of at.parts.slice(0, COLUMN.length)) {
      expect(
        at.area.right - part.right,
        `${selector} ends at the content area's right edge`
      ).toBeLessThanOrEqual(part.inset + 1);
      expect(
        part.width / (at.area.width - 2 * part.inset),
        `${selector} is the content area's width inside its cards`
      ).toBeGreaterThanOrEqual(0.98);
    }
    // "In this post" stands in the panel beside the author's side cards: the pair spans the content area.
    const [inside, side, text, slides] = at.parts.slice(COLUMN.length).map(([, part]) => part);
    expect(inside.right).toBeLessThan(side.left);
    expect(
      Math.abs(side.right - at.area.right),
      'the side ends on the right edge'
    ).toBeLessThanOrEqual(1);
    // The text is held to a reading column and the slides take the room beside it (the addendum on a readable post).
    expect(text.width, 'the text column is held to 600 px').toBeLessThanOrEqual(601);
    expect(slides.left, 'the slides stand beside the text').toBeGreaterThan(text.right);
    expect(at.area.right - slides.right, 'the slides end near the card edge').toBeLessThanOrEqual(
      slides.inset + 21
    );
    const strip = page.getByTestId('blog-slides-strip');
    expect(
      await strip.evaluate((list) => list.scrollWidth - list.clientWidth),
      'no sideways strip beside the text'
    ).toBeLessThanOrEqual(0);
    expect(at.sideways).toBeLessThanOrEqual(0);
  });
}

for (const width of [1024, 390]) {
  test(`a post is one column at ${width}, the post card spanning it, and nothing scrolls sideways`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 844 });
    await answerBlog(page, [
      made('a-wide-post', 'A wide post', 1, { slides: 4, sections: 5 }),
      ...POSTS,
    ]);
    await openTheYard(page, '/?view=blog&post=a-wide-post');
    await expect(page.getByTestId('blog-related')).toBeVisible();
    const at = await widths(page, [
      '[data-testid="blog-post"]',
      '[data-mock="page-head"] > :last-child',
      '[data-mock="post-text"]',
      '[data-mock="post-slides"]',
    ]);
    const [card, side, text, slides] = at.parts.map(([, part]) => part);
    expect(
      Math.abs(text.width - card.width),
      'the text spans the card inside its border'
    ).toBeLessThanOrEqual(2);
    expect(slides.left, 'the slides stand under the text, not beside it').toBeLessThan(text.right);
    expect(Math.abs(card.left - at.area.left)).toBeLessThanOrEqual(1);
    expect(Math.abs(card.right - at.area.right)).toBeLessThanOrEqual(1);
    expect(
      Math.abs(side.width - card.width),
      'the side cards are the same column'
    ).toBeLessThanOrEqual(1);
    expect(at.sideways).toBeLessThanOrEqual(0);
  });
}

test('at 1568 a clamped card on the list and a post with no slides keep one column, the text on its backing across the card', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1568, height: 900 });
  await answerBlog(page, [...POSTS, made('a-bare-post', 'A bare post', 3, { slides: 0 })]);
  const across = async () => {
    const card = (await page.getByTestId('blog-post').first().boundingBox())!;
    const text = page.locator('[data-mock="post-text"]').first();
    const box = (await text.boundingBox())!;
    expect(
      Math.abs(box.width - card.width),
      'the text spans the card inside its border'
    ).toBeLessThanOrEqual(2);
    expect(await text.evaluate((el) => getComputedStyle(el).backgroundColor)).not.toBe(
      'rgba(0, 0, 0, 0)'
    );
  };
  await openTheYard(page, '/?view=blog&post=a-bare-post');
  await expect(page.getByTestId('blog-related')).toBeVisible();
  await expect(page.locator('[data-mock="post-slides"]')).toHaveCount(0);
  await across();
  // The list's latest post, with slides, is drawn clamped: its slides stay under the text.
  await openTheYard(page, '/?view=blog');
  await expect(page.getByRole('button', { name: '…see more' })).toBeVisible();
  await across();
});
// #endregion blog-post-width
// #endregion blog
