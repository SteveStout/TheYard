import { expect, test } from '@playwright/test';
import { openTheYard, openWithTheRail } from './app';

/**
 * The inventory grid sizes itself to the box it is in, not to the window.
 *
 * <para>A media query at 1024 gave three columns the moment the docked rail
 * appeared, which is exactly when the grid lost 270 pixels to it: cards came
 * out around 215 wide, wrapping every title, every badge row and every city
 * name. The window cannot see the rail, and it certainly cannot see the rail
 * being collapsed to icons, which hands the grid two hundred pixels back.</para>
 */
test.describe('the inventory grid at a laptop width', () => {
  test.use({ viewport: { width: 1024, height: 900 } });

  /** The top edge of each of the first three cards, which is what a row is. */
  const rowTops = (page: import('@playwright/test').Page) =>
    page
      .locator('article')
      .evaluateAll((cards) =>
        cards.slice(0, 3).map((card) => Math.round(card.getBoundingClientRect().top))
      );

  test('gives two columns while the rail is taking its 270 pixels', async ({ page }) => {
    // Every view starts with the rail closed (ADR: One layout on every page): a visitor opens it.
    await openWithTheRail(page);
    await expect(page.getByTestId('side-rail')).toBeVisible();

    const [first, second, third] = await rowTops(page);

    expect(second).toBe(first);
    expect(third).toBeGreaterThan(first);
  });

  test('leaves the price boxes wide enough to hold the word inside them', async ({ page }) => {
    await openTheYard(page);

    const max = await page.getByLabel('Maximum price').boundingBox();

    // "Max" plus the padding either side. It was seventy-five, and the box
    // rendered "Ma" with the rest cut off, on the most ordinary laptop width
    // there is.
    expect(max?.width ?? 0).toBeGreaterThan(90);
  });

  test('takes the third column back when the rail collapses', async ({ page }) => {
    await openWithTheRail(page);
    await page.getByRole('button', { name: 'Collapse the sidebar' }).click();
    // The rail animates; the grid reflows when it has finished.
    await expect(page.getByTestId('side-rail')).toHaveAttribute('data-collapsed', 'true');

    await expect
      .poll(async () => (await rowTops(page)).filter((top, _, all) => top === all[0]).length)
      .toBe(3);
  });
});

/**
 * One page head on every page (ADR: One layout on every page, decision 3): the stack, the inventory and Admin open
 * with the eyebrow, the 40 px title on its gold rule, the main column's 810 px at a desk, as the landing pages do; the
 * inventory's head says the cars are sample data, and Admin's way back stands at the title row's far end.
 */
for (const [address, eyebrow, title] of [
  ['/?view=stack', 'Steven Stout/How it is built/Tech stack', /^What it runs on/],
  ['/?view=inventory', 'Steven Stout/Car auction demo/Sample data', /^Inventory$/],
  ['/?view=admin', 'Steven Stout/How it runs/Admin', /^Admin$/],
] as const)
  test(`${address} opens with the shared page head: the eyebrow and the 40 px title the main column wide`, async ({
    page,
  }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await openTheYard(page, address);
    const head = page.locator('[data-mk="pagehead"]');
    await expect(head).toHaveCount(1);
    await expect(head.locator('[data-mock="eyebrow"]')).toHaveText(eyebrow);
    const h1 = head.locator('h1');
    await expect(h1).toHaveText(title);
    await expect(h1).toHaveClass(/op-title/);
    expect(await h1.evaluate((e) => getComputedStyle(e).fontSize)).toBe('40px');
    expect(Math.round((await h1.boundingBox())!.width)).toBe(810);
    if (address === '/?view=inventory')
      await expect(head.locator('[data-mk="lede"]')).toHaveText(
        'The vehicles are sample data and nothing here is for sale.'
      );
    if (address === '/?view=admin') {
      const back = head.locator('[data-mk="headrow"] button');
      await expect(back).toHaveText(/^Back to (inventory|home)$/);
      expect((await back.boundingBox())!.x).toBeGreaterThan((await h1.boundingBox())!.x + 810);
    }
  });

// The stack page: the head is still the page's hook (ADR-132), its one section numbered 01, 02 Keep going, then the
// one close, 03.
test('the stack page reads its head, 01 Tech stack, 02 Keep going, then the close numbered 03', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await openTheYard(page, '/?view=stack');
  const hook = page.locator('[data-testid="hook"][data-hook="stack"]');
  await expect(hook).toHaveAttribute('data-mk', 'pagehead');
  await expect(page.locator('main [data-mock="section-num"]')).toHaveText(['01', '02', '03']);
  const section = (await page.getByTestId('landing-stack').boundingBox())!;
  const next = (await page.locator('main [data-mk="next"]').boundingBox())!;
  const close = (await page.locator('main [data-mock="close"]').boundingBox())!;
  expect(next.y).toBeGreaterThan(section.y + section.height);
  expect(close.y).toBeGreaterThan(next.y + next.height);
});
