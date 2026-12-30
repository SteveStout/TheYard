import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

/**
 * Square on a desk (ADR: Square on a desk): from 1280 every page that opens with the shared page head ends its two
 * columns on one line (a head with no side is one column), read from the page head itself so the next page that uses
 * it is held too; the blog's posts run
 * the page's full width under them, so does a post, its text a reading column with its slides beside it, and a post's
 * panel fills its column. The blog's keywords stand
 * folded at a desk too, and a post's Start here takes the side's spare height with its picks spread. Nothing
 * scrolls sideways. A phone keeps its own order, held by hooks.spec.ts and the design checks.
 */
const WIDTHS = [1280, 1440, 1920];

const ONE_LINE = made('a-short-one', 'A short title', 1, { slides: 6, sections: 7 });
const THREE_LINES = made(
  'a-long-one',
  'A title long enough to run onto three lines at a desk, because it keeps on going with more words than a headline should carry',
  2,
  { slides: 9, sections: 17 }
);
const NO_SECTIONS = made('a-bare-one', 'A post with no sections of its own', 3, { slides: 5 });
const POSTS = [ONE_LINE, THREE_LINES, NO_SECTIONS];

const PAGES: [string, string][] = [
  ['home', '/'],
  ['the review route', '/?view=review'],
  ['About', '/?view=about'],
  ['the blog list', '/?view=blog'],
  ['the stack', '/?view=stack'],
  ['the software factory', '/?view=factory'],
  ['Admin', '/?view=admin'],
  ...POSTS.map((post): [string, string] => [
    `a post: ${post.title.slice(0, 24)}`,
    `/?view=blog&post=${post.slug}`,
  ]),
];

/**
 * Where the main column and the side end, from the page head's own parts, and how far the page scrolls sideways. A head
 * with no side (the stack, Admin; ADR: One layout on every page) is one column, so both ends are its own.
 */
function ends(page: Page) {
  return page.evaluate(() => {
    const head = document.querySelector('[data-mock="page-head"]')!;
    const shown = (element: Element) => element.getClientRects().length > 0;
    const end = (column: Element) => {
      const parts = [...column.children].filter(shown);
      const last = parts[parts.length - 1] ?? column;
      return last.getBoundingClientRect().bottom;
    };
    const sideways = document.documentElement.scrollWidth - innerWidth;
    if (head.getAttribute('data-side') === 'none') {
      const one = end(head);
      return { main: one, side: one, sideways };
    }
    const [title, body] = [...head.children];
    const side = [...head.children].pop()!;
    return {
      main: Math.max(end(title), end(body)),
      side: end(side),
      sideways,
    };
  });
}

function edges(page: Page, selector: string) {
  return page
    .locator(selector)
    .first()
    .evaluate((element) => {
      const box = element.getBoundingClientRect();
      return [Math.round(box.left), Math.round(box.right)];
    });
}

for (const width of WIDTHS) {
  test.describe(`at ${width} px`, () => {
    test.beforeEach(async ({ page }) => {
      await page.setViewportSize({ width, height: 900 });
      await answerBlog(page, POSTS);
    });

    for (const [name, address] of PAGES) {
      test(`${name}: the two columns end on one line and nothing scrolls sideways`, async ({
        page,
      }) => {
        await openTheYard(page, address);
        await expect(page.locator('[data-mock="page-head"]')).toBeVisible();
        if (address.includes('view=blog'))
          await expect(page.locator('[data-mock="start-here"] li').first()).toBeVisible();
        if (address.includes('view=about'))
          await expect(page.locator('[data-mock="hero-photo"] img')).toBeVisible();
        await expect
          .poll(
            async () => {
              const at = await ends(page);
              return Math.abs(at.main - at.side);
            },
            { message: `${name} at ${width}: the main column and the side end within 2 px` }
          )
          .toBeLessThanOrEqual(2);
        expect((await ends(page)).sideways, 'nothing scrolls sideways').toBeLessThanOrEqual(0);
      });
    }

    test("the blog list: the posts run the page's full width under the side", async ({ page }) => {
      await openTheYard(page, '/?view=blog');
      await expect(page.locator('[data-mock="page-full"] [data-testid="blog-list"]')).toHaveCount(
        1
      );
      expect(await edges(page, '[data-mock="page-full"]')).toEqual(
        await edges(page, '[data-testid="blog-page"]')
      );
      // The keywords stand folded at a desk too, so the latest post shows sooner; a press opens them.
      await expect(page.locator('[data-mock="keywords-row"]')).toBeHidden();
      await expect(page.getByTestId('blog-keywords-toggle')).toHaveAttribute(
        'aria-expanded',
        'false'
      );
      // The filter box ends on the side's line with its count on its bottom line: no empty band under the count.
      const bar = (await page.getByTestId('blog-filters').boundingBox())!;
      const count = (await page.getByTestId('blog-count').boundingBox())!;
      expect(bar.y + bar.height - (count.y + count.height)).toBeLessThanOrEqual(20);
      await page.getByTestId('blog-keywords-toggle').click();
      await expect(page.locator('[data-mock="keywords-row"]')).toBeVisible();
      await expect(page.getByTestId('blog-keywords-toggle')).toHaveAttribute(
        'aria-expanded',
        'true'
      );
    });

    test("a post: Start here is the side's last card, ends on the panel's line and spreads its three picks", async ({
      page,
    }) => {
      await openTheYard(page, `/?view=blog&post=${ONE_LINE.slug}`);
      const start = page.locator('[data-mock="page-side"] [data-mock="start-here"]');
      await expect(start.locator('li')).toHaveCount(3);
      await expect
        .poll(async () => {
          const box = (await start.boundingBox())!;
          const panel = (await page.locator('[data-mock="cover"]').boundingBox())!;
          return Math.abs(box.y + box.height - (panel.y + panel.height));
        })
        .toBeLessThanOrEqual(2);
      // The three share the box's height: the last pick ends on the list's bottom line, with no empty band under it.
      const gap = await start.evaluate((box) => {
        const list = box.querySelector('ol')!.getBoundingClientRect();
        const last = box.querySelector('li:last-child')!.getBoundingClientRect();
        const heights = [...box.querySelectorAll('li')].map(
          (li) => li.getBoundingClientRect().height
        );
        return {
          under: list.bottom - last.bottom,
          spread: Math.max(...heights) - Math.min(...heights),
        };
      });
      expect(gap.under).toBeLessThanOrEqual(1);
      expect(gap.spread).toBeLessThanOrEqual(24);
    });

    test("a post: its panel on the title's edges, the cover beside what is in it, the full post at the page's full width", async ({
      page,
    }) => {
      await openTheYard(page, `/?view=blog&post=${ONE_LINE.slug}`);
      const panel = page.locator('[data-mock="cover"]');
      await expect(panel).toBeVisible();
      const title = await edges(page, '[data-mock="title"]');
      expect(await edges(page, '[data-mock="cover"]')).toEqual(title);
      expect(await edges(page, '[data-mock="page-full"]')).toEqual(
        await edges(page, '[data-testid="blog-page"]')
      );
      const cover = (await panel.locator('[data-mock="cover-open"]').boundingBox())!;
      const inside = (await panel.locator('[data-mock="inside"]').boundingBox())!;
      expect(cover.width, 'the cover is never drawn past its 320 px cut').toBeLessThanOrEqual(320);
      expect(inside.x, 'what is in the post stands beside the cover').toBeGreaterThan(
        cover.x + cover.width
      );
      await expect(panel.locator('[data-mock="all-posts"]')).toBeVisible();
      await expect(panel.locator('[data-mock="slides-open"]')).toHaveText('View the 6 slides');
    });

    test('a post: the card at the full width, its text a 600 px column and its slides beside it', async ({
      page,
    }) => {
      await openTheYard(page, `/?view=blog&post=${ONE_LINE.slug}`);
      await expect(page.locator('[data-mock="post-slides"]')).toBeVisible();
      expect(await edges(page, '[data-testid="blog-post"]')).toEqual(
        await edges(page, '[data-testid="blog-page"]')
      );
      const read = (await page.locator('[data-mock="post-read"]').boundingBox())!;
      const text = (await page.locator('[data-mock="post-text"]').boundingBox())!;
      const slides = (await page.locator('[data-mock="post-slides"]').boundingBox())!;
      expect(text.width, 'the text column is held to 600 px').toBeLessThanOrEqual(601);
      expect(Math.abs(text.x - read.x), 'the text starts on the card edge').toBeLessThanOrEqual(1);
      expect(slides.x, 'the slides stand beside the text').toBeGreaterThan(text.x + text.width);
      expect(Math.abs(slides.y - text.y), 'the slides start on the text line').toBeLessThanOrEqual(
        1
      );
      expect(read.x + read.width - (slides.x + slides.width)).toBeLessThanOrEqual(21);
    });

    test("a post: the panel's rows share its height and reach the pills, no hole over them", async ({
      page,
    }) => {
      // The fewest rows leave the most height to share: four slides, where the side sets the panel's height.
      await openTheYard(page, `/?view=blog&post=${NO_SECTIONS.slug}`);
      const inside = page.locator('[data-mock="inside"]');
      await expect(inside.locator('[data-mock="inside-item"]')).toHaveCount(4);
      const rows = () =>
        inside.evaluate((box) => {
          const all = [...box.querySelectorAll('ol > li')].map((li) => li.getBoundingClientRect());
          const pills = box.querySelector('[data-mock="slides-open"]')!.getBoundingClientRect();
          const heights = all.map((row) => row.height);
          return {
            hole: pills.top - all[all.length - 1].bottom,
            spread: Math.max(...heights) - Math.min(...heights),
          };
        });
      // The pills stand 16 px under the last row, as the panel's padding sets, whatever height the side gives it.
      await expect.poll(async () => Math.round((await rows()).hole)).toBeLessThanOrEqual(17);
      expect((await rows()).spread, 'the rows share the height alike').toBeLessThanOrEqual(2);
    });

    test('the blog list: the filter box shares its spare height between its rows, no one hole over the count', async ({
      page,
    }) => {
      await openTheYard(page, '/?view=blog');
      await expect(
        page.locator('[data-testid="blog-filters"] [aria-pressed]').first()
      ).toBeVisible();
      await expect
        .poll(() =>
          page.getByTestId('blog-filters').evaluate((bar) => {
            const rows = [...bar.children]
              .filter((row) => row.getClientRects().length > 0)
              .map((row) => row.getBoundingClientRect());
            const gaps = rows.slice(1).map((row, at) => row.top - rows[at].bottom);
            return Math.round(Math.max(...gaps) - Math.min(...gaps));
          })
        )
        .toBeLessThanOrEqual(2);
    });
  });
}

test("a post's panel lists its sections, References left out, and a row takes the reader to its heading", async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, `/?view=blog&post=${ONE_LINE.slug}`);
  const inside = page.locator('[data-mock="inside"]');
  await expect(inside.locator('h2')).toHaveText('In this post');
  const rows = inside.locator('[data-mock="inside-item"]');
  await expect(rows).toHaveCount(7);
  await expect(rows.first()).toHaveText('Section 1 & its words');
  await rows.nth(2).click();
  const heading = page.getByTestId('blog-post-body').locator('h3').nth(2);
  await expect(heading).toBeFocused();
  await expect(heading).toBeInViewport();
  await expect(page).toHaveURL(new RegExp(`/blog/${ONE_LINE.slug}$`));
});

test('a post with seventeen sections shows eight and says how many more', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, `/?view=blog&post=${THREE_LINES.slug}`);
  await expect(page.locator('[data-mock="inside-item"]')).toHaveCount(8);
  await expect(page.locator('[data-mock="inside"]')).toContainText('and 9 more in the post');
});

test('a post with no sections lists its slides after the first, and a row opens that slide', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, `/?view=blog&post=${NO_SECTIONS.slug}`);
  const inside = page.locator('[data-mock="inside"]');
  await expect(inside.locator('h2')).toHaveText('In the slides');
  await expect(inside.locator('[data-mock="inside-item"]')).toHaveText([
    'Slide 2',
    'Slide 3',
    'Slide 4',
    'Slide 5',
  ]);
  await inside.locator('[data-mock="inside-item"]').nth(1).click();
  await expect(page).toHaveURL(/slide=3$/);
  await page.goto(`/?view=blog&post=${NO_SECTIONS.slug}`);
  await page.locator('[data-mock="cover-open"]').click();
  await expect(page).toHaveURL(/slide=1$/);
});
