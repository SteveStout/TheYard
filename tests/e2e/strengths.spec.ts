import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

/**
 * The Strengths section (ADR-142, the addendum on Strengths), as the strengths1201 picture draws it: the same ten on
 * home and the review route right after 01 Verified as 02, and on About right after the page head as 01, every later
 * number moved up by one; five across at a desk and one on a phone with no sideways scroll; the card on Verified's
 * edges; a door to a case card on the review route scrolling to it in place; and the review route's path, nine steps
 * on one row at every desk width the picture was drawn at.
 */

/** The lede, word for word from the picture (strengths.ts holds it, but it reads the build's facts, which a spec cannot import). */
const STRENGTHS_LEDE =
  'Ten strengths, each with the proof beside it. The numbers match my resume and LinkedIn, and the live ones are read from this site as you look.';

const POSTS = [
  made('a-made-up-newest-post', 'A made-up newest post', 1),
  made('a-made-up-second-post', 'A made-up second post', 3),
  made('a-made-up-third-post', 'A made-up third post', 6),
];

const PAGES = [
  {
    name: 'home',
    address: '/',
    number: '02',
    before: '[data-mock="verified"]',
    after: '[data-mock="gate-card"]',
    numbers: 11,
  },
  {
    name: 'the review route',
    address: '/?view=review',
    number: '02',
    before: '[data-mock="verified"]',
    after: '#the-work',
    // Ten since Keep going (ADR: One layout on every page, decision 6).
    numbers: 10,
  },
  {
    name: 'About',
    address: '/?view=about',
    number: '01',
    before: '[data-mock="page-head"]',
    after: '[aria-labelledby="about-lead-title"]',
    numbers: 6,
  },
] as const;

const NAMES = [
  'Simplifies messy systems',
  'Builds people up',
  'Owns decisions',
  'Keeps AI-written code honest',
  'Keeps production alive',
  'Marries dev and infrastructure',
  'Designs data that holds up',
  'Resourceful',
  'Takes ideas to production',
  'Writes clearly',
];

/** How many distinct left edges the grid's items sit at: its columns. */
async function columns(page: Page): Promise<number> {
  return page
    .locator('[data-mock="strength"]')
    .evaluateAll(
      (all) => new Set(all.map((item) => Math.round(item.getBoundingClientRect().left))).size
    );
}

for (const width of [390, 1440]) {
  for (const each of PAGES) {
    test(`${each.name} draws Strengths once as ${each.number}, in its place, at ${width}`, async ({
      page,
    }) => {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
      await answerBlog(page, POSTS);
      await openTheYard(page, each.address);
      const section = page.locator('[data-mock="strengths"]');
      await expect(section).toHaveCount(1);
      await expect(section).toHaveAttribute('id', 'strengths');
      await expect(section.locator('h2')).toHaveText(new RegExp(`^${each.number}\\s*Strengths$`));
      await expect(section.locator('[data-mock="strengths-lede"]')).toHaveText(STRENGTHS_LEDE);
      await expect(section.locator('[data-mock="strength-name"]')).toHaveText(NAMES);
      await expect(section.locator('[data-mock="strength-n"]')).toHaveText(
        NAMES.map((_, index) => String(index + 1).padStart(2, '0'))
      );
      // The blog's count is read, the page's own answer: three made-up posts.
      await expect(
        section.locator('[data-strength="writing"] [data-mock="strength-proof"]')
      ).toHaveText('3 posts on real engineering problems, in plain words.');
      await expect(
        section.locator('[data-strength="production"] [data-mock="strength-proof"]')
      ).toContainText('first three years');
      // The page's numbers run 01 on with no gap, Strengths' among them.
      // About's later sections arrive after its document does, so the badges are waited for, never read once.
      await expect(page.locator('[data-mock="section-num"]')).toHaveText(
        Array.from({ length: each.numbers }, (_, index) => String(index + 1).padStart(2, '0'))
      );
      // In its place: after the block before it, before the block after it.
      const before = (await page.locator(each.before).first().boundingBox())!;
      const own = (await section.boundingBox())!;
      const after = (await page.locator(each.after).first().boundingBox())!;
      expect(own.y, 'under the block before it').toBeGreaterThan(before.y);
      expect(after.y, 'over the block after it').toBeGreaterThan(own.y);
      // Five across at a desk, one on a phone, and nothing wider than the window.
      expect(await columns(page)).toBe(width === 390 ? 1 : 5);
      const sideways = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth
      );
      expect(sideways, 'no sideways scroll').toBeLessThanOrEqual(0);
      // On a phone every door is a full touch target.
      if (width === 390)
        for (const door of await section.locator('[data-mock="strength-door"]').all())
          expect((await door.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    });
  }
}

for (const each of PAGES.slice(0, 2))
  test(`${each.name}'s Strengths card keeps 01 Verified's edges at 1440`, async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await answerBlog(page, POSTS);
    await openTheYard(page, each.address);
    const card = (await page.locator('[data-mock="strengths-card"]').boundingBox())!;
    const verified = (await page.locator('[data-mock="verified-card"]').boundingBox())!;
    expect(Math.abs(card.x - verified.x)).toBeLessThanOrEqual(2);
    expect(Math.abs(card.x + card.width - (verified.x + verified.width))).toBeLessThanOrEqual(2);
  });

test("on the review route a door to Conway's case card scrolls to it in place, keeping the page", async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=review');
  let loads = 0;
  page.on('load', () => (loads += 1));
  const door = page.locator('[data-strength="production"] [data-mock="strength-door"]');
  await expect(door).toHaveAttribute('href', '/?view=review#case-conway');
  await door.click();
  await expect(page.locator('#case-conway')).toBeInViewport();
  await expect(page).toHaveURL(/[?&]view=review(?!.*#)/);
  expect(loads).toBe(0);
});

// Ten steps since Keep going (ADR: One layout on every page, decision 5): past nine the bar names only the current
// step at every width, so the ten still fit one row beside the two moves.
for (const width of [1440, 1568, 1920])
  test(`at ${width} the review route's path holds its ten steps on one row, naming only the current one`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 });
    await answerBlog(page, POSTS);
    await openTheYard(page, '/?view=review');
    await page
      .getByTestId('review-path')
      .evaluate((section) =>
        window.scrollTo(0, section.getBoundingClientRect().top + window.scrollY - 70)
      );
    const bar = page.locator('[data-mock="pathbar"]');
    await expect(bar).toBeInViewport();
    const steps = bar.locator('[data-mock="path-step"]');
    await expect(steps).toHaveCount(10);
    await expect(bar).toHaveAttribute('data-compact', '');
    await expect(steps.nth(1)).toHaveText('02Strengths');
    await expect(bar.locator('[aria-current="true"]')).toHaveText('04Three questions');
    await expect(bar.locator('[aria-current="true"] span')).toBeVisible();
    await expect(steps.nth(1).locator('span')).toBeHidden();
    const tops = await steps.evaluateAll((all) =>
      all.map((step) => Math.round(step.getBoundingClientRect().top))
    );
    expect(Math.max(...tops) - Math.min(...tops), 'one row').toBeLessThanOrEqual(2);
    const last = (await steps.nth(9).boundingBox())!;
    const moves = (await bar.locator('.op-pathbar-moves').boundingBox())!;
    expect(last.x + last.width, 'the steps end before the moves start').toBeLessThanOrEqual(
      moves.x
    );
  });
