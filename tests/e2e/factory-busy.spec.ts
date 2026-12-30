import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region factory-busy
/**
 * The In progress tag beside every link to the software factory (ADR: The software factory is a page of its own, the
 * addendum on the tag): on the home strip, on the collapsed rail's Factory icon with the words in its name, and at the
 * Factory row's end in the phone menu, while a lane building this site is at work and the reading is under three
 * minutes old. It moves nothing already drawn, the strip stays one line at 390 and at 360 with Check my work on the
 * first screen, and it is off for a reading with no such lane, a stale reading and a failed read. Every name here is
 * made up.
 */
const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();

function answer(theyardRunning: number, readingAt = at(0.5)) {
  return {
    view: {
      window: '7d',
      as_of: at(0),
      reading_at: readingAt,
      quiet: false,
      private_running: 0,
      theyard_running: theyardRunning,
      running: [],
      figures: { today: 0, week: 0, tests: 6100, stopped: 0 },
      cards: [],
      versions: 0,
      unlisted_today: 0,
      days: [],
      last_listed: null,
    },
    lane: null,
  };
}

/** Answers every factory read with the reading given, or a 500 for a failed read. */
async function serve(page: Page, reading: ReturnType<typeof answer> | 'fail') {
  await page.route('**/api/factory?**', (route) =>
    reading === 'fail' ? route.fulfill({ status: 500, body: '' }) : route.fulfill({ json: reading })
  );
}

const strip = (page: Page) => page.getByTestId('factory-busy-strip');
const railFactory = (page: Page) => page.getByRole('button', { name: /^Factory/ }).first();

test('a lane building the site lights the strip and the collapsed rail, and moves nothing', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await serve(page, answer(0));
  await openTheYard(page, '/');
  await expect(page.locator('[data-mock=home-strip]')).toBeVisible();
  const before = await page.locator('[data-mock=home-strip]').boundingBox();
  await page.unrouteAll();
  await serve(page, answer(1));
  await page.reload();
  await expect(strip(page)).toBeVisible();
  await expect(strip(page)).toHaveText('In progress');
  await expect(page.getByTestId('factory-busy-dot')).toHaveCount(1);
  await expect(railFactory(page)).toHaveAccessibleName('Factory, In progress');
  await expect(railFactory(page)).toHaveAttribute('title', 'Factory, In progress');
  const after = await page.locator('[data-mock=home-strip]').boundingBox();
  expect(after?.height).toBe(before?.height);
  expect(after?.width).toBe(before?.width);
  const sideways = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
  expect(sideways).toBeLessThanOrEqual(0);
});

test('no lane building the site, a stale reading or a failed read shows no tag anywhere', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  for (const reading of [answer(0), answer(2, at(4)), 'fail' as const]) {
    await page.unrouteAll();
    await serve(page, reading);
    await openTheYard(page, '/');
    await expect(page.locator('[data-mock=home-strip]')).toBeVisible();
    await expect(strip(page)).toBeHidden();
    await expect(page.getByTestId('factory-busy-dot')).toHaveCount(0);
    await expect(railFactory(page)).toHaveAccessibleName('Factory');
  }
});

test('at 390 the strip stays one line, Check my work stays on the first screen, and the phone menu says In progress', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await serve(page, answer(1));
  await openTheYard(page, '/');
  await expect(strip(page)).toBeVisible();
  const box = await page.locator('[data-mock=home-strip]').boundingBox();
  expect(box?.height).toBeLessThan(40);
  const check = page.getByRole('link', { name: /^Check my work in/ }).first();
  const bottom = await check.evaluate((node) => node.getBoundingClientRect().bottom);
  expect(bottom).toBeLessThanOrEqual(844);
  await page.getByRole('button', { name: 'Menu' }).click();
  const menu = page.getByRole('dialog', { name: 'Menu' });
  await expect(menu.getByTestId('factory-busy-row')).toHaveText('In progress');
  await expect(menu.getByRole('button', { name: /^Factory/ })).toContainText('In progress');
});

test('at 360 the strip stays one line both ways and Check my work stays on the first screen', async ({
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 844 });
  const heights: number[] = [];
  for (const running of [0, 1]) {
    await page.unrouteAll();
    await serve(page, answer(running));
    await openTheYard(page, '/');
    if (running) await expect(strip(page)).toBeVisible();
    else await expect(page.locator('[data-mock=home-strip]')).toContainText('See it');
    const box = await page.locator('[data-mock=home-strip]').boundingBox();
    heights.push(box?.height ?? 0);
    const check = page.getByRole('link', { name: /^Check my work in/ }).first();
    const bottom = await check.evaluate((node) => node.getBoundingClientRect().bottom);
    expect(bottom).toBeLessThanOrEqual(844);
  }
  expect(heights[0]).toBeLessThan(40);
  expect(heights[1]).toBe(heights[0]);
});

test('a reader who asked for less motion gets a still dot', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.setViewportSize({ width: 1440, height: 900 });
  await serve(page, answer(1));
  await openTheYard(page, '/');
  await expect(strip(page)).toBeVisible();
  const running = await strip(page)
    .locator('span')
    .first()
    .evaluate((dot) => dot.getAnimations().length);
  expect(running).toBe(0);
});
// #endregion factory-busy
