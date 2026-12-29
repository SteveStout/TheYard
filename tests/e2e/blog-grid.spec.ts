import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region blog-grid
/**
 * The blog's Every post list as a grid of cards whose slides move (ADR-155's addendum on the grid, ADR-142's on the
 * moving slides): the Inventory grid's columns by the box's width, a card opens on slide 2 since its band already says
 * the title (ADR-113, the addendum on the five blog changes), a card a quarter in view plays its deck from there three
 * times at 4 s a slide and rests on slide 2, the pointer, the keyboard and a hidden tab hold it, one button pauses them
 * all for the visit, reduced motion and data saver move nothing and draw no button, the picture opens the viewer at
 * the slide showing, a search keeps what matched and the whole summary, and the motion never reports a slide read. On
 * a phone each card is a row that holds still. The page's clock is the test's (page.clock), so a step comes when the
 * test moves it.
 */
// Every other spec opens the page as a reader who asked for less motion; these read the motion itself.
test.use({ reducedMotion: 'no-preference' });

// openTheYard stands in a data-saving browser to keep the prefetch off; these pages are a reader's who asked for
// neither less data nor less motion, the one data saver test excepted.
test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    (window as unknown as { __yardPrefetch?: boolean }).__yardPrefetch = true;
  });
});

const POSTS = Array.from({ length: 12 }, (_, n) =>
  made(`grid-post-${n + 1}`, `Grid post number ${n + 1}`, 1 + n, {
    slides: n === 6 ? 2 : 3,
    keywords: n === 2 || n === 4 ? ['copilot'] : [],
    summary:
      n === 4
        ? 'A summary long enough to run past two lines on a grid card, so a clamp would hide its last words: the words at the end of it say Copilot once more, and a reader who searched for it should see them. '.repeat(
            2
          )
        : `Two lines about grid post number ${n + 1}.`,
  })
);

const grid = (page: Page) => page.locator('[data-mock="every-grid"]');
const cards = (page: Page) => grid(page).locator('[data-mock="card"]');
const pause = (page: Page) => page.locator('[data-mock="pause"]');

/** Opens the blog on the faked posts with the page's clock held, at a window one grid row tall. */
async function openGrid(page: Page, width = 1440, height = 700) {
  await page.setViewportSize({ width, height });
  await page.clock.install();
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=blog');
  await expect(cards(page)).toHaveCount(9);
  await holdTheClock(page);
}

/** Stops the page's clock where it is, so time moves only when the test moves it. */
async function holdTheClock(page: Page) {
  await page.clock.pauseAt((await page.evaluate(() => Date.now())) + 1_000);
}

/**
 * Brings the grid's first row to the top of the window, then gives the browser a moment of its own time, with the
 * page's clock still, to see the cards and load the slides' code.
 */
async function toGrid(page: Page) {
  await cards(page)
    .first()
    .evaluate((card) => card.scrollIntoView({ block: 'start' }));
  await page.waitForTimeout(1_000);
}

/**
 * Moves the page's clock one slide on, and a little more, since the board looks at its cards a fifth of a second
 * apart; then waits for the step it started to be drawn, which slides in on the browser's own time.
 */
async function oneSlide(page: Page) {
  await page.clock.runFor(4_100);
  await page.waitForTimeout(800);
}

/** Each card's slide showing and whether it is in view, for a failure to name. */
const where = (page: Page) =>
  cards(page).evaluateAll((all) =>
    all.map((card) => {
      const box = card.getBoundingClientRect();
      return `${card.getAttribute('data-slide')}${box.bottom > 0 && box.top < innerHeight ? ' in view' : ''}`;
    })
  );

const columns = (page: Page) =>
  grid(page).evaluate((element) => getComputedStyle(element).gridTemplateColumns.split(' ').length);

for (const [width, across] of [
  [1440, 3],
  [1024, 3],
  [768, 2],
  [390, 1],
] as const) {
  test(`Every post is a grid ${across} across at ${width}, each card the whole slide and no tags`, async ({
    page,
  }) => {
    await openGrid(page, width, 900);
    await expect.poll(() => columns(page)).toBe(across);
    await expect(cards(page).locator('[data-mock="media"]')).toHaveCount(9);
    await expect(cards(page).locator('ul')).toHaveCount(0);
    await expect(cards(page).first()).toHaveAttribute('data-testid', 'blog-mini');
    const box = await cards(page)
      .first()
      .locator('[data-mock="media"]')
      .evaluate((media) => {
        const { width, height } = media.getBoundingClientRect();
        return { width: Math.round(width), height: Math.round(height), ratio: width / height };
      });
    // A phone's row holds the picture at 88 by 110; a card holds the whole slide at its own shape.
    if (width === 390) expect([box.width, box.height]).toEqual([88, 110]);
    else expect(box.ratio).toBeCloseTo(1600 / 2002, 2);
  });
}

test('a card in view plays its deck from slide 2 three times at 4 s a slide, then rests on slide 2', async ({
  page,
}) => {
  await openGrid(page);
  const first = cards(page).first();
  // The fixture's three slides: the card draws 2 and 3, so it opens on 2 and its progress line has two marks.
  await expect(first).toHaveAttribute('data-slide', '2');
  await expect(first.locator('[data-mock="media"] img')).toHaveAttribute(
    'src',
    /thumb=grid-post-2-2$/
  );
  await toGrid(page);
  const seen: string[] = [];
  for (let step = 0; step < 9; step++) {
    await oneSlide(page);
    seen.push((await first.getAttribute('data-slide')) ?? '');
  }
  // Three passes of a deck of two (slideDeck.ts: runs times count steps), then it rests where it began.
  expect(seen).toEqual(['3', '2', '3', '2', '3', '2', '2', '2', '2']);
  await oneSlide(page);
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '2');
  // Two pictures at most: the one showing and, while it steps, the next. Never a track of the whole deck.
  expect(await first.locator('[data-mock="media"] img').count()).toBeLessThanOrEqual(2);
});

test('the pointer and the keyboard hold a card, and a hidden tab holds them all', async ({
  page,
}) => {
  await openGrid(page);
  await toGrid(page);
  const first = cards(page).first();
  await first.hover();
  await oneSlide(page);
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '2');
  await page.mouse.move(5, 5);
  await first.locator('[data-mock="media"]').focus();
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '2');
  await first.locator('[data-mock="media"]').blur();
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '3');
  await page.evaluate(() => {
    Object.defineProperty(document, 'hidden', { configurable: true, get: () => true });
    document.dispatchEvent(new Event('visibilitychange'));
  });
  await oneSlide(page);
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '3');
});

test('Pause slides holds every card for the visit, and Play slides replays the cards that rested', async ({
  page,
}) => {
  await openGrid(page);
  // At the top of the page, before the grid is on screen.
  await expect(pause(page)).toHaveText('Pause slides');
  await expect(pause(page)).toHaveAttribute('aria-pressed', 'false');
  await expect(pause(page)).toHaveClass(/op-pill-secondary/);
  await pause(page).click();
  await expect(pause(page)).toHaveText('Play slides');
  await expect(pause(page)).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => sessionStorage.getItem('blog-slides'))).toBe('paused');
  await toGrid(page);
  await oneSlide(page);
  await oneSlide(page);
  await expect(cards(page).first()).toHaveAttribute('data-slide', '2');
  await page.reload();
  await expect(cards(page)).toHaveCount(9);
  await holdTheClock(page);
  await expect(pause(page)).toHaveText('Play slides');
  await pause(page).click();
  await expect(pause(page)).toHaveText('Pause slides');
  // Off the button, which after the scroll would sit over a card and hold it.
  await page.mouse.move(5, 5);
  await toGrid(page);
  // Every card in the first row plays its three passes and rests: the button offers to play them again.
  for (let step = 0; step < 14 && (await pause(page).textContent()) !== 'Play slides'; step++)
    await oneSlide(page);
  expect(await pause(page).textContent(), (await where(page)).join(', ')).toBe('Play slides');
  await expect(pause(page)).toHaveAttribute('aria-pressed', 'false');
  await pause(page).click();
  await expect(pause(page)).toHaveText('Pause slides');
  await oneSlide(page);
  await expect(cards(page).first()).toHaveAttribute('data-slide', '3');
});

test('a card plays again after it leaves the window entirely and comes back', async ({ page }) => {
  await openGrid(page);
  await toGrid(page);
  const first = cards(page).first();
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '3');
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(300);
  await expect(first).toHaveAttribute('data-slide', '2');
  await toGrid(page);
  await oneSlide(page);
  await expect(first).toHaveAttribute('data-slide', '3');
});

test('with reduced motion nothing moves, slide 2 shows and no button is drawn', async ({
  page,
}) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await openGrid(page);
  await toGrid(page);
  await oneSlide(page);
  await oneSlide(page);
  await expect(pause(page)).toHaveCount(0);
  await expect(cards(page).first()).toHaveAttribute('data-slide', '2');
  await expect(cards(page).first().locator('[data-mock="media"] img')).toHaveCount(1);
});

test('with data saver on nothing moves and no button is drawn', async ({ page }) => {
  await page.addInitScript(() =>
    Object.defineProperty(navigator, 'connection', {
      configurable: true,
      get: () => ({ saveData: true }),
    })
  );
  await openGrid(page);
  await toGrid(page);
  await oneSlide(page);
  await expect(pause(page)).toHaveCount(0);
  await expect(cards(page).first()).toHaveAttribute('data-slide', '2');
});

test('the picture opens the viewer at the slide showing, and the motion reports no slide', async ({
  page,
}) => {
  const events: string[] = [];
  await openGrid(page);
  await page.route('**/api/blog/events', async (route) => {
    events.push(route.request().postData() ?? '');
    await route.fulfill({ status: 204 });
  });
  await toGrid(page);
  const first = cards(page).first();
  const title = (await first.locator('h3').textContent()) ?? '';
  for (let step = 0; step < 3; step++) await oneSlide(page);
  // The latest post's strip above reports the slides a reader scrolls to, as it always has; no grid card reports any.
  const grid = new Set(POSTS.slice(1).map((post) => post.slug));
  expect(
    events.filter((body) => body.includes('slide') && grid.has(JSON.parse(body).slug))
  ).toEqual([]);
  await page.mouse.move(5, 5);
  await expect(first).toHaveAttribute('data-slide', '3');
  const media = first.getByRole('button', { name: `Open the slides of ${title}` });
  await expect(media).toHaveCount(1);
  await expect(first.locator('[data-mock="media"] img').first()).toHaveAttribute('alt', '');
  await media.click();
  await expect(page).toHaveURL(/post=grid-post-2&slide=3$/);
});

test('a search keeps what matched and the whole summary on a grid card', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=blog&q=copilot');
  await expect(cards(page)).toHaveCount(1);
  const card = cards(page).first();
  await expect(card.getByTestId('blog-matched')).toContainText('Matched on');
  await expect(card.locator('mark').first()).toHaveText(/copilot/i);
  const summary = card.locator('[data-mock="summary"]');
  const { clipped, lines } = await summary.evaluate((element) => ({
    clipped: element.scrollHeight > element.clientHeight + 1,
    lines: Math.round(element.clientHeight / parseFloat(getComputedStyle(element).lineHeight)),
  }));
  expect(clipped).toBe(false);
  expect(lines).toBeGreaterThan(2);
});

test('without a search a grid card’s summary is two lines at most', async ({ page }) => {
  await openGrid(page, 1440, 900);
  const summary = cards(page)
    .filter({ hasText: 'Grid post number 5' })
    .locator('[data-mock="summary"]');
  const lines = await summary.evaluate((element) =>
    Math.round(element.clientHeight / parseFloat(getComputedStyle(element).lineHeight))
  );
  expect(lines).toBeLessThanOrEqual(2);
});

test('a post with two slides shows slide 2 and never steps; a card opens no slide 1', async ({
  page,
}) => {
  await openGrid(page);
  const two = cards(page).filter({ hasText: 'Grid post number 7' });
  await expect(two).toHaveAttribute('data-slide', '2');
  await expect(cards(page).and(page.locator('[data-slide="1"]'))).toHaveCount(0);
  await two.evaluate((card) => card.scrollIntoView({ block: 'start' }));
  await page.waitForTimeout(1_000);
  for (let step = 0; step < 3; step++) await oneSlide(page);
  await expect(two).toHaveAttribute('data-slide', '2');
  await expect(two.locator('[data-mock="media"] + div > span')).toHaveCount(1);
});

test('at 768 two whole cards stand across, each with its band, its slide and Read the post', async ({
  page,
}) => {
  await openGrid(page, 768, 900);
  await expect.poll(() => columns(page)).toBe(2);
  const first = cards(page).first();
  await expect(first.getByRole('button', { name: /Read the post/ })).toBeVisible();
  await expect(first.locator('[data-mock="summary"]')).toBeVisible();
  const [one, two] = await cards(page).evaluateAll((all) =>
    all.slice(0, 2).map((card) => card.getBoundingClientRect().toJSON() as DOMRect)
  );
  expect(Math.round(one.top)).toBe(Math.round(two.top));
  expect(two.left).toBeGreaterThan(one.right);
});

test('on a phone each card is a short row whose text side opens the post and whose picture holds still', async ({
  page,
}) => {
  await openGrid(page, 390, 844);
  await expect(pause(page)).toHaveCount(0);
  const rows = await cards(page).evaluateAll((all) =>
    all.map((card) => {
      const media = card.querySelector('[data-mock="media"]')!.getBoundingClientRect();
      return {
        height: card.getBoundingClientRect().height,
        media: [Math.round(media.width), Math.round(media.height)],
      };
    })
  );
  for (const row of rows) {
    expect(row.height).toBeLessThanOrEqual(190);
    expect(row.media).toEqual([88, 110]);
  }
  const first = cards(page).first();
  await expect(first.getByRole('button', { name: /Read the post/ })).toBeHidden();
  await expect(first.locator('[data-mock="summary"]')).toBeHidden();
  // The middle of the date line belongs to the title's link, stretched over the row's text side.
  await first.scrollIntoViewIfNeeded();
  const owner = await first.locator('time').evaluate((time) => {
    const box = time.parentElement!.getBoundingClientRect();
    const at = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
    return at?.closest('[data-mock="post-title-link"]') !== null;
  });
  expect(owner).toBe(true);
  // With the motion on, ten seconds on the rows step nothing.
  await toGrid(page);
  await page.clock.runFor(10_000);
  await page.waitForTimeout(800);
  const slides = await cards(page).evaluateAll((all) =>
    all.map((card) => card.getAttribute('data-slide'))
  );
  expect(slides).toEqual(Array(9).fill('2'));
  await expect(pause(page)).toHaveCount(0);
  // The picture is its own target: it opens the slides at the one it shows.
  await first.locator('[data-mock="media"]').click();
  await expect(page).toHaveURL(/post=grid-post-2&slide=2$/);
});

test('on a phone a press beside a row’s date opens its post', async ({ page }) => {
  await openGrid(page, 390, 844);
  const first = cards(page).first();
  const date = first.locator('time');
  await date.scrollIntoViewIfNeeded();
  const box = (await date.boundingBox())!;
  await page.mouse.click(box.x + box.width + 40, box.y + box.height / 2);
  await expect(page).toHaveURL(/\?view=blog&post=grid-post-2$/);
});
// #endregion blog-grid
