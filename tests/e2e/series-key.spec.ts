import { expect, test } from '@playwright/test';
import { CARD_SLUGS } from '../../src/lib/workbench';
import { openTheYard } from './app';

// #region series-key
/**
 * The series key on every card (ADR-080, the addendum on the series key): opened from its address, no card draws two
 * series colours in one drawing without the one series key in its figure, and no chip of a key carries a series
 * colour that nothing in its figure is drawn in. The colours are the page's own series tokens (the three series, who
 * the traffic was and the two stores), read from the page, so a token that moves moves the check with it; the shared
 * tokens the frame also draws axes and trim in are held by the unit tests instead. A peak's callout is a marker on a
 * line, not a series of its own.
 */
for (const slug of CARD_SLUGS) {
  test(`the ${slug} card keys every drawing with two series colours`, async ({ page }) => {
    await openTheYard(page, `/?view=admin&card=${slug}`);
    await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', slug);
    // The card's first answer, then a beat for its charts to draw.
    await page.waitForTimeout(2_500);
    const wrong = await page.evaluate(() => {
      const root = document.querySelector('[data-testid="bench-open"]');
      if (root === null) return ['no open card'];
      const probe = document.createElement('i');
      document.body.appendChild(probe);
      const resolved = (value: string) => {
        probe.style.color = '';
        probe.style.color = value;
        return getComputedStyle(probe).color;
      };
      const plain = resolved('rgba(0, 0, 0, 0)');
      const series = new Set(
        [
          '--color-series-1',
          '--color-series-2',
          '--color-series-3',
          '--color-who-people',
          '--color-who-scanners',
          '--color-who-self',
          '--color-store-sql',
          '--color-store-cosmos',
        ]
          .map((token) => resolved(`var(${token})`))
          .filter((colour) => colour !== plain)
      );
      probe.remove();
      const inKey = (el: Element) => el.closest('[data-mock="series-key"]') !== null;
      const holder = (el: Element) => el.closest('figure') ?? el.closest('section') ?? root;
      const drawn = new Map<Element, Set<string>>();
      const add = (el: Element, colour: string) => {
        if (!series.has(colour)) return;
        const at = holder(el);
        drawn.set(at, (drawn.get(at) ?? new Set()).add(colour));
      };
      for (const mark of root.querySelectorAll(
        'svg path, svg line, svg polyline, svg polygon, svg rect, svg circle'
      )) {
        if (
          mark.closest('defs') !== null ||
          mark.closest('[data-testid$="-callout"]') !== null ||
          inKey(mark)
        )
          continue;
        const look = getComputedStyle(mark);
        if (look.stroke !== 'none') add(mark, look.stroke);
        if (look.fill !== 'none') add(mark, look.fill);
      }
      for (const block of root.querySelectorAll('div, span')) {
        if (inKey(block) || block.closest('[data-mock="series-swatch"]') !== null) continue;
        add(block, getComputedStyle(block).backgroundColor);
      }
      const problems: string[] = [];
      for (const [at, colours] of drawn) {
        const name =
          at.getAttribute('data-testid') ??
          at.getAttribute('aria-label') ??
          at.tagName.toLowerCase();
        if (colours.size >= 2 && at.querySelector('[data-mock="series-key"]') === null) {
          problems.push(
            `${name} draws ${colours.size} series colours with no series key in its figure`
          );
        }
      }
      for (const chip of root.querySelectorAll('[data-mock="series-swatch"]')) {
        const look = getComputedStyle(chip);
        const colour = look.backgroundColor !== plain ? look.backgroundColor : look.borderTopColor;
        if (!series.has(colour)) continue;
        const at = holder(chip);
        if (!(drawn.get(at)?.has(colour) ?? false)) {
          const name = at.getAttribute('data-testid') ?? at.tagName.toLowerCase();
          problems.push(`a chip in ${name} is ${colour}, which nothing in its figure is drawn in`);
        }
      }
      return problems;
    });
    expect(wrong).toEqual([]);
  });
}
// #endregion series-key
