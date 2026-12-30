import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region factory
/**
 * The software factory (ADR: The software factory is a page of its own). The page draws from /api/factory, which the
 * browser asks every 30 seconds; the specs answer that read with a made-up reading (an example lane, example
 * versions) so what they hold does not move with the calendar, and one spec reads the real answer to hold the page to
 * it. No name here is a real lane's.
 */
const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();

const card = (n: number, over: Record<string, unknown> = {}) => ({
  key: `9.0.0.${n}`,
  title: `Example change ${n}`,
  area: n % 2 === 0 ? 'Speed' : 'Docs',
  note: null,
  state: 'live',
  version: `9.0.0.${n}`,
  landed_at: at(30 + n * 60),
  review: n % 3 === 0 ? 'not_reviewed' : 'reviewed',
  tests: 8000 + n,
  lines: 100 + n,
  live_seconds: 600 + n * 60,
  commit: null,
  metric: null,
  model: null,
  queued_at: null,
  started_at: null,
  finished_at: null,
  step: null,
  steps: null,
  attempt: 1,
  failed: [],
  ...over,
});

const running = {
  ...card(0),
  key: 'abc123def456',
  title: 'Example search page',
  area: 'Search',
  state: 'building',
  version: null,
  landed_at: null,
  review: null,
  tests: null,
  model: 'Claude Opus 5.5',
  started_at: at(112),
  step: 2,
  steps: 6,
};

function reading(lane: unknown = null) {
  const cards = [1, 2, 3, 4, 5, 6, 7].map((n) => card(n));
  return {
    view: {
      window: '7d',
      as_of: at(0),
      reading_at: at(0),
      quiet: false,
      private_running: 2,
      running: [running],
      figures: { today: 6, week: 30, tests: 8417, stopped: 2 },
      cards,
      versions: 30,
      unlisted_today: 3,
      days: [
        {
          date: '2026-12-29',
          label: 'Tuesday 29 December',
          shipped: 4,
          rows: cards.slice(0, 3).map((each) => ({
            key: each.key,
            version: each.version,
            title: each.title,
            at: each.landed_at,
            review: each.review,
            failed: [],
          })),
          unlisted: 1,
          stopped_unlisted: 0,
          stopped: 0,
        },
        {
          date: '2026-12-28',
          label: 'Monday 28 December',
          shipped: 2,
          rows: [],
          unlisted: 2,
          stopped_unlisted: 1,
          stopped: 1,
        },
      ],
      last_listed: cards[0],
    },
    lane,
  };
}

/** Every read of the factory answers the made-up reading; a ?lane= read answers its lane, or none. */
async function fakeTheFactory(page: Page) {
  await page.route('**/api/factory?**', async (route) => {
    const lane = new URL(route.request().url()).searchParams.get('lane');
    const found =
      lane === running.key
        ? running
        : lane === '9.0.0.2'
          ? card(2, {
              note: 'Example pages load faster.',
              metric: { unit: 'bytes', before: 2000, after: 1500 },
            })
          : null;
    await route.fulfill({ json: reading(found) });
  });
}

const noSidewaysScroll = (page: Page) =>
  page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);

test('at a desk the Live tab draws the band, the figures, six cards three across and the rail item', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fakeTheFactory(page);
  await openTheYard(page, '/?view=factory');
  const head = page.locator('[data-mock=factory-head]');
  await expect(head).toContainText('AI writes it. My gates decide what ships.');
  await expect(page.locator('[data-mock=factory-lede]')).toContainText(
    'A version reaches this site only when the gate passes it.'
  );
  const band = page.locator('[data-mock=factory-band]');
  await expect(band).toContainText('Example search page');
  await expect(band).toContainText('Building now');
  await expect(band).toContainText('step 2 of 6 of its plan');
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(6);
  await expect(page.locator('[data-mock=factory-stat] b')).toHaveText(['6', '30', '8,417', '2']);
  await expect(page.locator('[data-mock=factory-filters]')).toContainText('6 of 30 versions shown');
  await expect(page.locator('[data-mock=factory-private]')).toHaveText(
    '3 more versions shipped today that are not listed here.'
  );
  await expect(page.locator('button[title="Factory"][aria-current=page]')).toHaveCount(1);
  // Three across: the first three cards share a top.
  const tops = await page
    .locator('[data-mock=factory-card]')
    .evaluateAll((cards) =>
      cards.slice(0, 3).map((each) => Math.round(each.getBoundingClientRect().top))
    );
  expect(new Set(tops).size).toBe(1);
  expect(await noSidewaysScroll(page)).toBeLessThanOrEqual(0);
  // No percent and no countdown anywhere on the page: stages only.
  await expect(page.locator('main')).not.toContainText('%');
  // Every class a component names is one its sheet holds: none reads "undefined".
  await expect(page.locator('main [class*="undefined"]')).toHaveCount(0);
});

test('the filters search by version and title, and a card opens its version page', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fakeTheFactory(page);
  await openTheYard(page, '/?view=factory');
  await page.getByRole('searchbox', { name: 'Search versions and titles' }).fill('9.0.0.2');
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(1);
  await page.getByRole('searchbox', { name: 'Search versions and titles' }).fill('');
  await page.getByRole('combobox', { name: 'Status' }).selectOption('building');
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(1);
  await expect(page.locator('[data-mock=factory-card]')).toContainText('Example search page');
  await page.getByRole('combobox', { name: 'Status' }).selectOption('any');
  await page.getByRole('button', { name: 'Example change 2' }).click();
  await expect(page).toHaveURL(/view=factory&lane=9\.0\.0\.2/);
  await expect(page.locator('[data-mock=lane-stage]')).toHaveCount(4);
  await expect(page.locator('[data-mock=lane-panel]')).toContainText('9.0.0.2');
  await expect(page.getByRole('heading', { name: 'What changed' })).toBeVisible();
  await expect(page.locator('main')).toContainText('2,000 bytes');
  await expect(page.locator('main a[href*="changelog"]')).toHaveCount(0);
  await page.locator('[data-mock=lane-back]').click();
  await expect(page).toHaveURL(/view=factory$/);
  await expect(page.locator('[data-mock=factory-band]')).toBeVisible();
});

test('on a phone the cards follow the band, and the filters wait behind their button', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await fakeTheFactory(page);
  await openTheYard(page, '/?view=factory');
  const top = (mock: string) =>
    page.locator(`[data-mock=${mock}]`).evaluate((node) => node.getBoundingClientRect().top);
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(6);
  expect(await top('factory-band')).toBeLessThan(await top('factory-cards'));
  expect(await top('factory-cards')).toBeLessThan(await top('factory-how'));
  expect(await top('factory-stats')).toBeLessThan(await top('factory-keep'));
  await expect(page.locator('[data-mock=factory-filters]')).toBeHidden();
  await page.getByRole('button', { name: 'Filter and sort' }).click();
  await expect(page.locator('[data-mock=factory-filters]')).toBeVisible();
  expect(await noSidewaysScroll(page)).toBeLessThanOrEqual(0);
});

test('the History tab draws a card a day, its rows and its count lines, and moves its window', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fakeTheFactory(page);
  await openTheYard(page, '/?view=factory&tab=history');
  await expect(page.locator('[data-mock=factory-head]')).toContainText('What shipped');
  await expect(page.locator('[data-mock=factory-day]')).toHaveCount(2);
  await expect(page.locator('[data-mock=factory-row]')).toHaveCount(3);
  await expect(page.locator('[data-mock=factory-day]').nth(1)).toContainText(
    '1 gate run on unlisted work was stopped. Nothing shipped from it.'
  );
  await page.getByRole('link', { name: '30 days' }).click();
  await expect(page).toHaveURL(/tab=history&window=30d/);
  await page.getByRole('link', { name: 'Live', exact: true }).click();
  await expect(page).toHaveURL(/view=factory$/);
});

test("a running lane's page shows its stage, its plan and no percent; an unlisted key says it is not listed", async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fakeTheFactory(page);
  await openTheYard(page, `/?view=factory&lane=${running.key}`);
  const panel = page.locator('[data-mock=lane-panel]');
  await expect(panel).toContainText('Running for');
  await expect(panel).toContainText('step 2 of 6');
  await expect(panel).toContainText('1 of 4');
  await expect(page.locator('[data-mock=lane-gate]')).toHaveText('The gate');
  await expect(page.locator('main')).not.toContainText('%');
  await openTheYard(page, '/?view=factory&lane=0123456789ab');
  await expect(page.locator('main')).toContainText('This lane is not listed.');
});

test('the real answer names no lane, and the page draws every listed card it holds', async ({
  page,
}) => {
  const answer = await (await page.request.get('/api/factory?window=all')).json();
  expect(Array.isArray(answer.view.cards)).toBe(true);
  expect(JSON.stringify(answer)).not.toMatch(/"lane"\s*:\s*"[a-z]/);
  await page.setViewportSize({ width: 1440, height: 900 });
  await openTheYard(page, '/?view=factory');
  const week = await (await page.request.get('/api/factory?window=7d')).json();
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(
    Math.min(6, week.view.cards.length)
  );
  await expect(page.locator('[data-mock=factory-band]')).toBeVisible();
});

test('the home strip opens the factory, under Check my work at a desk and over it on a phone', async ({
  page,
}) => {
  await fakeTheFactory(page);
  for (const width of [1440, 390]) {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await openTheYard(page, '/');
    const strip = page.locator('[data-mock=home-strip]');
    await expect(strip).toContainText('My gates decide what ships');
    await expect(strip).toHaveAttribute('href', /view=factory/);
    const stripTop = await strip.evaluate((node) => node.getBoundingClientRect().top);
    const check = await page
      .locator('[data-mock=home-check]')
      .evaluate((node) => node.getBoundingClientRect().top);
    if (width === 390) {
      expect(stripTop).toBeLessThan(check);
      expect(check).toBeLessThan(800);
    } else expect(stripTop).toBeGreaterThan(check);
  }
  await strip(page).click();
  await expect(page).toHaveURL(/view=factory/);
  await expect(page.locator('[data-mock=factory-head]')).toBeVisible();
});

const strip = (page: Page) => page.locator('[data-mock=home-strip]');

test('the Live tab has no WCAG 2.1 AA violation', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await fakeTheFactory(page);
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(6);
  const result = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21aa'])
    .analyze();
  expect(result.violations.map((each) => `${each.id}: ${each.help}`)).toEqual([]);
});
// #endregion factory
