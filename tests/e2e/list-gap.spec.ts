import { expect, test } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region list-gap
/**
 * A paragraph never sits flush on the list under it (listgap1128): base.css zeroes a p's margins, so a list that
 * zeroes its own top drew "Where teams are heading"'s lede on its first bullet. Every p in main whose next element is
 * a ul or ol drawn under it is held at least 4 px above it, on both sales pages, on a phone and at 1280.
 */
const PAGES = ['/', '/?view=review'] as const;
const WIDTHS = [
  [390, 844],
  [1280, 800],
] as const;

test('on both sales pages every paragraph stands clear of the list under it', async ({ page }) => {
  test.setTimeout(120_000);
  await answerBlog(page, [made('a-made-up-newest-post', 'A made-up newest post', 1)]);
  for (const path of PAGES) {
    for (const [width, height] of WIDTHS) {
      await page.setViewportSize({ width, height });
      await openTheYard(page, path);
      await expect(page.locator('[data-mock="ai-teams"]')).toBeVisible();
      const pairs = await page.locator('main').evaluate((main) => {
        const name = (element: Element) => {
          const parts: string[] = [];
          for (let at: Element | null = element; at && at !== main; at = at.parentElement) {
            const id = at.getAttribute('data-testid') ?? at.id;
            parts.unshift(id ? `${at.tagName.toLowerCase()}[${id}]` : at.tagName.toLowerCase());
            if (id) break;
          }
          return parts.join(' > ');
        };
        return [...main.querySelectorAll('p')]
          .filter((p) => p.nextElementSibling?.matches('ul, ol'))
          .map((p) => {
            const list = p.nextElementSibling!;
            const above = p.getBoundingClientRect();
            const below = list.getBoundingClientRect();
            return {
              selector: `${name(p)} + ${list.tagName.toLowerCase()}`,
              // A list laid beside its paragraph (the tech stack's band from 1280) has no gap under it to hold.
              drawn:
                below.height > 0 &&
                above.height > 0 &&
                below.left < above.right &&
                below.right > above.left,
              gap: below.top - above.bottom,
            };
          })
          .filter((pair) => pair.drawn);
      });
      expect(pairs.length, `${path} at ${width}: a p and a list to hold`).toBeGreaterThan(0);
      for (const pair of pairs)
        expect(pair.gap, `${path} at ${width}: ${pair.selector}`).toBeGreaterThanOrEqual(4);
    }
  }
});
// #endregion list-gap
