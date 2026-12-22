import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region hero-edges
/**
 * The review route's first screen reads as one unit (herogap1130, one width and one set of edges). From 1280 the side
 * column's last card, the voice under the quote, ends level with the main column's last part, the proof tiles since
 * the moves and the roles row come first (ADR: One layout on every page), so no band of empty ground sits under either
 * column, and the quote and the voice share the spare height, so neither stands alone with all of it
 * (levelanchor1208). From 640 the three first moves stand on the four proof tiles' edges: See the work across the
 * first two, Resume (PDF) and Talk about a role one each, all three one height, and each button's words (icon and
 * arrow included) centred in it.
 */
async function openReview(page: Page, width: number) {
  await page.setViewportSize({ width, height: 900 });
  await openTheYard(page, '/?view=review');
  // The quote is drawn once the recommendations answer: its writer's name is in the card.
  await expect(page.getByTestId('review-lead-quote').locator('figcaption strong')).toHaveText(/\S/);
}

for (const width of [1280, 1440, 1568, 1920]) {
  test(`at ${width} the voice under the quote ends level with the proof tiles, and the two share the spare height`, async ({
    page,
  }) => {
    await openReview(page, width);
    const voice = page.locator('[data-mock="hero-side"] [data-mock="hero-voice"]');
    await expect(voice).toHaveAttribute('data-name', /\S/);
    const tiles = (await page.locator('[data-mock="hero-tiles"]').boundingBox())!;
    const voiceBox = (await voice.boundingBox())!;
    const bottom = voiceBox.y + voiceBox.height;
    expect(
      Math.abs(tiles.y + tiles.height - bottom),
      `at ${width}: proof tiles bottom ${tiles.y + tiles.height}, voice bottom ${bottom}`
    ).toBeLessThanOrEqual(2);
    // Each grows past its own words: the voice under the quote is never left at its least height while the quote
    // takes everything, nor the other way round.
    const grown = await page.locator('[data-mock="hero-side"]').evaluate((side) => {
      const own = (card: Element | null) => {
        const box = card!.getBoundingClientRect();
        const kids = [...card!.children].map((kid) => kid.getBoundingClientRect());
        return box.height - (Math.max(...kids.map((kid) => kid.bottom)) - box.top);
      };
      return {
        quote: own(side.querySelector('[data-testid="review-lead-quote"]')),
        voice: own(side.querySelector('[data-mock="hero-voice"]')),
      };
    });
    if (grown.quote > 8)
      expect(grown.voice, `at ${width}: the voice takes its share`).toBeGreaterThan(8);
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
    expect(measured.tiles).toHaveLength(4);
    expect(measured.buttons).toHaveLength(3);
    // See the work spans the first two tiles; Resume (PDF) and Talk about a role stand under one each.
    const under = [
      [0, 1],
      [2, 2],
      [3, 3],
    ];
    const height = measured.buttons[0].box.height;
    for (const [index, { box, words }] of measured.buttons.entries()) {
      const [first, last] = under[index];
      const name = `at ${width}, button ${index + 1}`;
      expect(
        Math.abs(box.left - measured.tiles[first].left),
        `${name}: left ${box.left}, tile left ${measured.tiles[first].left}`
      ).toBeLessThanOrEqual(1);
      expect(
        Math.abs(box.right - measured.tiles[last].right),
        `${name}: right ${box.right}, tile right ${measured.tiles[last].right}`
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
