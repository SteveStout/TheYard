import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region factory-poll
/**
 * How the software factory page asks again (ADR: The software factory is a page of its own): every 30 seconds while
 * its tab is in view, never while it is hidden, once more as it comes back, and once a minute for the home strip and
 * the In progress tags together. A History row opens its lane, and the lane page fits a phone. The page's clock is
 * Playwright's, so the 30 seconds pass at once. Every name here is made up.
 */
const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();

const shipped = {
  key: '9.2.0.1',
  title: 'Example history row',
  area: 'Blog',
  note: 'Example posts open faster.',
  state: 'live',
  version: '9.2.0.1',
  landed_at: at(30),
  review: 'reviewed',
  tests: 6100,
  lines: 80,
  live_seconds: 720,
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
};

function answer(lane: unknown) {
  return {
    view: {
      window: '7d',
      as_of: at(0),
      reading_at: at(0),
      quiet: false,
      private_running: 0,
      running: [],
      figures: { today: 1, week: 1, tests: 6100, stopped: 0 },
      cards: [shipped],
      versions: 1,
      unlisted_today: 0,
      days: [
        {
          date: '2026-12-29',
          label: 'Tuesday 29 December',
          shipped: 1,
          rows: [
            {
              key: shipped.key,
              version: shipped.version,
              title: shipped.title,
              at: shipped.landed_at,
              review: 'reviewed',
              failed: [],
            },
          ],
          unlisted: 0,
          stopped_unlisted: 0,
          stopped: 0,
        },
      ],
      last_listed: shipped,
    },
    lane,
  };
}

/** Answers every factory read and counts them. */
async function counted(page: Page) {
  const asked: string[] = [];
  await page.route('**/api/factory?**', async (route) => {
    const url = new URL(route.request().url());
    asked.push(url.search);
    await route.fulfill({ json: answer(url.searchParams.get('lane') ? shipped : null) });
  });
  return asked;
}

/** Tells the page its tab is hidden, or in view again. */
const setHidden = (page: Page, hidden: boolean) =>
  page.evaluate((hide) => {
    Object.defineProperty(document, 'visibilityState', {
      configurable: true,
      get: () => (hide ? 'hidden' : 'visible'),
    });
    document.dispatchEvent(new Event('visibilitychange'));
  }, hidden);

test.beforeEach(async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
});

test('an open page asks again every 30 seconds while its tab is in view', async ({ page }) => {
  await page.clock.install();
  const asked = await counted(page);
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(1);
  const first = asked.length;
  await page.clock.runFor(30_500);
  await expect.poll(() => asked.length).toBe(first + 1);
  await page.clock.runFor(30_500);
  await expect.poll(() => asked.length).toBe(first + 2);
  expect(asked.every((search) => search.includes('window=7d'))).toBe(true);
});

test('a hidden tab stops asking, and asks once as it comes back into view', async ({ page }) => {
  await page.clock.install();
  const asked = await counted(page);
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(1);
  await setHidden(page, true);
  const hidden = asked.length;
  await page.clock.runFor(95_000);
  expect(asked.length).toBe(hidden);
  await setHidden(page, false);
  await expect.poll(() => asked.length).toBe(hidden + 1);
});

test('the home strip and the In progress tags share one read a minute, never more', async ({
  page,
}) => {
  await page.clock.install();
  const asked = await counted(page);
  await openTheYard(page, '/');
  await expect(page.locator('[data-mock=home-strip]')).toContainText('Last shipped 9.2.0.1');
  const first = asked.length;
  expect(first).toBe(1);
  await page.clock.runFor(30_000);
  expect(asked.length).toBe(first);
  await page.clock.runFor(65_000);
  await expect.poll(() => asked.length).toBe(first + 1);
  await setHidden(page, true);
  await page.clock.runFor(125_000);
  expect(asked.length).toBe(first + 1);
});

test('a History row opens its lane and the window it was read in stays in the address', async ({
  page,
}) => {
  const asked = await counted(page);
  await openTheYard(page, '/?view=factory&tab=history&window=all');
  await expect.poll(() => asked.some((search) => search.includes('window=all'))).toBe(true);
  await page.locator('[data-mock=factory-row]').first().click();
  await expect(page).toHaveURL(/lane=9\.2\.0\.1/);
  await expect(page.locator('main')).toContainText('Example posts open faster.');
  await page.goBack();
  await expect(page).toHaveURL(/tab=history&window=all/);
  await expect(page.locator('[data-mock=factory-day]')).toHaveCount(1);
});

test('a lane page fits a phone, its panel over its stages', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await counted(page);
  await openTheYard(page, '/?view=factory&lane=9.2.0.1');
  await expect(page.locator('[data-mock=lane-stage]')).toHaveCount(4);
  const top = (mock: string) =>
    page.locator(`[data-mock=${mock}]`).evaluate((node) => node.getBoundingClientRect().top);
  expect(await top('lane-panel')).toBeLessThan(await top('lane-stages'));
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - window.innerWidth
  );
  expect(sideways).toBeLessThanOrEqual(0);
});

test('the tabs are links a keyboard reaches, and the one shown is marked', async ({ page }) => {
  await counted(page);
  await openTheYard(page, '/?view=factory');
  const tabs = page.locator('[data-mock=factory-tabs]').first();
  await expect(tabs.getByRole('link', { name: 'Live', exact: true })).toHaveAttribute(
    'aria-current',
    'page'
  );
  await tabs.getByRole('link', { name: 'History' }).focus();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/tab=history/);
  await expect(
    page.locator('[data-mock=factory-tabs]').first().getByRole('link', { name: 'History' })
  ).toHaveAttribute('aria-current', 'page');
});
// #endregion factory-poll
