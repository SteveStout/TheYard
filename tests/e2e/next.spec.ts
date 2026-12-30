import { expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region where-next
/**
 * The "Where next" footer (ladder v7, page flow): at most two links at the foot of each public page, the same list
 * data/hooks.json holds, on the pages React draws and on /about, which the API draws. The landing's first link opens the
 * post it names, and the contact line is the recorded redirect, never an address on the page.
 */
type NextLink = { href: string };
const NEXT = (
  JSON.parse(readFileSync('data/hooks.json', 'utf8')) as {
    next: { page: string; links: NextLink[] }[];
  }
).next;
const nextFor = (page: string) => NEXT.find((entry) => entry.page === page)?.links ?? [];

const PAGES: [string, string][] = [['about', '/about']];

for (const [page, address] of PAGES) {
  test(`${address} ends with its Where next links`, async ({ page: browser }) => {
    if (address === '/about') await browser.goto(address);
    else await openTheYard(browser, address);
    const footer = browser.locator(`[data-testid="where-next"][data-next="${page}"]`);
    await expect(footer).toBeAttached({ timeout: 30_000 });
    const hrefs = await footer
      .getByRole('link')
      .evaluateAll((links) => links.map((link) => link.getAttribute('href')));
    expect(hrefs).toEqual(nextFor(page).map((link) => link.href));
  });
}

// The home page, the review route and the Quality page end on their close, with no Where next under it.
for (const address of ['/', '/?view=review', '/?doc=quality']) {
  test(`${address} ends on its close, with no Where next`, async ({ page }) => {
    await openTheYard(page, address);
    await expect(page.locator('[data-mock="close"]').first()).toBeAttached({ timeout: 30_000 });
    await expect(page.locator('[data-testid="where-next"]')).toHaveCount(0);
  });
}

test('the contact line answers with the email redirect, not an address on the page', async ({
  request,
}) => {
  const answer = await request.get('/api/go/email', { maxRedirects: 0 });
  expect(answer.status()).toBe(302);
  expect(answer.headers()['location']).toMatch(/^mailto:/);
});

test('a post and the stack end on Keep going and their close, with no Where next', async ({
  page,
}) => {
  // The local stack has no posts of its own, so the blog answers with one made up the way blog.spec.ts makes them.
  const post = made('a-made-up-post', 'A made-up post', 0, { slides: 0 });
  await answerBlog(page, [post]);
  for (const address of [`/?view=blog&post=${post.slug}`, '/?view=stack']) {
    await openTheYard(page, address);
    await expect(page.locator('[data-mk="next"]'), address).toBeAttached({ timeout: 30_000 });
    await expect(page.locator('[data-testid="where-next"]'), address).toHaveCount(0);
  }
});
test('a tagged visit carries its code through the footers, and each page it lands on reports it', async ({
  page,
  request,
}) => {
  // Ladder v7b, the proof walk (R7): the stack page with a code, its Keep going door to the blog (the row that took
  // Where next's place, ADR: One layout on every page), then a sent About link, then the email line. That the API
  // keeps each open under its path is LinkEndpointStatusTests' and LinkHandlerTests'; this holds that every step sends
  // the code and is answered.
  const code = `zz${Date.now().toString(36).slice(-4)}`;
  await answerBlog(page, []);
  await openTheYard(page, `/?view=stack&r=${code}`);
  const toBlog = page.locator('[data-mk="next"] [data-door="blog"]');
  await expect(toBlog).toHaveAttribute('href', new RegExp(`r=${code}`));
  const blogReport = page.waitForResponse((response) =>
    response.url().includes(`/api/links/open?r=${code}&path=/blog`)
  );
  await toBlog.click();
  expect((await blogReport).status()).toBe(204);
  // A sent About link already in an inbox, /about?r=<code>, is a door: it answers 302 to the author page with the
  // code kept, and the page it lands on reports the open once, under /about (ADR: Tagged links, the About link).
  const door = await request.get(`/about?r=${code}`, { maxRedirects: 0 });
  expect(door.status()).toBe(302);
  expect(door.headers()['location']).toBe(`/?doc=author&r=${code}`);
  const aboutReport = page.waitForResponse((response) =>
    response.url().includes(`/api/links/open?r=${code}&path=/about`)
  );
  await page.goto(`/about?r=${code}`);
  expect((await aboutReport).status()).toBe(204);
  expect((await request.get(`/api/go/email?r=${code}`, { maxRedirects: 0 })).status()).toBe(302);
});
// #endregion where-next

// #region one-close
/**
 * One path (ADR: The sales pages set the site's look, the addendum on the one close): a blog post, About and the
 * recommendations page each end on the site's one closing row, the calibrated question and its three moves, and their
 * Where next leads back to the review page; a post and the recommendations page open the review page's booking sheet.
 */
const QUESTION = 'What has to work, where is it today, and what does success look like?';
const MOVES = ['Talk about a role', 'Resume (PDF)', 'Message me on LinkedIn'];
/** A landing view numbers its close as its next section (ADR-142): a post's is 02, after "01 The full post". */
const SPOKES: { page: string; address: string; number?: string; links?: string[] }[] = [
  { page: 'post', address: '/?view=blog&post=a-made-up-post', number: '03' },
  // /about is the API's page and keeps its Where next (ADR-132, the addendum on Keep going).
  { page: 'about', address: '/about', links: ['/?view=review', '/?view=recommendations'] },
  { page: 'recommendations', address: '/?view=recommendations' },
];

for (const [width, height] of [
  [1440, 900],
  [390, 844],
] as const) {
  for (const spoke of SPOKES) {
    test(`at ${width} ${spoke.page} ends on the closing question and its three moves`, async ({
      page,
    }) => {
      await page.setViewportSize({ width, height });
      if (spoke.page === 'about') await page.goto(spoke.address);
      else {
        await answerBlog(page, [made('a-made-up-post', 'A made-up post', 0, { slides: 0 })]);
        await openTheYard(page, spoke.address);
      }
      // The recommendations number their close after their groups and Keep going (ADR-126).
      const number =
        spoke.page === 'recommendations'
          ? String(
              (
                (await (await page.request.get('/api/recommendations')).json()) as {
                  groups: unknown[];
                }
              ).groups.length + 2
            ).padStart(2, '0')
          : (spoke.number ?? '');
      const close = page.locator('[data-mock="close"]');
      await expect(close.locator('[data-mock="close-question"]')).toHaveText(
        `${number}${QUESTION}`,
        {
          timeout: 30_000,
        }
      );
      const moves = close.locator('[data-mock="close-moves"] > a');
      await expect(moves).toHaveCount(3);
      expect(
        (await moves.allInnerTexts()).map((text) => text.replace(/^PDF\s*/, '').trim())
      ).toEqual(MOVES);
      await expect(moves.nth(0)).toHaveAttribute('href', '/api/go/book');
      await expect(moves.nth(1)).toHaveAttribute('href', '/resume?pdf=1');
      await expect(moves.nth(1)).toHaveClass(/op-pill-resume/);
      if (spoke.links) {
        const next = page.locator('[data-mock="where-next"]');
        const hrefs = await next
          .locator('[data-mock="next-link"]')
          .evaluateAll((links) => links.map((link) => link.getAttribute('href')));
        expect(hrefs).toEqual(spoke.links);
        expect((await close.boundingBox())!.y).toBeLessThan((await next.boundingBox())!.y);
      } else {
        // No second pair of links: Keep going stands above the close and holds them.
        await expect(page.locator('main [data-mock="next-link"]')).toHaveCount(0);
        const row = page.locator('[data-mk="next"]');
        expect((await row.boundingBox())!.y).toBeLessThan((await close.boundingBox())!.y);
      }
      // Every move is a thumb tall on a phone.
      if (width === 390)
        for (const move of await moves.all())
          expect((await move.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    });
  }
}

test('Talk about a role at a post’s foot and on the recommendations page opens the booking sheet', async ({
  page,
}) => {
  await page.route('**/api/go/book', (route) => route.fulfill({ status: 204 }));
  await answerBlog(page, [made('a-made-up-post', 'A made-up post', 0, { slides: 0 })]);
  for (const address of ['/?view=blog&post=a-made-up-post', '/?view=recommendations']) {
    await openTheYard(page, address);
    await page
      .locator('[data-mock="close-moves"]')
      .getByRole('link', { name: 'Talk about a role' })
      .click();
    const sheet = page.getByTestId('book-sheet');
    await expect(sheet).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(sheet).toBeHidden();
  }
});
// #endregion one-close

// #region keep-going
/**
 * Keep going (ADR: One layout on every page, decision 6): one row of three doors directly above the close on the
 * review route, About, the blog list, a post, the recommendations and the stack, each page's three from keepGoing.ts,
 * three across at a desk and one column on a phone, where a door ends where its words end. Home has none.
 */
const ROWS: [string, string, string[]][] = [
  ['/?view=review', 'review', ['recommendations', 'author', 'blog']],
  ['/?view=about', 'about', ['review', 'recommendations', 'blog']],
  ['/?view=blog', 'blog', ['review', 'author', 'recommendations']],
  ['/?view=blog&post=a-made-up-post', 'post', ['review', 'author', 'recommendations']],
  ['/?view=recommendations', 'recommendations', ['review', 'author', 'blog']],
  ['/?view=stack', 'stack', ['review', 'author', 'blog']],
];

for (const [width, height] of [
  [1440, 900],
  [390, 844],
] as const)
  test(`at ${width} every page but home draws Keep going's three doors above its close`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height });
    await answerBlog(page, [made('a-made-up-post', 'A made-up post', 0, { slides: 0 })]);
    for (const [address, name, doors] of ROWS) {
      await openTheYard(page, address);
      const row = page.locator('[data-mk="next"]');
      await expect(row, name).toBeAttached({ timeout: 30_000 });
      await expect(row.locator('h2'), name).toContainText('Keep going');
      const links = row.locator('li > a');
      await expect(links, name).toHaveCount(3);
      expect(
        await links.evaluateAll((all) => all.map((link) => link.getAttribute('data-door'))),
        name
      ).toEqual(doors);
      const close = (await page.locator('[data-mock="close"]').boundingBox())!;
      const box = (await row.boundingBox())!;
      expect(box.y + box.height, `${name}: the row ends above the close`).toBeLessThanOrEqual(
        close.y
      );
      // One step of 48 px above the row and under it, never two stacked (a gap and a margin both set).
      const steps = await row.evaluate((element) => {
        let above = element.previousElementSibling;
        while (above && above.getBoundingClientRect().height === 0)
          above = above.previousElementSibling;
        const own = element.getBoundingClientRect();
        return above ? [own.top - above.getBoundingClientRect().bottom] : [];
      });
      for (const step of [...steps, close.y - (box.y + box.height)])
        expect(Math.round(step), `${name}: one step beside Keep going`).toBeLessThanOrEqual(48);
      const cells = await row.locator('li').evaluateAll((all) =>
        all.map((cell) => {
          const rect = cell.getBoundingClientRect();
          return { top: Math.round(rect.top), height: Math.round(rect.height) };
        })
      );
      if (width === 1440)
        expect(new Set(cells.map((cell) => cell.top)).size, `${name}: three across`).toBe(1);
      else {
        expect(cells[1].top, `${name}: one column`).toBeGreaterThan(cells[0].top);
        for (const cell of cells)
          expect(cell.height, `${name}: a door ends where its words end`).toBeLessThanOrEqual(210);
      }
    }
    await openTheYard(page, '/');
    await expect(page.locator('[data-mk="next"]')).toHaveCount(0);
  });

test('the doors read their counts from the page’s own reads, and a door carries the visit’s code', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const api = (await (await page.request.get('/api/recommendations')).json()) as { count: number };
  await answerBlog(page, [made('a-made-up-post', 'A made-up post', 0, { slides: 0 })]);
  await openTheYard(page, '/?view=blog&post=a-made-up-post&r=zzdoor');
  const door = page.locator('[data-mk="next"] [data-door="recommendations"]');
  await expect(door).toContainText(`${api.count} recommendations by name`);
  await expect(door).toHaveAttribute('href', /[?&]r=zzdoor/);
});
// #endregion keep-going
