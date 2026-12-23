import { expect, test, type Locator, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { listAnswer, made } from './blogFake';

// #region the small mistakes
/**
 * The small mistakes folded into One layout on every page (ADR: One layout on every page, decision 7): a thumb's height
 * for every door and link on a phone, the band's chart labels as words under the drawing, a field's edge at 3:1, Where
 * next in the site's teal, About's labels in one style and no card inside a card, and two panels that share a title
 * named apart as landmarks. Each reads the page it fixes; no figure is typed here that the sheet does not hold.
 */

/** The WCAG contrast of a computed colour against white, read in the page so any colour syntax it computes counts. */
async function contrastOnWhite(field: Locator): Promise<number> {
  return field.evaluate((element) => {
    const probe = document.createElement('canvas').getContext('2d')!;
    probe.fillStyle = getComputedStyle(element).borderTopColor;
    probe.fillRect(0, 0, 1, 1);
    const [r, g, b] = [...probe.getImageData(0, 0, 1, 1).data].map((value) => {
      const c = value / 255;
      return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
    });
    return 1.05 / (0.2126 * r + 0.7152 * g + 0.0722 * b + 0.05);
  });
}

/** The colour a token computes to, through a probe element. */
async function tokenColour(page: Page, token: string): Promise<string> {
  return page.evaluate((name) => {
    const probe = document.createElement('span');
    probe.style.color = `var(${name})`;
    document.body.append(probe);
    const colour = getComputedStyle(probe).color;
    probe.remove();
    return colour;
  }, token);
}

test('on a phone the home head’s six doors and the band’s links are each a thumb’s height', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/');
  const doors = page.locator('[data-mk="door"]');
  await expect(doors).toHaveCount(6);
  const links = page.locator('[data-testid="pulse-band"] [data-mk="door-inline"]');
  await expect(links).toHaveCount(3);
  const target = Number.parseFloat(
    await page.evaluate(() =>
      getComputedStyle(document.documentElement).getPropertyValue('--touch-target')
    )
  );
  expect(target).toBeGreaterThan(0);
  for (const each of [...(await doors.all()), ...(await links.all())]) {
    const box = (await each.boundingBox())!;
    expect(box.height, await each.innerText()).toBeGreaterThanOrEqual(target - 0.5);
  }
});

for (const width of [390, 1440]) {
  test(`at ${width} the band’s two charts keep a 34 px box, their end labels ${width < 640 ? 'as words under the drawing' : 'inside it'}`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 900 });
    await openTheYard(page, '/');
    const charts = page.locator('[data-testid="pulse-band"] [data-mk="chart"]');
    await expect(charts).toHaveCount(2);
    for (const chart of await charts.all()) {
      const drawn = await chart.evaluate((svg) => {
        const labels = [...svg.querySelectorAll('text')];
        const ends = svg.nextElementSibling as HTMLElement;
        return {
          svg: svg.getBoundingClientRect().height,
          shown: labels.filter((label) => getComputedStyle(label).display !== 'none').length,
          first: labels[0].textContent,
          last: labels[labels.length - 1].textContent,
          hook: ends.dataset.mk,
          ends: ends.getBoundingClientRect().height,
          words: [...ends.children].map((child) => child.textContent),
          size: getComputedStyle(ends).fontSize,
          chartSize: getComputedStyle(document.documentElement)
            .getPropertyValue('--chart-text-sm')
            .trim(),
        };
      });
      expect(drawn.hook).toBe('chart-ends');
      if (width < 640) {
        expect(drawn.shown, 'no label is drawn inside the drawing').toBe(0);
        expect(drawn.words).toEqual([drawn.first, drawn.last]);
        expect(drawn.size).toBe(drawn.chartSize);
        expect(drawn.svg + drawn.ends).toBe(34);
        expect(drawn.svg).toBe(20);
      } else {
        expect(drawn.shown).toBeGreaterThanOrEqual(2);
        expect(drawn.ends).toBe(0);
        expect(drawn.svg).toBe(34);
      }
    }
  });
}

test('the blog’s search field and its two selects carry an edge of 3:1 or better', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await openTheYard(page, '/?view=blog');
  const fields = page.locator('[data-mk="field"]');
  await expect(fields).toHaveCount(3);
  for (const field of await fields.all()) {
    expect(await contrastOnWhite(field)).toBeGreaterThanOrEqual(3);
  }
});

test('a record’s Where next links are the site’s teal, not the browser’s blue', async ({
  page,
}) => {
  await openTheYard(page, '/?doc=adr-changelog');
  const links = page.locator('[data-testid="where-next"] a');
  await expect(links.first()).toBeVisible({ timeout: 30_000 });
  const teal = await tokenColour(page, '--color-accent');
  for (const link of await links.all()) {
    await expect(link).toHaveCSS('color', teal);
  }
});

test('About’s three How I lead labels wear the personal rows’ label, and Why I write holds its post with no card in the card', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  // The newest post Why I write shows, the test's own (RULE 79).
  await page.context().route(/\/api\/blog\/posts(\?.*)?$/, (route) =>
    route.fulfill({
      json: listAnswer(
        [made('the-newest-post', 'The newest post', 1)],
        new URL(route.request().url())
      ),
    })
  );
  await openTheYard(page, '/?view=about');
  const labels = page.locator('[data-mk="label"]');
  await expect(labels).toHaveCount(3);
  const style = (element: Element) => {
    const css = getComputedStyle(element);
    return [
      css.color,
      css.fontSize,
      css.fontWeight,
      css.lineHeight,
      css.letterSpacing,
      css.textTransform,
    ].join(' ');
  };
  const row = await page.locator('[data-mock="away-label"]').first().evaluate(style);
  for (const label of await labels.all()) expect(await label.evaluate(style)).toBe(row);

  const post = page.locator('[data-mk="unframed"]');
  await expect(post).toHaveCount(1);
  await expect(page.locator('[data-mock="latest-post"].op-glass')).toHaveCount(0);
  await expect(post).toHaveCSS('background-color', 'rgba(0, 0, 0, 0)');
  await expect(post).toHaveCSS('border-top-width', '0px');
  await expect(post).toHaveCSS('box-shadow', 'none');
});

test('the review route’s two stack panels say The stack and are named apart as landmarks, by case', async ({
  page,
}) => {
  await openTheYard(page, '/?view=review');
  for (const name of ['The stack at Conway', 'The stack at Storee']) {
    const panel = page.getByRole('complementary', { name, exact: true });
    await expect(panel).toHaveCount(1);
    await expect(panel.locator('.op-live-head')).toHaveText('The stack');
  }
  await expect(page.getByRole('complementary', { name: 'The stack', exact: true })).toHaveCount(0);
});
// #endregion the small mistakes
