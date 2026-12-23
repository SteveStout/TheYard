import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region side-fill
/**
 * No blank space in the first screen's side (ADR: Square on a desk, the addendum on the side's spare height). From 1280
 * the two quote cards at the head of home and the review route take the side's spare height and fill it with the rest
 * of each colleague's own recommendation, cut by the stylesheet to a whole number of lines, so no line of letters is
 * cut through and no hole is left under the last one. The added words have no height of their own: taking them out of
 * the page moves nothing at any width, and under 1280 they are not drawn. The test store's posts and live panel are
 * not production's, so the rules are asserted and no figure measured on the live page.
 */
const PAGES = [
  { address: '/', tiles: '[data-mock="home-proof"]', lead: 'landing-lead-quote' },
  { address: '/?view=review', tiles: '[data-mock="hero-tiles"]', lead: 'review-lead-quote' },
];

const DESK = [1280, 1440, 1568, 1920];
const UNDER = [390, 768, 1024];

const POSTS = [
  made('a-made-up-newest-post', 'A made-up newest post', 1, {
    summary: 'A made-up summary of two short sentences. It says what the post is about.',
  }),
];

async function open(page: Page, address: string, lead: string, width: number) {
  await answerBlog(page, POSTS);
  await page.setViewportSize({ width, height: 900 });
  await openTheYard(page, address);
  // Both cards are drawn once the recommendations answer: the lead's writer, then the voice under it.
  await expect(page.getByTestId(lead).locator('figcaption strong')).toHaveText(/\S/);
  await expect(page.locator('[data-mock="hero-side"] [data-mock="hero-voice"]')).toHaveCount(1);
  await expect(page.locator('[data-mock="hero-side"] [data-mock="side-rest"]')).toHaveCount(2);
}

/** The document's height and whether anything scrolls sideways. */
function pageShape(page: Page) {
  return page.evaluate(() => ({
    height: document.documentElement.scrollHeight,
    sideways: document.documentElement.scrollWidth > document.documentElement.clientWidth,
  }));
}

for (const { address, tiles, lead } of PAGES) {
  for (const width of DESK) {
    test(`${address} at ${width}: the added words are whole lines, leave no hole, and the side ends on the tiles`, async ({
      page,
    }) => {
      await open(page, address, lead, width);
      const at = `${address} at ${width}`;
      const cards = await page.locator('[data-mock="hero-side"]').evaluate((side) =>
        [...side.querySelectorAll('[data-mock="side-fill"]')].map((fill) => {
          const rest = fill.querySelector('[data-mock="side-rest"]')!;
          const card = fill.parentElement!;
          const next = fill.nextElementSibling!;
          const style = getComputedStyle(rest);
          return {
            display: getComputedStyle(fill).display,
            height: rest.getBoundingClientRect().height,
            bottom: rest.getBoundingClientRect().bottom,
            line: parseFloat(style.lineHeight),
            runsPast: rest.scrollHeight > rest.clientHeight + 1,
            gap: parseFloat(getComputedStyle(card).rowGap),
            next: next.getBoundingClientRect().top,
          };
        })
      );
      expect(cards, at).toHaveLength(2);
      for (const [index, card] of cards.entries()) {
        const name = `${at}, card ${index + 1}`;
        expect(card.display, name).toBe('block');
        const lines = card.height / card.line;
        expect(
          Math.abs(lines - Math.round(lines)) * card.line,
          `${name}: ${lines} lines`
        ).toBeLessThanOrEqual(0.5);
        if (card.runsPast)
          expect(card.next - card.bottom, `${name}: room under the last line`).toBeLessThanOrEqual(
            card.line + card.gap + 0.5
          );
      }
      const ends = await page.evaluate((selector) => {
        const side = document.querySelector('[data-mock="hero-side"]')!;
        return {
          side: side.lastElementChild!.getBoundingClientRect().bottom,
          tiles: document.querySelector(selector)!.getBoundingClientRect().bottom,
        };
      }, tiles);
      expect(
        Math.abs(ends.side - ends.tiles),
        `${at}: side ${ends.side}, tiles ${ends.tiles}`
      ).toBeLessThanOrEqual(1);
      expect((await pageShape(page)).sideways, `${at}: sideways scroll`).toBe(false);
    });
  }

  for (const width of [...UNDER, ...DESK]) {
    test(`${address} at ${width}: taking the added words out moves nothing, and under 1280 they are not drawn`, async ({
      page,
    }) => {
      await open(page, address, lead, width);
      const at = `${address} at ${width}`;
      const displays = await page
        .locator('[data-mock="side-fill"]')
        .evaluateAll((fills) => fills.map((fill) => getComputedStyle(fill).display));
      expect(displays, at).toHaveLength(2);
      if (width < 1280) expect(displays, at).toEqual(['none', 'none']);
      const before = await pageShape(page);
      expect(before.sideways, `${at}: sideways scroll`).toBe(false);
      const sideBefore = await page.locator('[data-mock="hero-side"]').boundingBox();
      await page.evaluate(() =>
        document.querySelectorAll('[data-mock="side-fill"]').forEach((fill) => fill.remove())
      );
      const after = await pageShape(page);
      const sideAfter = await page.locator('[data-mock="hero-side"]').boundingBox();
      expect(after.height - before.height, `${at}: page height`).toBe(0);
      expect(sideAfter!.height - sideBefore!.height, `${at}: side height`).toBe(0);
    });
  }
}
// #endregion side-fill
