import { expect, test, type Page } from '@playwright/test';
import { ABOUT_STEPS, HOME_STEPS, PATH_LABEL } from '../../src/lib/pathSteps';
import { openTheYard } from './app';

// #region the numbered path on every sales page
/**
 * The numbered path on home, About and the recommendations (ADR: One layout on every page, decision 5), the review
 * route's own held in review.spec.ts. At a desk a bar at the top once the page's first screen has gone, past nine steps
 * naming only the current one, its moves reporting under the page's own prefix; on a phone a row over the dock where the
 * page has one and on the window's bottom edge where it has none. The steps come from the page's own list, and the
 * recommendations' from the groups /api/recommendations answers; none is typed here.
 */
type Groups = { groups: { key: string; title: string }[] };

const drawn = (steps: readonly { number: string; name: string }[]) =>
  steps.map((step) => `${step.number}${step.name}`);

/** Scrolls until the section with this id stands 70 px under the window's top. */
async function scrollTo(page: Page, id: string) {
  await page
    .locator(`[id="${id}"]`)
    .evaluate((section) =>
      window.scrollTo(0, section.getBoundingClientRect().top + window.scrollY - 70)
    );
}

test('at 1440 the home page’s path names its eleven steps, only the current one by name, and goes where it says', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await openTheYard(page, '/');
  const bar = page.locator('[data-mk="pathbar"]');
  await expect(bar).toHaveCount(1);
  await expect(bar).toHaveAttribute('aria-label', PATH_LABEL);
  await expect(bar).toHaveAttribute('data-compact', '');
  await expect(bar.locator('[data-mock="path-step"]')).toHaveText(drawn(HOME_STEPS));
  await expect(bar).toBeHidden();
  await scrollTo(page, 'strengths');
  await expect(bar).toBeInViewport();
  await expect(bar.locator('[aria-current="true"]')).toHaveText('02Strengths');
  // Past nine steps the others carry only their number.
  await expect(bar.locator('[aria-current="false"] span').first()).toBeHidden();
  await expect(bar.locator('[aria-current="true"] span')).toBeVisible();
  await expect(bar.locator('[data-action="landing.book"]')).toBeVisible();
  await expect(bar.locator('[data-action="landing.resume"]')).toBeVisible();
  await bar.locator('[data-mock="path-step"]').nth(6).click();
  await expect(page.locator('#tech-stack')).toBeInViewport();
  await expect(bar.locator('[aria-current="true"]')).toHaveText('07Tech stack');
  await expect(page).toHaveURL(/\/(?!.*#)/);
});

test('at 1440 About’s path names every step and its moves report as About’s', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await openTheYard(page, '/?view=about');
  const bar = page.locator('[data-mk="pathbar"]');
  await expect(bar.locator('[data-mock="path-step"]')).toHaveText(drawn(ABOUT_STEPS));
  await expect(bar).not.toHaveAttribute('data-compact');
  await scrollTo(page, 'the-work');
  await expect(bar).toBeInViewport();
  await expect(bar.locator('[aria-current="true"]')).toHaveText('03The work');
  await expect(bar.locator('[data-action="about.book"]')).toBeVisible();
});

test('at 1280 by 800 the recommendations’ path is their groups, Keep going and Talk, and On this page follows below it, never under it', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  const api = (await (await page.request.get('/api/recommendations')).json()) as Groups;
  await openTheYard(page, '/?view=recommendations');
  const bar = page.locator('[data-mk="pathbar"]');
  const steps = [...api.groups.map((group) => group.title), 'Keep going', 'Talk'].map(
    (name, index) => ({
      number: String(index + 1).padStart(2, '0'),
      name,
    })
  );
  await expect(bar.locator('[data-mock="path-step"]')).toHaveText(drawn(steps));
  await scrollTo(page, `group-${api.groups[1].key}`);
  await expect(bar).toBeInViewport();
  const side = page.locator('[data-mk="recs-side"]');
  await expect(side).toBeInViewport();
  const barBox = (await bar.boundingBox())!;
  const sideBox = (await side.boundingBox())!;
  expect(sideBox.y, 'the side’s top is at or below the bar’s bottom').toBeGreaterThanOrEqual(
    barBox.y + barBox.height - 0.5
  );
});

for (const width of [1280, 1440]) {
  test(`at ${width} On this page follows the reader only beside the groups: at the page’s foot it ends above Keep going`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 });
    await openTheYard(page, '/?view=recommendations');
    const side = page.locator('[data-mk="recs-side"]');
    const onward = page.locator('[data-mk="next"]');
    await expect(onward).toHaveCount(1);
    for (const at of ['group-outside', 'keep-going', 'talk']) {
      await scrollTo(page, at);
      const sideBox = (await side.boundingBox())!;
      const onwardBox = (await onward.boundingBox())!;
      expect(
        sideBox.y + sideBox.height,
        `${at}: the side’s bottom is above Keep going’s top`
      ).toBeLessThanOrEqual(onwardBox.y + 0.5);
    }
  });
}

// On a phone: a page with a dock carries the row on the dock's top, a page without one on the window's bottom edge.
const PHONE = [
  { path: '/', id: 'strengths', dock: true },
  { path: '/?view=review', id: 'the-work', dock: true },
  { path: '/?view=about', id: 'the-work', dock: false },
  { path: '/?view=recommendations', id: 'group-team', dock: false },
];
for (const { path, id, dock } of PHONE)
  test(`at 390 by 844 the path row on ${path} sits ${dock ? 'on the dock' : 'on the window’s bottom edge'}`, async ({
    page,
  }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await openTheYard(page, path);
    if (path.includes('recommendations')) {
      const api = (await (await page.request.get('/api/recommendations')).json()) as Groups;
      await scrollTo(page, `group-${api.groups[1].key}`);
    } else await scrollTo(page, id);
    const row = page.locator('[data-mk="pathdock"]');
    await expect(row).toBeVisible();
    await expect(row).toBeInViewport();
    // The suite reads as a reader who asked for less motion, so the row stands where it stops (playwright.config.ts).
    const box = (await row.boundingBox())!;
    if (dock) {
      const bar = page.getByTestId('review-dock');
      await expect(bar).toHaveAttribute('data-on', 'true');
      const top = (await bar.boundingBox())!.y;
      expect(
        Math.abs(box.y + box.height - top),
        'the row’s bottom is the dock’s top'
      ).toBeLessThanOrEqual(1);
    } else {
      await expect(row).toHaveAttribute('data-alone', '');
      expect(
        Math.abs(box.y + box.height - 844),
        'the row’s bottom is the window’s bottom'
      ).toBeLessThanOrEqual(1);
    }
  });
// #endregion
