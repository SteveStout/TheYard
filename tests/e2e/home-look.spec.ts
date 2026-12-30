import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';

// #region home-look
/**
 * The home page's look is an exit criterion (RULE 82; ADR-082, the addendum on the home page's order): the rules read
 * off its whole-page picture, held at every width the picture was measured at. A rule, never a typed figure.
 */
// 1568 is read at 900 since identity1210: the redraw's first screen, the block that says what the site is above the moves.
const WIDTHS = [
  [1920, 1080],
  [1568, 900],
  [1440, 900],
  [1280, 800],
  [1024, 768],
  [390, 844],
] as const;

/** Three made-up posts, so the newest-post line and Latest posts are drawn whatever the local store holds. */
const POSTS = [
  made('a-made-up-newest-post', 'A made-up newest post', 1),
  made('a-made-up-second-post', 'A made-up second post', 3),
  made('a-made-up-third-post', 'A made-up third post', 6),
];

type Box = { top: number; bottom: number; left: number; right: number; height: number };

/** The landing's direct sections, top to bottom. */
async function sections(page: Page) {
  return page.getByTestId('landing').evaluate((landing) =>
    [...landing.children].map((section) => {
      const box = section.getBoundingClientRect();
      return {
        top: box.top + window.scrollY,
        bottom: box.bottom + window.scrollY,
        left: box.left,
        right: box.right,
      };
    })
  );
}

/** Each matching element's box on the page. */
async function boxes(page: Page, selector: string): Promise<Box[]> {
  return page.locator(selector).evaluateAll((all) =>
    all.map((each) => {
      const box = each.getBoundingClientRect();
      return {
        top: box.top + window.scrollY,
        bottom: box.bottom + window.scrollY,
        left: box.left,
        right: box.right,
        height: box.height,
      };
    })
  );
}

async function bottomOf(page: Page, testId: string): Promise<number> {
  const box = await page.getByTestId(testId).boundingBox();
  expect(box, `${testId} is drawn`).not.toBeNull();
  return box!.y + box!.height;
}

test('the home page is one unit at every width: shared edges, one gap, its height, Start here in one row', async ({
  page,
}) => {
  test.setTimeout(150_000);
  await answerBlog(page, POSTS);
  for (const [width, height] of WIDTHS) {
    await page.setViewportSize({ width, height });
    await openTheYard(page, '/');
    await expect(page.getByTestId('landing-newest')).toBeVisible();
    const at = `home at ${width}`;
    const parts = await sections(page);
    // 11. One unit: every direct section has the page's left and right edge.
    for (const part of parts) {
      expect(Math.abs(part.left - parts[0].left), `${at}: left edge`).toBeLessThanOrEqual(1);
      expect(Math.abs(part.right - parts[0].right), `${at}: right edge`).toBeLessThanOrEqual(1);
    }
    // 12. One gap: 20 between sections, the close the last of them.
    for (const [index, part] of parts.slice(1).entries()) {
      const gap = part.top - parts[index].bottom;
      expect(Math.abs(gap - 20), `${at}: gap above ${index + 2} is ${gap}`).toBeLessThanOrEqual(2);
    }
    // 13. Height: under 5,300 at 1568 and under 10,800 on a phone (the identity1210 redraw, what the site is under the
    // hello and Who I am in 01 Verified: 5,218 and 10,676; the strengths1201 picture before it, 4,785 and 9,964).
    const tall = await page.evaluate(() => document.documentElement.scrollHeight);
    if (width === 1568) expect(tall, `${at}: page height`).toBeLessThan(5300);
    if (width === 390) expect(tall, `${at}: page height`).toBeLessThan(10800);
    // 16. Start here: four doors in one row of one height from 1280; two by two under it.
    const doors = await boxes(page, '[data-testid="landing-start"] li');
    expect(doors).toHaveLength(4);
    const firstRow = doors.filter((door) => Math.abs(door.top - doors[0].top) <= 1);
    expect(firstRow.length, `${at}: doors across`).toBe(width >= 1280 ? 4 : 2);
    for (const door of firstRow)
      expect(
        Math.abs(door.height - firstRow[0].height),
        `${at}: doors share a height`
      ).toBeLessThanOrEqual(1);
    // 17. The four moves stand on the proof tiles' left and right edges and above them at every width (ADR: One layout
    // on every page, moves first); from 1280, beside the side, the side ends on the tiles' bottom line.
    // The pills themselves, so a row that is wider than its last pill does not pass; the ones drawn (on a phone the
    // auction move is not, idmobile1211).
    const proof = (await page.locator('[data-mock="home-proof"]').boundingBox())!;
    const row = (await page.locator('[data-mock="home-moves"]').boundingBox())!;
    const pills = (await boxes(page, '[data-mock="home-moves"] > a')).filter((pill) => pill.height);
    const left = Math.min(...pills.map((pill) => pill.left));
    const right = Math.max(...pills.map((pill) => pill.right));
    expect(Math.abs(left - proof.x), `${at}: the moves' left edge`).toBeLessThanOrEqual(2);
    expect(
      Math.abs(right - (proof.x + proof.width)),
      `${at}: the moves' right edge`
    ).toBeLessThanOrEqual(2);
    expect(row.y + row.height, `${at}: the moves above the tiles`).toBeLessThanOrEqual(proof.y);
    if (width >= 1280) {
      const side = (await page.locator('[data-mock="hero-side"]').boundingBox())!;
      expect(
        Math.abs(side.y + side.height - (proof.y + proof.height)),
        `${at}: the side ends on the tiles' bottom`
      ).toBeLessThanOrEqual(2);
    }
    // 15. Nothing scrolls sideways at any width.
    const sideways = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth
    );
    expect(sideways, `${at}: sideways`).toBeLessThanOrEqual(0);
    // 14 and 15. The primary move is on the first screen at every width but 1024 by 768: 1280 by 800 is a laptop's
    // window (ADR: One layout on every page); at 390 by 844 the first proof tile starts on it too
    // (idmobile1211: the moves in two rows, the tile at 806 in its picture, 938 before).
    if (width !== 1024)
      expect(
        await bottomOf(page, 'landing-primary'),
        `${at}: the primary move`
      ).toBeLessThanOrEqual(height);
    // From the factory page on, the factory strip stands over Check my work on a phone (ADR: The software factory is
    // a page of its own), so the first proof tile starts within the strip's height of the first screen, and the
    // primary move starts by 800.
    if (width === 390) {
      const strip = (await page.locator('[data-mock="home-strip"]').boundingBox())!;
      expect(
        proof.y,
        `${at}: the first proof tile starts within the strip of the first screen`
      ).toBeLessThan(height + strip.height + 8);
      const primaryTop = (await page.getByTestId('landing-primary').boundingBox())!.y;
      expect(primaryTop, `${at}: the primary starts by 800`).toBeLessThanOrEqual(800);
    }
  }
});

// The posts beside the voices, squared up (the squareup1202 picture, four voices since fourvoices1202): from 1280 the
// two heads share one line with both links in them, the four voices split the three posts' height into four equal
// rows with equal gaps, the first voice's top is the first post's and the last voice's bottom the last post's.
/** Three made-up posts shaped as the live ones are: a title of two lines and a summary of up to four. */
const LIVE_SHAPED = [
  made(
    'a-made-up-newest-post',
    'A made-up newest post whose title runs onto a second line, as the live ones do',
    1,
    {
      summary:
        'A made-up summary as long as the live posts carry: it says what was measured, what the vendor claimed, how far apart the two numbers were, and what that means for the people who buy the thing, for the teams who build on it and for the market it sells into this year.',
    }
  ),
  made(
    'a-made-up-second-post',
    'A made-up second post whose title also runs onto a second line',
    3,
    {
      summary:
        'A second made-up summary of the same length: what happened on the day, how the tooling broke, what was put in front of it so it could not happen again, and what the lesson was for the people who lead that kind of work.',
    }
  ),
  made(
    'a-made-up-third-post',
    'A made-up third post with a title that takes two lines as well',
    6,
    {
      summary:
        'A third made-up summary that runs about as long as the others: who checked the work, how they graded it without knowing whose it was, and what the grades say about checking work.',
    }
  ),
];

/**
 * The posts' height with three voices beside them, read off LIVE_SHAPED at 1280 and 1440 on acdc0fe (1.0.5.252) before
 * the fourth voice came: each post 198.5, the column from the first post's top to the last post's bottom 619.5 (the
 * live page read 199 and 619 that day). The fourth voice must not make the posts taller.
 */
const POST_HEIGHT = 198.5;
const POSTS_COLUMN = 619.5;

/** Where a link's words sit: the bottom of its first line of text, the same for two links in one font size. */
async function wordsBottom(page: Page, selector: string): Promise<number> {
  return page.locator(selector).evaluate((link) => {
    const words = document.createRange();
    words.selectNodeContents(link.firstChild!);
    return words.getBoundingClientRect().bottom;
  });
}

for (const [width, height] of [
  [1280, 900],
  [1440, 900],
] as const) {
  test(`at ${width} the four voices split the three posts' height, both columns end on one line, both links in the heads`, async ({
    page,
  }) => {
    await answerBlog(page, LIVE_SHAPED);
    await page.setViewportSize({ width, height });
    await openTheYard(page, '/');
    const at = `home at ${width}`;
    await expect(page.getByTestId('landing-voices-list').getByTestId('voice')).toHaveCount(4);
    await expect(page.getByTestId('landing-latest').getByTestId('blog-mini')).toHaveCount(3);
    const posts = await boxes(page, '[data-testid="landing-latest"] [data-testid="blog-mini"]');
    const voices = await boxes(page, '[data-testid="landing-voices"] [data-testid="voice"]');
    // The posts as tall as they were with three voices beside them.
    for (const [index, post] of posts.entries())
      expect(
        Math.abs(post.height - POST_HEIGHT),
        `${at}: post ${index + 1}'s height is ${post.height}`
      ).toBeLessThanOrEqual(2);
    expect(
      Math.abs(posts[2].bottom - posts[0].top - POSTS_COLUMN),
      `${at}: the posts' column`
    ).toBeLessThanOrEqual(2);
    // The voices start on the first post's top and end on the last post's bottom, three equal gaps between them.
    expect(
      Math.abs(voices[0].top - posts[0].top),
      `${at}: the first voice's top`
    ).toBeLessThanOrEqual(1);
    expect(
      Math.abs(voices[3].bottom - posts[2].bottom),
      `${at}: the last voice's bottom`
    ).toBeLessThanOrEqual(1);
    const gaps = voices.slice(1).map((voice, index) => voice.top - voices[index].bottom);
    for (const gap of gaps)
      expect(Math.abs(gap - gaps[0]), `${at}: the gaps between voices ${gaps}`).toBeLessThanOrEqual(
        1
      );
    // Every quote shown whole, or cut at three lines and never fewer, and every signature inside its tile.
    const pulls = await page
      .getByTestId('landing-voices')
      .getByTestId('voice')
      .evaluateAll((all) =>
        all.map((voice) => {
          const pull = voice.querySelector<HTMLElement>('[data-testid="voice-pull"]')!;
          const clamp = getComputedStyle(pull).webkitLineClamp;
          const sig = pull.nextElementSibling!.getBoundingClientRect();
          return {
            cut: pull.scrollHeight - pull.clientHeight,
            clamp: clamp === 'none' ? null : Number(clamp),
            past: sig.bottom - voice.getBoundingClientRect().bottom,
          };
        })
      );
    for (const [index, pull] of pulls.entries()) {
      const name = `${at}: voice ${index + 1}`;
      if (pull.clamp === null) expect(pull.cut, `${name}'s quote is whole`).toBeLessThanOrEqual(1);
      else expect(pull.clamp, `${name}'s quote keeps three lines`).toBeGreaterThanOrEqual(3);
      expect(pull.past, `${name}'s signature inside its tile`).toBeLessThanOrEqual(1);
    }
    const [latest, said] = await boxes(
      page,
      '[data-testid="landing-latest"], [data-testid="landing-voices"]'
    );
    expect(
      Math.abs(latest.bottom - said.bottom),
      `${at}: the columns' bottoms`
    ).toBeLessThanOrEqual(1);
    // The way to every recommendation is in the 06 head, on the line "All posts" is on in the 05 head.
    await expect(
      page
        .getByTestId('landing-voices')
        .locator('header')
        .getByTestId('landing-recommendations-all')
    ).toHaveCount(1);
    const recs = await wordsBottom(page, '[data-testid="landing-recommendations-all"]');
    const all = await wordsBottom(page, '[data-testid="landing-latest"] header button');
    expect(Math.abs(recs - all), `${at}: the two links on one line`).toBeLessThanOrEqual(2);
  });
}

test('at 390 the posts and the voices stack, every card shown and the 06 link in its head', async ({
  page,
}) => {
  await answerBlog(page, POSTS);
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/');
  await expect(page.getByTestId('landing-voices-list').getByTestId('voice')).toHaveCount(4);
  const [latest, said] = await boxes(
    page,
    '[data-testid="landing-latest"], [data-testid="landing-voices"]'
  );
  expect(said.top, 'the voices under the posts').toBeGreaterThanOrEqual(latest.bottom);
  expect(Math.abs(said.left - latest.left), 'one column').toBeLessThanOrEqual(1);
  const cards = page.locator(
    '[data-testid="landing-latest"] [data-testid="blog-mini"], [data-testid="landing-voices"] [data-testid="voice"]'
  );
  await expect(cards).toHaveCount(7);
  for (const card of await cards.all()) {
    await card.scrollIntoViewIfNeeded();
    await expect(card).toBeVisible();
  }
  await expect(
    page.getByTestId('landing-voices').locator('header').getByTestId('landing-recommendations-all')
  ).toHaveCount(1);
});

// 14. At 1568 by 900: the name line, the heading, his photo, what the site is, the primary move, the lead quote and the
// newest post are on the first screen (profileaudit1127: the live readings stand under the gate card now; identity1210:
// the block that says what the site is moved the moves down 112 px, so the first screen is the redraw's 900).
test('at 1568 by 900 the first screen says who this is, what he claims, what the site is, what to press and the newest post', async ({
  page,
}) => {
  await answerBlog(page, POSTS);
  await page.setViewportSize({ width: 1568, height: 900 });
  await openTheYard(page, '/');
  for (const shown of ['landing-name', 'landing-primary', 'landing-lead-quote', 'landing-newest'])
    expect(await bottomOf(page, shown), shown).toBeLessThanOrEqual(900);
  const what = (await page.locator('[data-mock="whatthis"]').boundingBox())!;
  expect(what.y + what.height, 'what the site is').toBeLessThanOrEqual(900);
  const photo = (await page.locator('[data-mock="hello"] img').boundingBox())!;
  expect(photo.y + photo.height, 'his photo').toBeLessThanOrEqual(900);
  await expect(page.getByRole('heading', { level: 1 })).toBeInViewport();
  await expect(page.getByTestId('landing-name')).toHaveText(
    /Steven Stout\s*\/\s*Staff \.NET engineer\s*\/\s*Remote/
  );
  await expect(page.getByTestId('landing-primary')).toHaveAttribute('href', '/?view=review');
  // The newest post: its badge by the sidebar's own rule, its title, one link to the post.
  const newest = page.getByTestId('landing-newest');
  await expect(newest).toContainText('New post');
  await expect(newest).toContainText(POSTS[0].title);
  await expect(newest).toHaveAttribute('href', `/blog/${POSTS[0].slug}`);
  await page.getByTestId('landing-primary').click();
  await expect(page).toHaveURL(/\?view=review$/);
});

// No post, or a read that fails: the newest-post line is not drawn.
test('the newest-post line is not drawn when the blog has no post', async ({ page }) => {
  await answerBlog(page, []);
  await openTheYard(page, '/');
  await expect(page.getByTestId('landing-primary')).toBeVisible();
  await expect(page.getByTestId('landing-newest')).toHaveCount(0);
});

// The dock: under 640 only, off at load, on once the moves have left the window, and the last section clear of it;
// the close's Talk about a role opens the booking sheet.
test('on a phone the home page’s dock comes on after the moves, and Talk about a role opens the sheet', async ({
  page,
}) => {
  await page.route('**/api/go/book', (route) => route.fulfill({ status: 204 }));
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/');
  const dock = page.getByTestId('review-dock');
  await expect(dock).toHaveAttribute('data-on', 'false');
  await expect(dock).toBeHidden();
  await page.getByTestId('landing-start').scrollIntoViewIfNeeded();
  await expect(dock).toHaveAttribute('data-on', 'true');
  await expect(dock.getByRole('link', { name: 'Check my work' })).toHaveAttribute(
    'href',
    '/?view=review'
  );
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  const last = await page.getByTestId('review-close').boundingBox();
  const bar = await dock.boundingBox();
  expect(last!.y + last!.height, 'the last section clears the dock').toBeLessThanOrEqual(
    bar!.y + 1
  );
  await page.getByTestId('review-close').getByRole('link', { name: 'Talk about a role' }).click();
  await expect(page.getByTestId('book-sheet')).toBeVisible();
  await expect(dock).toHaveCount(0);
});

// The sales look on the home page (ADR: The sales pages set the site's look), from the saleshome1120 picture: the first row's
// four moves in order, on a phone the primary the row's width and Resume and Talk about a role side by side under it,
// the auction move not drawn (idmobile1211); the band is the dark live panel, its head and LIVE tag over
// four readings, four across at a desk and two by two on a phone; every section numbered 01 to 08; the close asks the
// review route's question, its heading for a screen reader still "Next step".
for (const [width, height] of [
  [1440, 900],
  [390, 844],
] as const) {
  test(`at ${width} the first row has four moves and the band is the dark live panel`, async ({
    page,
  }) => {
    await page.route('**/api/go/book', (route) => route.fulfill({ status: 204 }));
    // A reading with every figure in it, answered here (RULE 79): the local API has no bill and no answer time to read.
    const now = Date.now();
    await page.route('**/api/pulse', (route) =>
      route.fulfill({
        json: {
          usual_p95_ms_24h: 396,
          requests_24h: 24_441,
          month_to_date: 43.92,
          forecast_month: 78.04,
          currency: 'USD',
          cost_read_at_ms: now,
          uptime_seconds: 420,
          version: '1.0.5.137',
          commit: '1a239a2',
          read_at_ms: now,
          people_all_time: 1_312,
          people_new_by_day: [3, 5, 8],
          counted_from: '2026-10-24',
          visits_all_time: 4_042,
          visits_from: '2026-09-13',
          visits_by_day: [10, 20, 30, 25],
        },
      })
    );
    await answerBlog(page, POSTS);
    await page.setViewportSize({ width, height });
    await openTheYard(page, '/');
    const row = page.locator('[data-mock="home-moves"]');
    const moves = row.locator(':scope > a');
    await expect(moves).toHaveText([
      /^Check my work in 2 minutes/,
      /Resume \(PDF\)$/,
      'Talk about a role',
      'Open the auction demo',
    ]);
    await expect(moves.nth(2)).toHaveAttribute('href', '/api/go/book');
    await expect(moves.nth(2)).toHaveClass(/op-pill-secondary/);
    await expect(moves.nth(3)).toHaveAttribute('href', '/?view=inventory');
    await expect(moves.nth(3)).toHaveClass(/op-pill-secondary/);
    const rowBox = (await row.boundingBox())!;
    // Each button drawn a thumb tall.
    const drawn = width === 390 ? (await moves.all()).slice(0, 3) : await moves.all();
    for (const move of drawn) {
      const box = (await move.boundingBox())!;
      expect(box.height, 'a move is a thumb tall').toBeGreaterThanOrEqual(44);
    }
    if (width === 390) {
      // Two rows: the primary the row's width, the resume and Talk about a role halves of the row under it, side by
      // side; the auction move stays in the page and is not drawn, the card's Car auction demo door going there.
      await expect(moves.nth(3)).toBeHidden();
      const [primary, resume, book] = await Promise.all(
        drawn.map(async (move) => (await move.boundingBox())!)
      );
      expect(
        Math.abs(primary.width - rowBox.width),
        'the primary the row’s width'
      ).toBeLessThanOrEqual(1);
      expect(Math.abs(resume.y - book.y), 'Resume and Talk on one row').toBeLessThanOrEqual(1);
      expect(resume.y, 'under the primary').toBeGreaterThanOrEqual(primary.y + primary.height);
      expect(Math.abs(resume.x - rowBox.x), 'the resume on the left edge').toBeLessThanOrEqual(1);
      expect(
        Math.abs(book.x + book.width - (rowBox.x + rowBox.width)),
        'Talk on the right edge'
      ).toBeLessThanOrEqual(1);
      // The factory strip stands first in the row on a phone; the moves' two rows start at the primary.
      expect(rowBox.y + rowBox.height - primary.y, 'two rows, not four').toBeLessThanOrEqual(110);
    }
    if (width === 1440) {
      // The four buttons share one line over the head's tiles (squaremoves1201; moves first since layout1222).
      const tops = await moves.evaluateAll((all) => all.map((a) => a.getBoundingClientRect().top));
      for (const top of tops.slice(1)) expect(Math.abs(tops[0] - top)).toBeLessThanOrEqual(4);
    }

    const band = page.getByTestId('pulse-band');
    await expect(band).toHaveAttribute('data-mock', 'live-panel');
    await expect(band).toHaveClass(/op-live-panel/);
    expect(await band.evaluate((e) => getComputedStyle(e).backgroundImage)).toContain(
      'linear-gradient'
    );
    await expect(band.locator('.op-live-head')).toHaveText(/TheYard, right now\s*Live/);
    const values = band.locator('[data-mock="live-value"]');
    await expect(values).toHaveCount(4);
    // On the dark ground the figures are white and the labels the header's quiet ink.
    for (const value of await values.all())
      expect(await value.evaluate((e) => getComputedStyle(e).color)).toBe('rgb(255, 255, 255)');
    const columns = await band
      .locator(':scope > article')
      .evaluateAll(
        (all) => new Set(all.map((a) => Math.round(a.getBoundingClientRect().left))).size
      );
    expect(columns, `${width}: instruments across`).toBe(width === 390 ? 2 : 4);

    await expect(page.getByTestId('landing-latest')).toBeVisible();
    await expect(page.locator('[data-mock="section-num"]')).toHaveText([
      '01',
      '02',
      '03',
      '04',
      '05',
      '06',
      '07',
      '08',
      '09',
      '10',
      '11',
    ]);
    const close = page.getByTestId('review-close');
    await expect(close).toHaveAttribute('data-form', 'home');
    await expect(close.locator('[data-mock="close-question"]')).toHaveText(
      /11\s*What has to work, where is it today, and what does success look like\?/
    );
    await expect(close.getByRole('heading', { level: 2 })).toHaveText('Next step');

    // The first row's Talk about a role opens the booking sheet, as the close's does.
    await moves.nth(2).click();
    await expect(page.getByTestId('book-sheet')).toBeVisible();
  });
}
// The six gold squares in what the site is wave forever, one after another (idmobile1211, ADR-157's addendum on the
// moving squares): each a real element so the browser counts its motion, six seconds a loop, the words still. A reader
// who asks for less motion sees them stand.
test('the what-this-is squares keep moving, and the words beside them do not', async ({
  browser,
}) => {
  const context = await browser.newContext({
    reducedMotion: 'no-preference',
    viewport: { width: 390, height: 844 },
  });
  const page = await context.newPage();
  await openTheYard(page, '/');
  const squares = page.locator('[data-mock="whatthis-item"] > [data-mock="whatthis-square"]');
  await expect(squares).toHaveCount(6);
  const motion = await squares.evaluateAll((all) =>
    all.map((square) => {
      const style = getComputedStyle(square);
      return {
        running: square.getAnimations().length,
        loops: style.animationIterationCount,
        takes: style.animationDuration,
        hidden: square.getAttribute('aria-hidden'),
      };
    })
  );
  for (const square of motion)
    expect(square).toEqual({ running: 1, loops: 'infinite', takes: '6s', hidden: 'true' });
  const still = await page
    .locator('[data-mock="whatthis-item"] a')
    .evaluateAll((all) => all.map((link) => link.getAnimations({ subtree: true }).length));
  expect(still).toEqual([0, 0, 0, 0, 0, 0]);
  await context.close();
});

test('with reduced motion the what-this-is squares stand still', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await openTheYard(page, '/');
  const squares = page.locator('[data-mock="whatthis-square"]');
  await expect(squares).toHaveCount(6);
  expect(
    await squares.evaluateAll((all) => all.map((square) => square.getAnimations().length))
  ).toEqual([0, 0, 0, 0, 0, 0]);
});

// On the narrowest phone the two half-width moves still say their words on one line, inside the pill.
test('at 360 Resume (PDF) and Talk about a role each sit on one line inside their pill', async ({
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 780 });
  await openTheYard(page, '/');
  for (const id of ['landing-resume', 'landing-book']) {
    const move = page.getByTestId(id);
    const fit = await move.evaluate((a) => ({
      inside: a.scrollWidth <= a.clientWidth,
      tall: a.clientHeight,
    }));
    expect(fit.inside, `${id} fits its pill`).toBe(true);
    expect(fit.tall, `${id} is one line`).toBeLessThanOrEqual(50);
  }
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth
  );
  expect(sideways, 'nothing scrolls sideways at 360').toBeLessThanOrEqual(0);
});
// #endregion home-look

// #region the-dial-the-tiles-the-targets
test('the latency dial runs to 1,000 ms and its needle sits inside the scale, whatever the reading', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  for (const p95 of [188, 426, 2400]) {
    await page.route('**/api/pulse', async (route) => {
      const answer = await (await route.fetch()).json();
      await route.fulfill({ json: { ...answer, usual_p95_ms_24h: p95 } });
    });
    await openTheYard(page, '/');
    const scale = page.locator('[data-testid="pulse-latency"] svg');
    await expect(scale).toHaveAttribute('aria-label', `${p95} milliseconds on a scale to 1,000`);
    await expect(scale.locator('text')).toHaveText(['0', '250', '500', '750', '1,000']);
    const needle = Number(await scale.locator('circle').getAttribute('cx'));
    expect(needle).toBeGreaterThanOrEqual(2);
    expect(needle).toBeLessThanOrEqual(318);
    expect(needle).toBeCloseTo(2 + 316 * Math.min(p95 / 1000, 1), 1);
    await page.unroute('**/api/pulse');
  }
});

test('the stack tiles never read a figure on its way: the text is the final number while the count plays', async ({
  browser,
}) => {
  const context = await browser.newContext({
    reducedMotion: 'no-preference',
    viewport: { width: 1440, height: 900 },
  });
  const page = await context.newPage();
  // Every value each tile's text ever held, frame by frame, from the first paint.
  await page.addInitScript(() => {
    const seen: Record<string, string[]> = {};
    (window as unknown as { __seen: typeof seen }).__seen = seen;
    const look = () => {
      for (const key of ['tests', 'records', 'stores']) {
        const text = document
          .querySelector(`[data-testid="landing-proof-${key}"] span span`)
          ?.textContent?.trim();
        if (text) (seen[key] ??= []).push(text);
      }
      requestAnimationFrame(look);
    };
    requestAnimationFrame(look);
  });
  await openTheYard(page, '/');
  await expect(page.getByTestId('landing-proof')).toHaveAttribute('data-state', 'ready');
  await page.waitForTimeout(800);
  const seen = await page.evaluate(
    () => (window as unknown as { __seen: Record<string, string[]> }).__seen
  );
  for (const key of ['tests', 'records', 'stores']) {
    expect(seen[key]?.length, key).toBeGreaterThan(0);
    expect(new Set(seen[key]), `${key} read only its final figure`).toEqual(
      new Set([seen[key].at(-1)])
    );
  }
  // "store" agrees with its number.
  await expect(page.getByTestId('landing-proof-stores')).not.toContainText(/\b1 stores\b/);
  await context.close();
});

test('the stack tiles carry their final numbers in the HTML the rendering service sends', async ({
  page,
}) => {
  // The service runs in the gate, beside the built site; elsewhere nothing answers on 5220 (drawn.spec).
  if (!process.env.YARD_RENDER) return;
  const html = await (await page.request.get('http://localhost:5220/')).text();
  expect(html).toContain('data-testid="landing-proof" data-state="ready"');
  const figures = [
    ...html.matchAll(/data-testid="landing-proof-(\w+)"[\s\S]*?<span>([^<]*)<\/span>/g),
  ].map((match) => [match[1], match[2].trim()]);
  expect(figures.map(([key]) => key)).toEqual(['tests', 'records', 'stores']);
  for (const [key, figure] of figures) expect(figure, key).toMatch(/^\d[\d,]*$/);
});

test('on a phone the chart link, Read the post and All posts are a thumb tall', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await answerBlog(page, POSTS);
  await openTheYard(page, '/');
  const targets = [
    page.locator('main a[href="/?doc=quality"]').first(),
    page.getByTestId('landing-latest').getByRole('button', { name: /^All posts/ }),
    page
      .getByTestId('landing-latest')
      .getByRole('button', { name: /^Read the post/ })
      .first(),
  ];
  for (const target of targets) {
    await target.scrollIntoViewIfNeeded();
    expect((await target.boundingBox())!.height).toBeGreaterThanOrEqual(24);
  }
});
// #endregion the-dial-the-tiles-the-targets
