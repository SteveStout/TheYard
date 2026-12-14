import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region blog-heads
/**
 * The blog's numbered heads and its Every post cards, as the blogheads1228 mock draws them (ADR: The sales pages set
 * the site's look, the addendum on every head holding its own light; ADR: Every LinkedIn post is also a blog post, the
 * addendum on the grid card's title band): every numbered head plays the badge's pass of light when it is scrolled to,
 * never for a reader who asked for less motion; 01 to 04 share one badge, one heading look, one left edge and 12 px to
 * what they open; the close is a bare section whose head names it; and every card opens with its title on a teal band,
 * the bands in a row one height so the pictures start level, an older deck's baked strip cropped off its picture and a
 * post with no cover a band over its words. The posts are made up and answered by the test.
 */
const LONG =
  'A made-up title long enough to run to three lines on a card three across at a desk width';

const POSTS = [
  made('a-made-up-newest-post', 'A made-up newest post', 1),
  made('ai-is-sanding-the-friction-out-of-work', 'A made-up deck drawn whole', 2),
  made('cqrs-for-beginners', LONG, 3),
  made('the-spec-has-to-run', 'Short one', 4),
  made('a-made-up-fifth-post', 'A made-up fifth post', 5),
  made('a-made-up-sixth-post', LONG, 6),
  made('a-made-up-seventh-post', 'Seventh', 7),
  made('a-made-up-post-with-no-cover', 'A made-up post with no cover', 8, { slides: 0 }),
  made('a-made-up-ninth-post', 'A made-up ninth post', 9),
  made('a-made-up-tenth-post', LONG, 10),
  made('a-made-up-eleventh-post', 'A made-up eleventh post', 11),
];

const HEADS = ['blog-latest-title', 'blog-every-title', 'keep-going-title', 'ask-close-title'];
const QUESTION = 'What has to work, where is it today, and what does success look like?';

const cards = (page: Page) => page.locator('[data-mock="every-grid"] > [data-mock="card"]');

async function openBlog(page: Page, width: number) {
  await page.setViewportSize({ width, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=blog');
  await expect(cards(page)).toHaveCount(9);
  await expect(page.locator('#ask-close-title')).toBeVisible();
}

/** The head that holds a heading, the badge's holder. */
const headOf = (page: Page, id: string) => page.locator(`header[data-mk="sechead"]:has(#${id})`);

test.describe('motion on', () => {
  test.use({ reducedMotion: 'no-preference' });

  for (const width of [1440, 390]) {
    test(`every numbered head on the blog plays the badge's light when it is scrolled to, at ${width}`, async ({
      page,
    }) => {
      await openBlog(page, width);
      for (const id of HEADS) {
        await page.locator(`#${id}`).scrollIntoViewIfNeeded();
        await expect(headOf(page, id)).toHaveClass(/\bis-seen\b/);
        const shine = await page
          .locator(`#${id} [data-mock="section-num"]`)
          .evaluate((badge) => getComputedStyle(badge, '::after').animationName);
        expect(shine, id).toBe('op-shine');
      }
      // Off the window, a head lets go, so it plays again on return.
      await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
      await expect(headOf(page, 'blog-latest-title')).not.toHaveClass(/\bis-seen\b/);
    });
  }
});

test('with reduced motion no head is ever seen, so no badge moves', async ({ page }) => {
  await openBlog(page, 1440);
  for (const id of HEADS) {
    await page.locator(`#${id}`).scrollIntoViewIfNeeded();
    await page.waitForTimeout(200);
    await expect(headOf(page, id)).not.toHaveClass(/\bis-seen\b/);
  }
});

for (const width of [1920, 1440, 390]) {
  test(`01 to 04 share one badge, one heading look, one left edge and 12 px to what they open, at ${width}`, async ({
    page,
  }) => {
    await openBlog(page, width);
    const heads = await page.evaluate((ids) => {
      return ids.map((id) => {
        const heading = document.getElementById(id)!;
        const header = heading.closest('header')!;
        const next = header.nextElementSibling!;
        const look = getComputedStyle(heading);
        const badge = heading.querySelector('[data-mock="section-num"]')!;
        return {
          id,
          size: look.fontSize,
          weight: look.fontWeight,
          color: look.color,
          badge: getComputedStyle(badge).fontSize,
          left: Math.round(header.getBoundingClientRect().left),
          gap: Math.round(next.getBoundingClientRect().top - header.getBoundingClientRect().bottom),
        };
      });
    }, HEADS);
    for (const head of heads) {
      expect(head, head.id).toMatchObject({
        size: '20px',
        weight: '700',
        color: heads[0].color,
        badge: heads[0].badge,
        left: heads[0].left,
        gap: 12,
      });
    }
  });
}

test('the close is a bare section opened by its head, the card under it the line and the three moves', async ({
  page,
}) => {
  await openBlog(page, 1440);
  const close = page.getByRole('region', { name: `04 ${QUESTION}` });
  await expect(close).toHaveAttribute('data-mock', 'close');
  await expect(close).toHaveAttribute('data-mk', 'close');
  await expect(close).toHaveAttribute('data-testid', 'ask-close');
  await expect(close).not.toHaveClass(/op-glass/);
  await expect(
    close.locator(':scope > [data-mk="sechead"] h2#ask-close-title[data-mock="close-question"]')
  ).toHaveText(new RegExp(`^04\\s*${QUESTION.replace('?', '\\?')}$`));
  const card = close.locator(':scope > [data-mock="close-card"].op-glass');
  await expect(card).not.toContainText('What has to work');
  await expect(card.locator('[data-mock="close-ask"] [data-mock="close-moves"] > a')).toHaveText([
    'Talk about a role',
    /Resume \(PDF\)$/,
    'Message me on LinkedIn',
  ]);
  await expect(card.getByTestId('ask-close-resume')).toHaveCount(1);
});

for (const width of [1920, 1440]) {
  test(`every card opens with its title band, and the bands and pictures in a row are level, at ${width}`, async ({
    page,
  }) => {
    await openBlog(page, width);
    await expect(
      cards(page).locator(':scope > [data-mock="card-head"]:first-child h3')
    ).toHaveCount(9);
    const look = await cards(page)
      .first()
      .locator('[data-mock="card-head"]')
      .evaluate((band) => {
        const title = getComputedStyle(band.querySelector('h3')!);
        return {
          ground: getComputedStyle(band).backgroundColor,
          inset: getComputedStyle(band).paddingLeft,
          color: title.color,
          size: title.fontSize,
          weight: title.fontWeight,
        };
      });
    expect(look).toEqual({
      ground: 'rgb(16, 73, 90)',
      inset: '16px',
      color: 'rgb(255, 255, 255)',
      size: '20px',
      weight: '700',
    });
    const rows = await cards(page).evaluateAll((all) =>
      all.map((card) => {
        const band = card.querySelector('[data-mock="card-head"]')!.getBoundingClientRect();
        return {
          top: Math.round(card.getBoundingClientRect().top),
          height: Math.round(card.getBoundingClientRect().height),
          band: Math.round(band.height),
          below: Math.round(band.bottom),
        };
      })
    );
    for (let row = 0; row < 9; row += 3) {
      const three = rows.slice(row, row + 3);
      for (const card of three) {
        expect(card.top, `row ${row / 3 + 1}`).toBe(three[0].top);
        expect(Math.abs(card.band - three[0].band), `row ${row / 3 + 1} bands`).toBeLessThanOrEqual(
          1
        );
        expect(
          Math.abs(card.below - three[0].below),
          `row ${row / 3 + 1} pictures`
        ).toBeLessThanOrEqual(1);
        expect(
          Math.abs(card.height - three[0].height),
          `row ${row / 3 + 1} cards`
        ).toBeLessThanOrEqual(1);
      }
      expect(three[0].band, 'a band holds three lines at most').toBeLessThanOrEqual(114);
    }
  });
}

test('an older deck’s baked strip is cropped off its picture, a new deck is drawn whole', async ({
  page,
}) => {
  await openBlog(page, 1440);
  const picture = (slug: string) =>
    cards(page)
      .filter({ has: page.locator(`a[href$="/blog/${slug}"]`) })
      .locator('[data-mock="media"] img')
      .first();
  for (const [slug, kind] of [
    ['cqrs-for-beginners', 'strip'],
    ['the-spec-has-to-run', 'teal-band'],
  ]) {
    const card = cards(page).filter({ has: page.locator(`a[href$="/blog/${slug}"]`) });
    await expect(card).toHaveAttribute('data-strip', kind);
    const drawn = await picture(slug).evaluate((img) => {
      const look = getComputedStyle(img);
      return { transform: look.transform, clip: look.clipPath, origin: look.transformOrigin };
    });
    expect(drawn.transform).toBe('matrix(1.092, 0, 0, 1.092, 0, 0)');
    expect(drawn.clip).toContain('inset(8.425% 4.2125% 0');
    expect(drawn.origin).toMatch(/ \d+(\.\d+)?px$/);
    expect(drawn.origin.split(' ')[1]).not.toBe('0px');
  }
  const whole = cards(page).filter({
    has: page.locator('a[href$="/blog/ai-is-sanding-the-friction-out-of-work"]'),
  });
  await expect(whole).not.toHaveAttribute('data-strip', /.*/);
  expect(
    await picture('ai-is-sanding-the-friction-out-of-work').evaluate(
      (img) => getComputedStyle(img).transform
    )
  ).toBe('none');
});

test('a post with no cover is the same band over its words, as tall as its row', async ({
  page,
}) => {
  await openBlog(page, 1440);
  const bare = cards(page).filter({
    has: page.locator('a[href$="/blog/a-made-up-post-with-no-cover"]'),
  });
  await expect(bare.locator(':scope > [data-mock="card-head"]:first-child')).toHaveCount(1);
  await expect(bare.locator('[data-mock="media"]')).toHaveCount(0);
  const [mine, neighbour] = await Promise.all([
    bare.evaluate((card) => Math.round(card.getBoundingClientRect().height)),
    cards(page)
      .nth(7)
      .evaluate((card) => Math.round(card.getBoundingClientRect().height)),
  ]);
  expect(Math.abs(mine - neighbour)).toBeLessThanOrEqual(1);
});
// #endregion blog-heads
