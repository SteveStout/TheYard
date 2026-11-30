import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region hero-edges
/**
 * The review route's first screen reads as one unit (herogap1130, one width and one set of edges). From 1280 the side
 * column's quote card ends level with the main column's roles row, so no band of empty ground sits under either
 * column. From 640 the three first moves stand exactly under the three proof tiles: each button as wide as its tile,
 * all three one height, and each button's words (icon and arrow included) centred in it.
 */
async function openReview(page: Page, width: number) {
  await page.setViewportSize({ width, height: 900 });
  await openTheYard(page, '/?view=review');
  // The quote is drawn once the recommendations answer: its writer's name is in the card.
  await expect(page.getByTestId('review-lead-quote').locator('figcaption strong')).toHaveText(/\S/);
}

for (const width of [1280, 1440, 1568, 1920]) {
  test(`at ${width} the quote card ends level with the roles row`, async ({ page }) => {
    await openReview(page, width);
    const bottom = async (selector: string) => {
      const box = (await page.locator(selector).boundingBox())!;
      return box.y + box.height;
    };
    const roles = await bottom('[data-mock="roles"]');
    const quote = await bottom('[data-testid="review-lead-quote"]');
    expect(
      Math.abs(roles - quote),
      `at ${width}: roles row bottom ${roles}, quote card bottom ${quote}`
    ).toBeLessThanOrEqual(2);
  });
}

for (const width of [640, 1280, 1440, 1920]) {
  test(`at ${width} each first move is as wide as the proof tile above it, one height, its words centred`, async ({
    page,
  }) => {
    await openReview(page, width);
    const measured = await page.getByTestId('review-verdict').evaluate((verdict) => {
      const edges = (box: DOMRect) => ({
        left: box.left,
        right: box.right,
        height: box.height,
        middleX: (box.left + box.right) / 2,
        middleY: (box.top + box.bottom) / 2,
      });
      const tiles = [...verdict.querySelectorAll('ul[aria-label="The proof"] > li')].map((tile) =>
        edges(tile.getBoundingClientRect())
      );
      const buttons = [...verdict.querySelectorAll('[data-mock="hero-moves"] > a')].map(
        (button) => {
          // The words' box: everything inside the button, its icon or arrow included, as one group.
          const range = document.createRange();
          range.selectNodeContents(button);
          return {
            box: edges(button.getBoundingClientRect()),
            words: edges(range.getBoundingClientRect()),
          };
        }
      );
      return { tiles, buttons };
    });
    expect(measured.tiles).toHaveLength(3);
    expect(measured.buttons).toHaveLength(3);
    const height = measured.buttons[0].box.height;
    for (const [index, { box, words }] of measured.buttons.entries()) {
      const tile = measured.tiles[index];
      const name = `at ${width}, button ${index + 1}`;
      expect(
        Math.abs(box.left - tile.left),
        `${name}: left ${box.left}, tile left ${tile.left}`
      ).toBeLessThanOrEqual(1);
      expect(
        Math.abs(box.right - tile.right),
        `${name}: right ${box.right}, tile right ${tile.right}`
      ).toBeLessThanOrEqual(1);
      expect(
        Math.abs(box.height - height),
        `${name}: height ${box.height}, first ${height}`
      ).toBeLessThanOrEqual(1);
      expect(
        Math.abs(words.middleX - box.middleX),
        `${name}: words centred at x ${words.middleX}, button at ${box.middleX}`
      ).toBeLessThanOrEqual(2);
      expect(
        Math.abs(words.middleY - box.middleY),
        `${name}: words centred at y ${words.middleY}, button at ${box.middleY}`
      ).toBeLessThanOrEqual(2);
    }
  });
}

/**
 * Steve was Conway's sole engineer for his first three years there, not his last three (his correction of 11/30). Home
 * and the review route both draw the releases tile with that line, so both are read for it.
 */
for (const address of ['/', '/?view=review']) {
  test(`${address} says Conway's sole engineer years were the first three`, async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await openTheYard(page, address);
    const text = (await page.locator('body').textContent()) ?? '';
    expect(text, `${address} names the first three years`).toContain(
      'Sole engineer for the first three years'
    );
    expect(text, `${address} still says the last three years`).not.toContain('last three years');
  });
}
// #endregion hero-edges
