import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { fadedContent, quietWordsOnTheBareGround } from './glass';

// #region recommendations
/**
 * The recommendations page (ADR: The recommendations have a page): at a desk's width and a phone's it shows every
 * name the API answers, each linked to the profile the API gives, grouped as the API groups them, with no sideways
 * scroll and no WCAG 2.1 AA violation; a tagged link reports under its own path; its short door keeps the code.
 * Every count and name is read from /api/recommendations in the test, never typed.
 */
type Answer = {
  count: number;
  recommendations: { name: string; profile: string }[];
  groups: { key: string; names: string[] }[];
};

async function answer(page: Page): Promise<Answer> {
  return (await (await page.request.get('/api/recommendations')).json()) as Answer;
}

for (const width of [1280, 390]) {
  test(`at ${width} the page shows every recommendation the API answers, grouped as it groups them`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    const api = await answer(page);
    await openTheYard(page, '/?view=recommendations');
    const view = page.getByTestId('recommendations-page');
    await expect(view).toHaveAttribute('data-state', 'ready');
    await expect(view.getByRole('heading', { level: 1 })).toHaveText(
      `${api.count} people who worked with Steven`
    );
    const cards = view.getByTestId('recommendation-card');
    await expect(cards).toHaveCount(api.recommendations.length);
    for (const entry of api.recommendations) {
      await expect(
        view.getByRole('link', { name: entry.name, exact: true }).first()
      ).toHaveAttribute('href', entry.profile);
    }
    for (const group of api.groups) {
      await expect(
        view.locator(`section[aria-labelledby="group-${group.key}-title"]`)
      ).toBeVisible();
    }
    // Every name stays in the page, folded under its title on a phone (I10).
    await expect(
      view
        .getByRole('navigation', { name: 'On this page' })
        .getByRole('link', { includeHidden: true })
    ).toHaveCount(api.recommendations.length);
    const sideways = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth
    );
    expect(sideways).toBeLessThanOrEqual(0);
    expect(await fadedContent(page)).toEqual([]);
    expect(await quietWordsOnTheBareGround(page)).toEqual([]);
    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
      .analyze();
    expect(results.violations.map((v) => v.id)).toEqual([]);
  });
}

test('a tagged link that opens the page reports its open under /recommendations', async ({
  page,
}) => {
  const reports: string[] = [];
  await page.route('**/api/links/open**', async (route) => {
    reports.push(route.request().url());
    await route.fulfill({ status: 204 });
  });
  await openTheYard(page, '/?view=recommendations&r=zzrec1');
  await expect.poll(() => reports.length).toBe(1);
  expect(new URL(reports[0]).searchParams.get('path')).toBe('/recommendations');
  await expect(page).toHaveURL(/\?view=recommendations/);
});

test('the short door /recommendations is a permanent redirect that keeps the code', async ({
  request,
}) => {
  const response = await request.get('/recommendations?r=zzrec1', { maxRedirects: 0 });
  expect(response.status()).toBe(301);
  expect(response.headers()['location']).toBe('/?view=recommendations&r=zzrec1');
});
test('the names fold under their title on a phone and stand open on a desk; each group head carries its count as a badge', async ({
  page,
}) => {
  const api = await answer(page);
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/?view=recommendations');
  const view = page.getByTestId('recommendations-page');
  await expect(view).toHaveAttribute('data-state', 'ready');
  const toggle = view.locator('[data-mock="names-toggle"]');
  const names = view.locator('[data-mock="names-list"]');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await expect(names).toBeHidden();
  await expect(names.locator('a')).toHaveCount(api.recommendations.length);
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-expanded', 'true');
  await expect(names).toBeVisible();
  // A writer's name is a thumb's height on a phone.
  const name = view.getByTestId('recommendation-card').first().locator('h3 a');
  expect((await name.boundingBox())!.height).toBeGreaterThanOrEqual(24);
  // Each group's head: its words, then its count in a badge of its own.
  const badges = view.locator('h2 [data-mock="group-count"]');
  await expect(badges).toHaveCount(api.groups.length);
  for (const [index, group] of api.groups.entries())
    await expect(badges.nth(index)).toHaveText(String(group.names.length));

  await page.setViewportSize({ width: 1280, height: 900 });
  await openTheYard(page, '/?view=recommendations');
  await expect(view).toHaveAttribute('data-state', 'ready');
  await expect(names).toBeVisible();
  await expect(names.getByRole('link')).toHaveCount(api.recommendations.length);
  expect((await toggle.boundingBox())!.height).toBeLessThanOrEqual(60);
});

// One grid (ADR: One layout on every page, decisions 3 and 4): from 1280 the head, the tiles and the groups stand in
// the page head's main column, On this page is its 344 px side 32 px beside it, the groups are numbered from 01 in the
// API's order and the close takes the next number; the senior group's line says "the people he led".
test('at 1440 the recommendations take the page head grid, numbered groups and a numbered close', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const api = await answer(page);
  await openTheYard(page, '/?view=recommendations');
  const view = page.getByTestId('recommendations-page');
  await expect(view).toHaveAttribute('data-state', 'ready');
  const box = async (hook: string) => (await view.locator(`[data-mk="${hook}"]`).boundingBox())!;
  const [head, tiles, list, side] = [
    await box('recs-head'),
    await box('recs-tiles'),
    await box('recs-list'),
    await box('recs-side'),
  ];
  for (const part of [head, tiles]) {
    expect(Math.abs(part.x - list.x)).toBeLessThanOrEqual(2);
    expect(Math.abs(part.x + part.width - (list.x + list.width))).toBeLessThanOrEqual(2);
  }
  expect(Math.round(list.width)).toBe(810);
  expect(Math.round(side.width)).toBe(344);
  expect(Math.round(side.x - (list.x + list.width))).toBe(32);
  expect(side.y).toBeLessThanOrEqual(head.y + 1);
  const numbers = api.groups.map((_, index) => String(index + 1).padStart(2, '0'));
  // Keep going takes the next number and the close the one after it (ADR: One layout on every page, decision 6).
  await expect(view.locator('[data-mock="section-num"]')).toHaveText([
    ...numbers,
    String(api.groups.length + 1).padStart(2, '0'),
    String(api.groups.length + 2).padStart(2, '0'),
  ]);
  if (api.groups.some((group) => group.key === 'led'))
    await expect(view.locator('section[aria-labelledby="group-led-title"] header')).toContainText(
      'The view from the people he led,'
    );
});
// #endregion recommendations
