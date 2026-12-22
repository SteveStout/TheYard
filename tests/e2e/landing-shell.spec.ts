import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made, postAnswer } from './blogFake';
import { AI_TEAMS } from '../../src/lib/aiTeams';
import { HELLO } from '../../src/lib/hello';
import { VERDICT } from '../../src/lib/reviewVerdict';
import { VOICES } from '../../src/lib/voices';

/**
 * The six landing views share the review route's shell (ADR-142, the addendum on the landing views): the rail opens
 * closed, the band is the live sentence and the box is the review route's. Every other view opens with the rail closed
 * in the same box too, and keeps the store toggle (ADR: One layout on every page). These hold what a returning visitor keeps,
 * what the About page puts on a phone's first screen, the blog's bylines, and a post whose code has one long line.
 * The blog's reads are the test's own stand-ins (blogFake.ts); nothing here reads or writes a real store (RULE 79).
 */

const POSTS = [
  made('newest-post', 'The newest post', 1, { topics: ['dotnet'] }),
  made('older-post', 'An older post', 3, { topics: ['azure'] }),
];

/** A fresh visitor: no rail choice kept. */
const fresh = (page: Page) => page.addInitScript(() => localStorage.removeItem('theyard.rail'));

test('every landing view opens with the rail closed and the live band, and the inventory keeps the store toggle', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fresh(page);
  await answerBlog(page, POSTS);
  for (const path of [
    '/',
    '/?view=review',
    '/?view=about',
    '/?view=blog',
    '/?view=recommendations',
  ]) {
    await openTheYard(page, path);
    await expect(page.locator('[data-rail]').first(), path).toHaveAttribute(
      'data-rail',
      'collapsed'
    );
    await expect(page.getByTestId('store-bar'), path).toHaveAttribute('data-state', 'review');
    await expect(page.locator('main'), path).toHaveAttribute('data-landing', '');
  }
  await openTheYard(page, '/?view=inventory');
  await expect(page.locator('main')).not.toHaveAttribute('data-landing', '');
  await expect(page.getByTestId('store-bar')).not.toHaveAttribute('data-state', 'review');
});

/** The id of a vehicle the list answers, read from the API, never typed. */
async function aVehicle(page: Page): Promise<string> {
  const answer = (await (await page.request.get('/api/vehicles?limit=1')).json()) as {
    vehicles?: { id: string }[];
  };
  return answer.vehicles?.[0]?.id ?? '';
}

// Every view, not only the landing ones (ADR: One layout on every page, decision 2): the rail starts closed and the
// page takes the landing views' one column, so a press from a landing page moves nothing; the store toggle keeps its
// place over every view that is not a landing view.
test('every other view opens with the rail closed, in the landing views’ column, with the store toggle', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fresh(page);
  await openTheYard(page, '/?view=review');
  const column = (await page.locator('main').boundingBox())!;
  const vehicle = await aVehicle(page);
  expect(vehicle, 'the list answers a vehicle').not.toBe('');
  for (const path of [
    '/?view=stack',
    '/?view=inventory',
    '/?view=admin',
    '/?view=account',
    `/?vehicle=${vehicle}`,
  ]) {
    await openTheYard(page, path);
    await expect(page.getByTestId('side-rail'), path).toHaveAttribute('data-collapsed', 'true');
    await expect(page.getByTestId('store-bar'), path).not.toHaveAttribute('data-state', 'review');
    const box = (await page.locator('main').boundingBox())!;
    expect(Math.round(box.x), `${path}: the column's left edge`).toBe(Math.round(column.x));
    expect(Math.round(box.width), `${path}: the column's width`).toBe(Math.round(column.width));
  }
});

test('a returning visitor who opened the rail keeps it open on a landing view', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  // A fresh context keeps no rail choice; no init script clears it, so the choice made below survives the next visit.
  await openTheYard(page, '/?view=about');
  const rail = page.getByTestId('side-rail');
  await expect(rail).toHaveAttribute('data-collapsed', 'true');
  await rail.getByRole('button', { name: 'Expand the sidebar' }).click();
  await expect(rail).toHaveAttribute('data-collapsed', 'false');
  // The choice is the visitor's own (useRail, ADR-013): kept between visits, on every landing view.
  await page.goto('/?view=recommendations');
  await expect(page.getByTestId('side-rail')).toHaveAttribute('data-collapsed', 'false');
});

test('Admin is reachable from the closed rail on a landing view', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fresh(page);
  await openTheYard(page, '/?view=about');
  const rail = page.getByTestId('side-rail');
  await expect(rail).toHaveAttribute('data-collapsed', 'true');
  await rail
    .getByRole('button', { name: /^Admin/ })
    .first()
    .click();
  await expect(page).toHaveURL(/view=admin/);
});

test("About's first screen on a phone shows his photo, straight after the title", async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/?view=about');
  const photo = page.locator('[data-mock="hero-photo"]');
  await expect(photo).toBeVisible();
  const title = (await page.locator('main h1').boundingBox())!;
  const box = (await photo.boundingBox())!;
  expect(box.y).toBeGreaterThan(title.y);
  expect(box.y).toBeLessThan(844);
});

test("the blog's first post byline is his photo, never the initials", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=blog');
  const byline = page.getByTestId('blog-post').first().locator('header img');
  await expect(byline).toHaveAttribute('src', /steve/);
  await expect(page.getByTestId('blog-post').first().locator('header')).not.toContainText(/^SS/);
});

for (const width of [390, 1440]) {
  test(`a post with one long code line scrolls inside its own box, never the page, at ${width}`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 });
    await answerBlog(page, POSTS);
    // The post's body as the API draws a fenced block on save: one unbroken line far wider than any phone.
    const line = `az webapp config container set --name app-${'x'.repeat(240)} --docker-custom-image-name image`;
    await page.route(/\/api\/blog\/posts\/newest-post(\?.*)?$/, async (route) => {
      const post = postAnswer(POSTS, 'newest-post')!;
      await route.fulfill({
        json: {
          ...post,
          body_html: `<p>The setting.</p>\n<pre><code>${line}</code></pre>\n<p>After it.</p>\n`,
        },
      });
    });
    await openTheYard(page, '/?view=blog&post=newest-post');
    await expect(page.locator('main h1')).toHaveText('The newest post');
    await expect(page.locator('main h1')).toHaveCount(1);
    const pre = page.getByTestId('blog-post-body').locator('pre');
    await expect(pre).toBeVisible();
    const sizes = await page.evaluate(() => ({
      page: document.documentElement.scrollWidth,
      window: window.innerWidth,
    }));
    expect(sizes.page).toBeLessThanOrEqual(sizes.window);
    const own = await pre.evaluate((element) => ({
      scroll: element.scrollWidth,
      client: element.clientWidth,
      overflow: getComputedStyle(element).overflowX,
    }));
    expect(own.scroll).toBeGreaterThan(own.client);
    expect(['auto', 'scroll']).toContain(own.overflow);
  });
}

// The home page's head (profileaudit1127, H1 to H6; ADR-082 and ADR-142, the addenda on the head with his face): his face
// and the review route's claim first, two colleagues beside them, and yesterday's first screen whole as the gate card.
for (const width of [390, 1440]) {
  test(`the home head opens with his face and the claim, and the gate card keeps the hook under it, at ${width}`, async ({
    page,
  }) => {
    const screen = width === 390 ? 844 : 900;
    await page.setViewportSize({ width, height: screen });
    await answerBlog(page, POSTS);
    await openTheYard(page, '/');
    // One h1, the review route's claim; the hook's sentence is the gate card's h2.
    await expect(page.locator('main h1')).toHaveCount(1);
    await expect(page.locator('main h1')).toHaveText(VERDICT.title.join(' '));
    const gate = page.locator('[data-mock="gate-card"]');
    await expect(gate.locator('h2')).toHaveText('Built with AI. Gated so quality never slides.');
    await expect(gate.locator('svg').first()).toBeVisible();
    await expect(gate.getByTestId('landing-moves')).toHaveCount(0);
    // His photo, round and never past 132 px, and the primary button, both on the first screen.
    const hello = page.locator('[data-mock="hello"]');
    await expect(hello).toContainText(`${HELLO.greeting} ${HELLO.line}`);
    const photo = (await hello.locator('img').boundingBox())!;
    expect(photo.width).toBeLessThanOrEqual(132);
    expect(Math.abs(photo.width - photo.height)).toBeLessThanOrEqual(1);
    expect(photo.y + photo.height).toBeLessThanOrEqual(screen);
    const primary = (await page.getByTestId('landing-primary').boundingBox())!;
    expect(primary.y + primary.height).toBeLessThanOrEqual(screen);
    // At a desk the whole head, side included, ends on the first screen: the identity1210 redraw's four moves at 828.
    if (width === 1440) {
      const head = (await page.getByTestId('landing-head').boundingBox())!;
      expect(head.y + head.height).toBeLessThan(screen);
    }
    // The head names its two, What colleagues say its four, and nobody is in both.
    const side = page.locator('[data-mock="hero-side"]');
    await expect(side.getByTestId('landing-lead-quote')).toContainText(VOICES.hero[0]);
    await expect(side.locator('[data-mock="hero-voice"]')).toHaveAttribute(
      'data-name',
      VOICES.hero[1]
    );
    const voices = page.getByTestId('landing-voices').getByTestId('voice');
    await expect(voices).toHaveCount(4);
    for (const name of await voices.evaluateAll((all) =>
      all.map((a) => a.getAttribute('data-name'))
    ))
      expect(VOICES.hero as readonly (string | null)[]).not.toContain(name);
  });

  test(`Where teams are heading is the home page's 04, drawn once after Start here, its door opening Built with AI, at ${width}`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await answerBlog(page, POSTS);
    await openTheYard(page, '/');
    const section = page.locator('#ai-teams');
    await expect(section).toHaveCount(1);
    await expect(section).toHaveAttribute('data-testid', 'landing-ai-teams');
    await expect(section.locator('[data-mock="section-num"]')).toHaveText('04');
    await expect(section.locator('h3')).toHaveText(AI_TEAMS.heading);
    const start = (await page.getByTestId('landing-start').boundingBox())!;
    const own = (await section.boundingBox())!;
    const posts = (await page.getByTestId('landing-latest').boundingBox())!;
    expect(own.y).toBeGreaterThan(start.y);
    expect(posts.y).toBeGreaterThan(own.y);
    await section.locator('a.op-door').click();
    await expect(page).toHaveURL(/[?&]doc=built-with-ai/);
    await expect(page.getByRole('dialog')).toBeVisible();
  });
}
