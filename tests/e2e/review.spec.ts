import { expect, test, type Page } from '@playwright/test';
import { REVIEW_STOPS } from '../../src/lib/reviewStops';
import { CURRENT_KEY, REACHED_KEY } from '../../src/lib/reviewProgress';
import { proofFigures, type TestSummary } from '../../src/lib/landingProof';
import { cardAddress } from '../../src/lib/recommendationsPage';
import { VOICES } from '../../src/lib/voices';
import { AI_TEAMS } from '../../src/lib/aiTeams';
import { openTheYard } from './app';
import { answerBlog, made } from './blogFake';
import { fadedContent, quietWordsOnTheBareGround } from './glass';

// #region review
/**
 * The review route (ADR: Ten minutes, seven stops, and the addendum on one unit): its row in the rail
 * directly under Home, the tour's eight compact cells, a cell opened counted and ticked and kept across
 * a reload on this browser, Start over clearing it, the close with its three buttons, the page on the
 * shared glass at a phone's width with nothing sideways, the ways to reach Steven on the close and
 * About, its tagged open reported under its own path, and its short door keeping the code.
 */
async function freshRoute(page: Page) {
  await page.addInitScript(
    ([current, reached]) => {
      if (sessionStorage.getItem('review-spec-cleared') === null) {
        localStorage.removeItem(current);
        localStorage.removeItem(reached);
        sessionStorage.setItem('review-spec-cleared', '1');
      }
    },
    [CURRENT_KEY, REACHED_KEY]
  );
}

/** The first screen's claim (ADR: The review route gives a reason before it asks). */
const CLAIM = 'Production .NET that stays up. Built with AI, measured on every version.';

/** Three made-up posts, so the review route's blog row is drawn whatever the local store holds. */
const POSTS = [
  made('a-made-up-newest-post', 'A made-up newest post', 1),
  made('a-made-up-second-post', 'A made-up second post', 3),
  made('a-made-up-third-post', 'A made-up third post', 6),
];

const cell = (page: Page, index: number) =>
  page.getByTestId(`review-tour-${REVIEW_STOPS[index].key}`);

test('the rail row under Home opens the review route', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await openTheYard(page, '/');
  const rail = page.getByTestId('side-rail');
  const rows = (await rail.locator('button, a').allInnerTexts()).map((text) => text.trim());
  const home = rows.indexOf('Home');
  expect(home).toBeGreaterThan(-1);
  expect(rows[home + 1]).toBe('Check my work');
  expect(rows[home + 2]).toContain('Blog');
  expect(rows).toContain('Sign in');
  expect(rows).toContain('Admin');
  await rail.getByRole('button', { name: 'Check my work' }).click();
  await expect(page).toHaveURL(/\?view=review$/);
  await expect(page.getByTestId('view-announcement')).toHaveText('Production .NET that stays up');
  await expect(page.getByRole('heading', { level: 1, name: CLAIM })).toBeVisible();
  // A stranger reading the route is not shown Sign in or Admin; Home, the doors and the links out stay.
  await expect(rail.getByRole('button', { name: 'Sign in', exact: true })).toHaveCount(0);
  await expect(rail.getByRole('button', { name: 'Admin', exact: true })).toHaveCount(0);
  for (const kept of ['Home', 'Check my work', 'Inventory'])
    await expect(rail.getByRole('button', { name: kept, exact: true })).toHaveCount(1);
  await page.goBack();
  await expect(page.getByTestId('landing')).toBeVisible();
  await expect(rail.getByRole('button', { name: 'Admin', exact: true })).toHaveCount(1);
});

test('a tour cell opened counts once, ticks its ring and is kept across a reload; Start over clears the place', async ({
  page,
}) => {
  const stops: number[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { stop?: number };
    if (typeof body.stop === 'number' && body.stop > 0) stops.push(body.stop);
    await route.fulfill({ status: 204 });
  });
  await page.setViewportSize({ width: 1440, height: 900 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  await expect(page.getByTestId('review-tour').locator('li')).toHaveCount(8);
  await expect(page.getByTestId('review-tour-seen')).toHaveText('0 of 7 seen.');
  await expect(cell(page, 1)).toHaveAttribute('data-reached', 'false');

  await cell(page, 1).click();
  await expect(page).toHaveURL(/\/$/);
  await page.goBack();
  await expect(cell(page, 1)).toHaveAttribute('data-reached', 'true');
  await expect(page.getByTestId('review-tour-seen')).toHaveText('1 of 7 seen.');
  await expect.poll(() => stops).toEqual([2]);

  await page.reload();
  await expect(cell(page, 1)).toHaveAttribute('data-reached', 'true');
  await page.getByRole('button', { name: 'Start over' }).click();
  await expect(page.getByTestId('review-tour-seen')).toHaveText('0 of 7 seen.');
  await expect(cell(page, 1)).toHaveAttribute('data-reached', 'false');
});

test('the close carries no voice, only its buttons, and the close and About both say how to reach Steven, as links', async ({
  page,
}) => {
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  const close = page.getByTestId('review-close');
  // 10 Talk: the closing question names the section, its badge before it (the sales1120 picture; 10 since Keep going).
  await expect(close).toHaveAttribute('id', 'talk');
  await expect(close).toHaveAccessibleName(
    /What has to work, where is it today, and what does success look like\?/
  );
  await expect(close.locator('[data-mock="section-num"]')).toHaveText('10');
  await expect(close).toContainText(
    'Talk about a role starts an email to me with those three questions in it, and I answer with a time.'
  );
  await expect(close).not.toContainText('That is the work');
  await expect(close.getByTestId('voice')).toHaveCount(0);
  await expect(close.getByRole('link', { name: 'Talk about a role' })).toHaveAttribute(
    'href',
    '/api/go/book'
  );
  await expect(close.getByRole('link', { name: 'Resume (PDF)' })).toHaveAttribute(
    'href',
    '/resume?pdf=1'
  );
  await expect(close.getByRole('link', { name: 'Message me on LinkedIn' })).toHaveAttribute(
    'href',
    /^https:\/\/www\.linkedin\.com\/in\/stevenwstout\/?$/
  );
  await expect(close.getByRole('link', { name: 'Email Steven' })).toHaveCount(0);
  // profile1110-f2: a manager who finished the ten minutes had no link to write to him; About keeps both, in the
  // site's one closing row, where Talk about a role is the email.
  await page.goto('/about');
  const about = page.getByRole('article');
  await expect(about.getByRole('link', { name: 'Talk about a role' })).toHaveAttribute(
    'href',
    '/api/go/book'
  );
  await expect(about.getByRole('link', { name: 'Message me on LinkedIn' })).toHaveAttribute(
    'href',
    /^https:\/\/www\.linkedin\.com\/in\/stevenwstout\/?$/
  );
});

// The resume is the one gold button (the quality1120 picture): on the first screen as tall as the primary move, in the
// close beside Book, in the phone's dock, each the row's width on a phone like its siblings, its address, action and
// report kept.
for (const [width, height] of [
  [1440, 900],
  [390, 844],
] as const) {
  test(`at ${width} the resume is the gold button on the first screen, in the close and in the dock`, async ({
    page,
  }) => {
    const actions: string[] = [];
    await page.route('**/api/review/reached', async (route) => {
      const body = route.request().postDataJSON() as { action?: string };
      if (body.action) actions.push(body.action);
      await route.fulfill({ status: 204 });
    });
    await page.route('**/resume?pdf=1', (route) => route.fulfill({ status: 204 }));
    await page.setViewportSize({ width, height });
    await freshRoute(page);
    await openTheYard(page, '/?view=review');
    const first = page.getByTestId('review-resume');
    const close = page.getByTestId('review-close-resume');
    for (const resume of [first, close]) {
      await expect(resume).toHaveClass(/\bop-pill-resume\b/);
      await expect(resume).toHaveAttribute('href', '/resume?pdf=1');
      await expect(resume).toHaveAttribute('data-action', 'review.resume');
      await expect(resume).toHaveAccessibleName('Resume (PDF)');
      await expect(resume.locator('svg')).toHaveCount(1);
      expect(
        await resume.evaluate((each) => getComputedStyle(each).backgroundImage),
        'the gold face'
      ).toContain('linear-gradient');
    }
    const proof = (await page.getByTestId('review-proof').boundingBox())!;
    const face = (await first.boundingBox())!;
    expect(Math.abs(face.height - proof.height), 'as tall as the primary move').toBeLessThanOrEqual(
      1
    );
    if (width < 640) {
      // See the work spans the row and Resume (PDF) shares the next with Talk about a role, half each (easyyes1205).
      const next = (await page.getByTestId('review-book').boundingBox())!;
      expect(Math.abs(face.y - next.y), 'on Book’s row').toBeLessThanOrEqual(1);
      expect(Math.abs(face.width - next.width), 'as wide as Book').toBeLessThanOrEqual(1);
      expect(Math.abs(face.x - proof.x), 'at the row’s left edge').toBeLessThanOrEqual(1);
      expect(face.y, 'under See the work').toBeGreaterThan(proof.y + proof.height - 1);
      const book = (await page
        .getByTestId('review-close')
        .getByRole('link', { name: 'Talk about a role' })
        .boundingBox())!;
      const end = (await close.boundingBox())!;
      expect(Math.abs(end.width - book.width), 'the close’s row width').toBeLessThanOrEqual(1);
      await page.getByTestId('review-path').scrollIntoViewIfNeeded();
      const dock = page.getByTestId('review-dock');
      await expect(dock).toHaveAttribute('data-on', 'true');
      await expect(page.getByTestId('dock-resume')).toHaveClass(/\bop-pill-resume\b/);
      await expect(page.getByTestId('dock-resume')).toHaveAttribute('href', '/resume?pdf=1');
    } else {
      expect(Math.abs(face.y - proof.y), 'on the primary move’s row').toBeLessThanOrEqual(1);
    }
    await first.click({ modifiers: ['ControlOrMeta'] });
    await expect.poll(() => actions).toContain('resume');
  });
}

// Every door on the first screen (easyyes1205, Steve 12/5: "the other pages should be obvious once they land"): the gold
// Resume (PDF) and the roles card's five, all inside the first screen of a phone and of a desk, each reporting its own
// action with the code the page opened on.
for (const [width, height] of [
  [390, 844],
  [1440, 900],
] as const) {
  test(`at ${width} by ${height} all six doors are on the first screen and each reports its action`, async ({
    page,
  }) => {
    const actions: string[] = [];
    await page.route('**/api/review/reached', async (route) => {
      const body = route.request().postDataJSON() as { action?: string };
      if (body.action) actions.push(body.action);
      await route.fulfill({ status: 204 });
    });
    await page.setViewportSize({ width, height });
    await freshRoute(page);
    await openTheYard(page, '/?view=review');
    const doors = page.locator('[data-mock="roles"] [data-mock="doors"] [data-mock="door"]');
    await expect(doors).toHaveText([
      'Recommendations',
      'About Steven',
      'GitHub',
      'LinkedIn',
      'Blog',
    ]);
    await expect(page.locator('[data-mock="doors"]')).toHaveAttribute(
      'aria-label',
      'Go straight to'
    );
    for (const door of [page.locator('[data-mock="door-resume"]'), ...(await doors.all())]) {
      const box = (await door.boundingBox())!;
      expect(
        box.y,
        `${await door.textContent()} starts on the first screen`
      ).toBeGreaterThanOrEqual(0);
      expect(
        box.y + box.height,
        `${await door.textContent()} ends on the first screen`
      ).toBeLessThanOrEqual(height);
    }
    // Each press reports; the address is not followed, so no page outside the site is opened.
    for (const door of await doors.all())
      await door.evaluate((each) => {
        each.addEventListener('click', (event) => event.preventDefault(), { once: true });
        (each as HTMLAnchorElement).click();
      });
    await expect
      .poll(() => actions)
      .toEqual(expect.arrayContaining(['recommendations', 'about', 'github', 'linkedin', 'blog']));
  });
}

test('every tour cell opens the site’s own address in place, and the last opens the sidebar', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await freshRoute(page);
  await page.addInitScript(() => localStorage.removeItem('theyard.rail'));
  await openTheYard(page, '/?view=review');
  for (const [index, entry] of REVIEW_STOPS.entries()) {
    await expect(cell(page, index)).toHaveAttribute('href', entry.address);
    await expect(cell(page, index)).not.toHaveAttribute('target', '_blank');
    await expect(cell(page, index)).toContainText(entry.title);
  }
  const frame = page.locator('[data-rail]').first();
  await expect(frame).toHaveAttribute('data-rail', 'collapsed');
  await page.getByTestId('review-tour-rest').click();
  await expect(frame).toHaveAttribute('data-rail', 'open');
});

test('a stop that names an Admin card opens with that card in view, not under the tiles (MASTER-PLAN-2026-11-17 V1)', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const named = REVIEW_STOPS.filter((each) => /[?&]card=/.test(each.address));
  expect(named.length).toBeGreaterThan(0);
  for (const each of named) {
    const card = new URLSearchParams(each.address.split('?')[1]).get('card');
    await openTheYard(page, each.address);
    const open = page.locator(`[data-testid="bench-open"][data-card="${card}"]`);
    await expect(open.locator('h2').first()).toBeInViewport({ timeout: 15_000 });
  }
  // A padded name opens the card the address handler trims it to, and scrolls to it too (CodeRabbit on 1.0.5.82).
  await openTheYard(page, '/?view=admin&card=%20spend%20');
  await expect(
    page.locator('[data-testid="bench-open"][data-card="spend"] h2').first()
  ).toBeInViewport({
    timeout: 15_000,
  });
});

test('a tour cell that names a document opens it in place, and Back returns to the route', async ({
  page,
}) => {
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  const stores = REVIEW_STOPS.findIndex((each) => each.key === 'stores');
  await cell(page, stores).click();
  await expect(page).toHaveURL(/\?doc=sql-vs-cosmos$/);
  await expect(page.getByRole('dialog')).toBeVisible();
  await page.goBack();
  await expect(page.getByTestId('review-page')).toBeVisible();
});

test('at 390 nothing scrolls sideways, every control is a thumb tall, and every panel is the glass', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  const route = page.getByTestId('review-page');
  await expect(route).toBeVisible();
  // The tour's cells are closed behind its control on a phone; opened, every one is a thumb tall too.
  await page.getByTestId('review-tour-toggle').click();
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth
  );
  expect(sideways).toBeLessThanOrEqual(0);
  const short = await route.locator('button, a').evaluateAll((controls) =>
    controls
      .map((control) => ({
        name: (control.textContent ?? '').trim(),
        height: control.getBoundingClientRect().height,
      }))
      .filter((control) => control.height < 44)
  );
  expect(short).toEqual([]);
  // The three stops, the eight tour cells and the close's card (its section head stands over it, on the page).
  const panels = route.locator(
    '[data-testid$="-stop"][data-testid^="review-path-"], [data-testid^="review-tour-"]:not([data-testid="review-tour-seen"]):not([data-testid="review-tour-toggle"]), [data-testid="review-close"] > [data-mock="close-card"]'
  );
  await expect(panels).toHaveCount(12);
  for (const panel of await panels.all()) await expect(panel).toHaveClass(/op-glass/);
  expect(await fadedContent(page)).toEqual([]);
  expect(await quietWordsOnTheBareGround(page)).toEqual([]);
});

test('a tagged link that opens the route reports its open under /review, read on the first render', async ({
  page,
}) => {
  const reports: string[] = [];
  await page.route('**/api/links/open**', async (route) => {
    reports.push(route.request().url());
    await route.fulfill({ status: 204 });
  });
  await openTheYard(page, '/?view=review&r=zzrev1');
  await expect.poll(() => reports.length).toBe(1);
  expect(new URL(reports[0]).searchParams.get('path')).toBe('/review');
  expect(new URL(reports[0]).searchParams.get('r')).toBe('zzrev1');
  // The address bar keeps the view, so a reload stays on the route.
  await expect(page).toHaveURL(/\?view=review/);
});

test('the short door /review is a permanent redirect that keeps the code', async ({ request }) => {
  const response = await request.get('/review?r=zzrev1', { maxRedirects: 0 });
  expect(response.status()).toBe(301);
  expect(response.headers()['location']).toBe('/?view=review&r=zzrev1');
});
// #endregion review

/** The bottom edge of an element on the page, read where it is drawn. */
async function bottomOf(page: Page, testId: string): Promise<number> {
  const box = await page.getByTestId(testId).boundingBox();
  expect(box, `${testId} is drawn`).not.toBeNull();
  return box!.y + box!.height;
}

// The first screen (ADR: The review route gives a reason before it asks): at the desk the screenshot was taken at,
// the claim, the three tiles, the one quote and both buttons with no scroll, the tour and its ten minutes under the
// fold, the store bar's one sentence in place of the toggle, the ring and the chips, and the sidebar collapsed on a
// first visit with Menu, the rail's expand button, opening it. The live tile prints the landing page's own figure.
// Read at 900 since identity1210: the lead that says what the site is stands between the lede and the tiles.
test('at 1568 by 900 the first screen gives the reason before the ask, with no scroll and no chrome for the operator', async ({
  page,
}) => {
  const summary = (await (await page.request.get('/api/tests/summary')).json()) as TestSummary;
  const landing = proofFigures(summary, 0)!.find((figure) => figure.key === 'tests')!.figure;
  await page.setViewportSize({ width: 1568, height: 900 });
  await freshRoute(page);
  await page.addInitScript(() => localStorage.removeItem('theyard.rail'));
  await openTheYard(page, '/?view=review');
  await expect(page.getByRole('heading', { level: 1, name: CLAIM })).toBeVisible();
  await expect(page.getByTestId('review-proof-tests-figure')).toHaveText(landing);
  await expect(page.getByTestId('review-lead-quote')).toContainText('Henry Crans');
  for (const shown of [
    'review-proof-team',
    'review-proof-releases',
    'review-proof-cycle',
    'review-proof-tests',
    'review-lead-quote',
    'review-proof',
    'review-book',
  ])
    expect(await bottomOf(page, shown), shown).toBeLessThanOrEqual(900);
  // The ten-minute ask is the tour's, under the fold; the work is the first section under the first screen.
  const tour = await page.getByTestId('review-tour').boundingBox();
  expect(tour!.y).toBeGreaterThan(900);
  const work = (await page.getByTestId('review-work').boundingBox())!;
  expect(work.y).toBeGreaterThan(await bottomOf(page, 'review-proof'));
  expect(work.y).toBeLessThan((await page.getByTestId('review-path').boundingBox())!.y);
  await expect(page.getByTestId('review-book')).toHaveAttribute('href', '/api/go/book');
  // The band says one sentence to a stranger.
  await expect(page.getByTestId('store-bar-live')).toContainText('Live system.');
  await expect(page.getByTestId('gate-badge')).toHaveCount(0);
  await expect(page.getByTestId('store-bar-ready')).toHaveCount(0);
  // The sidebar is collapsed on a first visit, and Menu opens it.
  const frame = page.locator('[data-rail]').first();
  await expect(frame).toHaveAttribute('data-rail', 'collapsed');
  await page.getByRole('button', { name: 'Expand the sidebar' }).click();
  await expect(frame).toHaveAttribute('data-rail', 'open');
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth
  );
  expect(sideways).toBeLessThanOrEqual(0);
});

test('at 390 by 844 the primary button is on the first screen and nothing scrolls sideways', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  await expect(page.getByRole('heading', { level: 1, name: CLAIM })).toBeVisible();
  expect(await bottomOf(page, 'review-proof')).toBeLessThanOrEqual(844);
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth
  );
  expect(sideways).toBeLessThanOrEqual(0);
});

// The mirror (ADR: The review route gives a reason before it asks, the addendum on the mirror): only for=ai draws it,
// with its gate panel and its names (its own link preview is render.test.ts's), the address keeps for=ai, and every
// report names the screen.
test('for=ai draws the mirror with its gate panel at 1568 by 772, keeps the address, and reports its screen', async ({
  page,
}) => {
  const screens: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { screen?: string };
    screens.push(body.screen ?? '');
    await route.fulfill({ status: 204 });
  });
  await page.setViewportSize({ width: 1568, height: 772 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review&for=ai');
  await expect(
    page.getByRole('heading', { level: 1, name: 'Shipping with AI without losing quality.' })
  ).toBeVisible();
  await expect(page).toHaveURL(/[?&]for=ai/);
  for (const shown of ['review-proof', 'review-book', 'review-gate-panel'])
    expect(await bottomOf(page, shown), shown).toBeLessThanOrEqual(772);
  await expect(page.getByTestId('review-proof')).toHaveAttribute('href', '/?view=admin&card=tests');
  await expect(page.getByTestId('review-names')).toContainText('Drew Dell');
  await expect.poll(() => screens).toContain('mirror');
  expect(screens.every((screen) => screen === 'mirror')).toBe(true);
  // At 390 the primary button is still on the first screen.
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/?view=review&for=ai');
  expect(await bottomOf(page, 'review-proof')).toBeLessThanOrEqual(844);
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth
  );
  expect(sideways).toBeLessThanOrEqual(0);
});

// The short path (ADR: The review route gives a reason before it asks, the addendum on the short path): under both
// first screens, three stops with their live tiles and "0 of 3 opened.", and no visit asks the catalogue or the bids for
// the lot: it comes from the one kept answer. The shell's own read of this visitor's bid badges (useBids, one GET
// /api/bids on every page) may land while the page loads; it is the only bids read, and never more than one.
for (const address of ['/?view=review', '/?view=review&for=ai']) {
  test(`${address} draws the three-stop path with live tiles and never reads the catalogue for its lot`, async ({
    page,
  }) => {
    const asked: string[] = [];
    page.on('request', (request) => asked.push(new URL(request.url()).pathname));
    await page.setViewportSize({ width: 1568, height: 772 });
    await freshRoute(page);
    await page.addInitScript(() => localStorage.removeItem('theyard-review-short'));
    await openTheYard(page, address);
    const path = page.getByTestId('review-path');
    await expect(path.getByTestId('review-path-count')).toHaveText('0 of 3 opened.');
    // Five drawn paths and the comet's tail on the line (sales1120), unseen until the comet runs.
    await expect(path.getByTestId('review-path-spark').locator('path')).toHaveCount(6);
    await expect(path.getByTestId('review-path-total')).toHaveText(/^\d{1,3}(,\d{3})*$/);
    await expect(path.getByTestId('review-path-gate-tile')).toContainText('passed');
    await expect(path.getByTestId('review-path-room')).toHaveAttribute(
      'href',
      /^\/\?(vehicle=|view=inventory)/
    );
    // Each card asks the reader's question and names its own door; the gate's run on GitHub is drawn only with a run.
    await expect(path.getByRole('heading', { level: 3 })).toHaveText([
      /How do you keep quality when AI writes the code\?/,
      /What has to pass before anything ships\?/,
      /Is this a real system, running right now\?/,
    ]);
    await expect(path.getByTestId('review-path-quality')).toHaveText(/See the slip and the fix/);
    await expect(path.getByTestId('review-path-quality')).toHaveAttribute('href', '/?doc=quality');
    await expect(path.getByTestId('review-path-gate')).toHaveText(/See the test results/);
    await expect(path.getByTestId('review-path-room')).toHaveText(/Watch this lot live/);
    await expect(path.getByText('Open this stop')).toHaveCount(0);
    const run = path.getByTestId('review-path-gate-run');
    if ((await run.count()) > 0)
      await expect(run).toHaveAttribute(
        'href',
        /^https:\/\/github\.com\/SteveStout\/TheYard\/actions\/runs\/\d+$/
      );
    expect(asked).toContain('/api/review/lot');
    expect(asked.filter((each) => each.startsWith('/api/vehicles'))).toEqual([]);
    expect(asked.filter((each) => each.startsWith('/api/bids/'))).toEqual([]);
    expect(asked.filter((each) => each === '/api/bids').length).toBeLessThanOrEqual(1);
  });
}

// On a phone the three stops stack, nothing scrolls sideways and every button is a thumb tall; the Quality stop opens
// the top of the Quality page in place, reports its action, and the path counts it on this browser.
test('at 390 the short path stacks, and its Quality stop opens the top of Quality and counts once', async ({
  page,
}) => {
  const actions: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { action?: string };
    if (body.action) actions.push(body.action);
    await route.fulfill({ status: 204 });
  });
  await page.setViewportSize({ width: 390, height: 844 });
  await freshRoute(page);
  await page.addInitScript(() => {
    if (sessionStorage.getItem('path-spec-cleared') === null) {
      localStorage.removeItem('theyard-review-short');
      sessionStorage.setItem('path-spec-cleared', '1');
    }
  });
  await openTheYard(page, '/?view=review');
  const quality = page.getByTestId('review-path-quality');
  const room = page.getByTestId('review-path-room');
  const first = await quality.boundingBox();
  const third = await room.boundingBox();
  expect(third!.y).toBeGreaterThan(first!.y + first!.height);
  for (const button of [quality, page.getByTestId('review-path-gate'), room])
    expect((await button.boundingBox())!.height).toBeGreaterThanOrEqual(44);
  const sideways = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth
  );
  expect(sideways).toBeLessThanOrEqual(0);

  await quality.click();
  const top = page.locator('dialog[open]').locator('h2').first();
  await expect(top).toHaveText('Quality you can watch', { timeout: 30_000 });
  await expect(top).toBeInViewport();
  await expect.poll(() => actions).toEqual(['stop-quality']);
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('review-path-count')).toHaveText('1 of 3 opened.');
  // Closing the document puts the route's own address back; reload once it has.
  await expect(page).toHaveURL(/\?view=review$/);
  await page.waitForLoadState('load');
  await page.reload();
  await expect(page.getByTestId('review-path-count')).toHaveText('1 of 3 opened.');
});

// The mirror's honest line opens Quality in place on the slip and the turn and reports its own action; its Talk about a
// role is the counted mailto, the same as the verdict's.
test('the mirror’s slip line lands on the slip and the turn and reports slip', async ({ page }) => {
  const actions: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { action?: string };
    if (body.action) actions.push(body.action);
    await route.fulfill({ status: 204 });
  });
  await page.setViewportSize({ width: 1568, height: 772 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review&for=ai');
  await expect(page.getByTestId('review-book')).toHaveAttribute('href', '/api/go/book');
  await page.getByTestId('review-slip').click();
  const slip = page.locator('dialog[open]').locator('h2[id="the-slip-and-the-turn"]');
  await expect(slip).toBeInViewport({ timeout: 30_000 });
  await expect.poll(() => actions).toEqual(['slip']);
});

// "See the work" goes down the page to the work and reports work, keeping the address; the proof is TheYard card's
// first door now, and still opens the top of Quality in place and reports proof once (ADR-138, the addendum of sales1120).
test('the first move goes to the work and the proof opens the top of Quality, in place, each reporting its action', async ({
  page,
}) => {
  const actions: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { action?: string };
    if (body.action) actions.push(body.action);
    await route.fulfill({ status: 204 });
  });
  await page.setViewportSize({ width: 1568, height: 772 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  let loads = 0;
  page.on('load', () => (loads += 1));
  const first = page.getByTestId('review-proof');
  await expect(first).toHaveAttribute('href', '#the-work');
  await expect(first).toHaveAttribute('data-action', 'review.work');
  await first.click();
  await expect(page.getByTestId('review-work')).toBeInViewport();
  await expect(page).toHaveURL(/[?&]view=review(?!.*#)/);
  await expect.poll(() => actions).toEqual(['work']);
  const proof = page.locator('#case-theyard [data-mock="case-door"]').first();
  await expect(proof).toHaveAttribute('href', '/?doc=quality');
  await proof.click();
  const dialog = page.locator('dialog[open]');
  const top = dialog.locator('h2').first();
  await expect(top).toHaveText('Quality you can watch', { timeout: 30_000 });
  await expect(top).toBeInViewport();
  await expect(page).toHaveURL(/[?&]doc=quality/);
  expect(loads).toBe(0);
  await expect.poll(() => actions).toEqual(['work', 'proof']);
});

// The Five calls card (ADR-142, the addendum "the calls behind the work"): the last card in The work, not a section of
// its own, with five doors to their proof and one to every record; a plain click opens a record in place, and
// /?view=review#calls lands on it.
test('the Five calls card ends The work: five doors to their proof, a record opened in place, and #calls lands on it', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  const card = page.getByTestId('review-calls');
  await expect(card).toHaveAttribute('id', 'calls');
  expect(
    await card.evaluate((element) => [
      element.closest('[data-mock="work"]') !== null,
      element.previousElementSibling?.id,
      element.nextElementSibling === null,
    ])
  ).toEqual([true, 'case-theyard', true]);
  await expect(card.locator('[data-mock="call"]')).toHaveCount(5);
  const doors = await card
    .locator('[data-mock="call-door"]')
    .evaluateAll((links) =>
      links.map((link) => [link.getAttribute('href'), link.getAttribute('data-action')])
    );
  expect(doors).toEqual([
    [
      '/?view=blog&post=the-thanksgiving-outage-that-took-30-minutes-to-fix',
      'review.calls.keyvault',
    ],
    [
      '/?view=blog&post=every-new-client-could-have-needed-its-own-database-none-did',
      'review.calls.onedatabase',
    ],
    ['/?doc=adr-the-store-does-the-work', 'review.calls.aicatch'],
    ['/?doc=adr-blue-green-measured-and-held', 'review.calls.bluegreen'],
    ['/?doc=inc-001-the-share-that-billed-for-looking', 'review.calls.ownmiss'],
  ]);
  const all = card.locator('[data-mock="calls-all"]');
  await expect(all).toHaveAttribute('href', '/?doc=adr-records');
  await expect(all).toHaveAttribute('data-action', 'review.calls.records');
  await expect(all).toHaveText(/^All \d+ decision records/);

  // A plain click on a record's door opens it in place, with no load of the page.
  let loads = 0;
  page.on('load', () => (loads += 1));
  await card.locator('[data-call="bluegreen"] [data-mock="call-door"]').click();
  await expect(page).toHaveURL(/[?&]doc=adr-blue-green-measured-and-held/);
  await expect(page.getByRole('dialog')).toBeVisible();
  await expect(page.getByRole('dialog')).toContainText('Blue-green on a $13 plan', {
    timeout: 30_000,
  });
  expect(loads).toBe(0);
  await page.goBack();
  await expect(card).toBeVisible();

  // A post's door opens the blog in place.
  await card.locator('[data-call="onedatabase"] [data-mock="call-door"]').click();
  await expect(page).toHaveURL(
    /[?&]view=blog&post=every-new-client-could-have-needed-its-own-database-none-did/
  );
  expect(loads).toBe(0);

  // The card's own anchor lands on it.
  await openTheYard(page, '/?view=review#calls');
  await expect(page.getByTestId('review-calls')).toBeInViewport();
});

/** One reading of the pulse, so the live panels draw the same figures on any machine. */
async function answerPulse(page: Page) {
  const now = Date.now();
  await page.route('**/api/pulse', (route) =>
    route.fulfill({
      json: {
        usual_p95_ms_24h: 409,
        requests_24h: 21_312,
        month_to_date: 43.04,
        forecast_month: 77.1,
        currency: 'USD',
        cost_read_at_ms: now,
        uptime_seconds: 480,
        version: '1.0.5.128',
        commit: 'a4c45c4',
        read_at_ms: now,
        people_all_time: 1274,
        people_new_by_day: [],
        counted_from: '2026-10-24',
        visits_all_time: null,
        visits_from: null,
        visits_by_day: [],
      },
    })
  );
}

// The sales1120 picture (ADR: The sales pages set the site's look): the sections in one order, each numbered, the first
// screen's moves and live panel, and the three case cards with their panels and doors, at a desk and on a phone.
for (const [width, height] of [
  [1440, 900],
  [390, 844],
] as const) {
  test(`at ${width} the page runs in the picture's order, and the work is three case cards that each lead on`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height });
    await freshRoute(page);
    await answerBlog(page, POSTS);
    await answerPulse(page);
    await openTheYard(page, '/?view=review');
    await expect(page.getByTestId('review-close')).toBeVisible();
    // The order is one list: the first moves, the roles row, then 01 Verified, 02 Strengths, to 09 Keep going and 10.
    const order = [
      '[data-mock="hero-moves"]',
      '[data-mock="roles"]',
      '[data-mock="verified"]',
      '[data-mock="strengths"]',
      '[data-mock="work"]',
      '[data-mock="questions"]',
      '[data-mock="ai-teams"]',
      '[data-mock="voices"]',
      '[data-mock="blog"]',
      '[data-mock="tour"]',
      '[data-mk="next"]',
      '[data-mock="close"]',
    ];
    const tops: number[] = [];
    for (const selector of order) tops.push((await page.locator(selector).boundingBox())!.y);
    for (const [index, top] of tops.slice(1).entries())
      expect(top, order[index + 1]).toBeGreaterThan(tops[index]);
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
    ]);
    // The first moves, in order, and the line under them gone.
    await expect(page.locator('[data-mock="hero-moves"] > a')).toHaveText([
      /^See the work/,
      /Resume \(PDF\)$/,
      'Talk about a role',
    ]);
    await expect(page.getByText('One stop. AI-written code slipped', { exact: false })).toHaveCount(
      0
    );
    // The live panel over the lead quote, three readings, none dead.
    const panel = page.locator('[data-mock="hero-side"] > [data-mock="live-panel"]');
    await expect(panel).toContainText('TheYard, right now');
    await expect(panel.locator('[data-mock="live-value"]')).toHaveText([
      /^409 ms/,
      /min ago/,
      /^\$43\.04/,
    ]);
    // Each tile is a door to its case.
    await expect(page.locator('[data-mock="tile-door"]')).toHaveText([
      /See how/,
      /See how/,
      /See how/,
      /See how/,
    ]);
    expect(
      await page
        .locator('[data-mock="tile-door"]')
        .evaluateAll((all) => all.map((each) => each.getAttribute('href')))
    ).toEqual(['#case-storee', '#case-conway', '#case-storee', '#case-theyard']);
    // Three cards, each with its dark panel beside it at a desk and under it on a phone, and its doors.
    const cards = page.locator('[data-mock="work"] [data-mock="case"]');
    await expect(cards).toHaveCount(3);
    for (const id of ['case-conway', 'case-storee', 'case-theyard']) {
      const card = page.locator(`#${id}`);
      const body = (await card.locator('.op-case-body').boundingBox())!;
      const aside = (await card.locator('[data-mock="case-panel"]').boundingBox())!;
      if (width >= 640) {
        expect(Math.abs(aside.y - body.y), `${id}: side by side`).toBeLessThanOrEqual(1);
        expect(aside.x, `${id}: the panel at the right`).toBeGreaterThan(body.x + body.width - 2);
        expect((await card.boundingBox())!.height, `${id}: compact`).toBeLessThanOrEqual(250);
      } else
        expect(aside.y, `${id}: the panel under the body`).toBeGreaterThanOrEqual(
          body.y + body.height - 1
        );
    }
    await expect(page.locator('#case-conway [data-mock="case-door"]')).toHaveAttribute(
      'href',
      cardAddress('Meagan Colley')
    );
    await expect(page.locator('#case-storee [data-mock="case-door"]')).toHaveAttribute(
      'href',
      cardAddress('Henry Crans')
    );
    await expect(page.locator('#case-theyard [data-mock="case-door"]')).toHaveText([
      /See the proof in 2 minutes/,
      /Or ask it three questions/,
    ]);
    await expect(page.locator('#case-theyard h3')).toHaveText(
      /^[\d,]+ tests passed on the version you are reading$/
    );
    await expect(page.locator('#case-theyard [data-mock="live-value"]')).toHaveText([
      /^21,312/,
      /^\d+/,
      /^1,274/,
    ]);
    // The tile's door goes down to its card and keeps the address.
    await page.locator('[data-mock="tile-door"]').nth(1).click();
    await expect(page.locator('#case-storee')).toBeInViewport();
    await expect(page).toHaveURL(/[?&]view=review(?!.*#)/);
    const sideways = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth
    );
    expect(sideways).toBeLessThanOrEqual(0);
  });
}

// The numbered path (sales1120, ADR: The sales pages set the site's look): at a desk a bar at the top once the first
// move has left the window, the step in view current and the ones before it done, a step scrolling to its section and
// keeping the address; on a phone no bar, a row over the dock instead.
test('at 1440 the numbered path comes on after the first screen, marks where the reader is and goes where it says', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await freshRoute(page);
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=review');
  const bar = page.locator('[data-mock="pathbar"]');
  await expect(bar).toHaveAttribute('aria-label', 'The path down this page');
  await expect(bar.locator('[data-mock="path-step"]')).toHaveText([
    '01Verified',
    '02Strengths',
    '03The work',
    '04Three questions',
    '05Where teams are heading',
    '06Who worked with him',
    '07From the blog',
    '08The tour',
    '09Keep going',
    '10Talk',
  ]);
  await expect(bar).toBeHidden();
  await page
    .getByTestId('review-path')
    .evaluate((section) =>
      window.scrollTo(0, section.getBoundingClientRect().top + window.scrollY - 70)
    );
  await expect(bar).toBeInViewport();
  await expect(bar.locator('[aria-current="true"]')).toHaveText('04Three questions');
  await expect(bar.locator('a.is-done')).toHaveText(['01Verified', '02Strengths', '03The work']);
  await expect(bar.locator('[data-mock="path-resume"]')).toHaveClass(/\bop-pill-resume\b/);
  await bar.locator('[data-mock="path-step"]').nth(9).click();
  await expect(page.getByTestId('review-close')).toBeInViewport();
  await expect(bar.locator('[aria-current="true"]')).toHaveText('10Talk');
  await expect(page).toHaveURL(/[?&]view=review(?!.*#)/);
  await page.evaluate(() => window.scrollTo(0, 0));
  await expect(bar).toBeHidden();
});

test('at 390 there is no bar: a row of ten marks rides over the dock and says where the reader is', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await freshRoute(page);
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=review');
  await expect(page.locator('[data-mock="pathbar"]')).toBeHidden();
  const row = page.locator('[data-mock="pathdock"]');
  // Off, it is hidden and slid down behind the dock.
  await expect(row).toBeHidden();
  await page
    .getByTestId('review-path')
    .evaluate((section) =>
      window.scrollTo(0, section.getBoundingClientRect().top + window.scrollY - 70)
    );
  await expect(row).toBeVisible();
  await expect(row).toBeInViewport();
  await expect(row.locator('i')).toHaveCount(10);
  await expect(row).toContainText('04 of 10, Three questions');
  await expect(page.getByTestId('review-dock')).toHaveAttribute('data-on', 'true');
  const marks = (await row.boundingBox())!;
  const dock = (await page.getByTestId('review-dock').boundingBox())!;
  expect(marks.y + marks.height, 'over the dock').toBeLessThanOrEqual(dock.y + 1);
});

test('with reduced motion nothing moves: no section is marked seen and no motion runs, and the finished state shows', async ({
  page,
}) => {
  // The suite opens every page as a reader who asked for less motion (playwright.config.ts).
  await page.setViewportSize({ width: 1440, height: 900 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  await page.getByTestId('review-path').scrollIntoViewIfNeeded();
  await page.waitForTimeout(600);
  await expect(page.locator('.is-seen')).toHaveCount(0);
  expect(
    await page.evaluate(
      () =>
        document
          .getAnimations()
          .filter((animation) =>
            (animation.effect as KeyframeEffect | null)?.target?.closest?.(
              '[data-testid="review-page"]'
            )
          ).length
    )
  ).toBe(0);
  await expect(page.locator('[data-mock="anim-comet"]')).toBeHidden();
  for (const check of await page.locator('[data-mock="anim-check"]').all())
    expect(await check.evaluate((each) => getComputedStyle(each).opacity)).toBe('1');
});

// With motion the comet runs and the six checks fill, each once its card is seen.
test('with motion the comet and the six checks play when their card is seen, and not before', async ({
  browser,
}) => {
  const context = await browser.newContext({
    reducedMotion: 'no-preference',
    viewport: { width: 1440, height: 900 },
  });
  const page = await context.newPage();
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  await expect(page.locator('[data-mock="anim-comet"]')).toHaveCount(1);
  // The six ticks are drawn only when the build carries the gate's own reading of this version (GateTile), so a build
  // the gate is still testing has none; the live page's check reads all six playing (spec-sales1120-review.json).
  const checks = page.locator('[data-mock="anim-check"]');
  const ticked = await checks.count();
  expect([0, 6]).toContain(ticked);
  if (ticked > 0)
    expect(await checks.first().evaluate((each) => each.getAnimations().length)).toBe(0);
  await page.locator('[data-mock="anim-comet"]').scrollIntoViewIfNeeded();
  await expect(page.getByTestId('review-path')).toHaveClass(/\bis-seen\b/);
  await expect
    .poll(() =>
      page.locator('[data-mock="anim-comet"]').evaluate((each) => each.getAnimations().length)
    )
    .toBeGreaterThan(0);
  expect(
    await checks.evaluateAll((all) => all.map((each) => each.getAnimations().length > 0))
  ).toEqual(Array(ticked).fill(true));
  await context.close();
});

// #region the-look
// The look is an exit criterion (RULE 82; ADR: The review route gives a reason before it asks, the addendum on one
// unit): the rules read off the whole-page picture (J:\mentor\reviewscreen\FULLPAGE-METRICS.json holds the numbers
// behind each), held at every width the picture was measured at, for both addresses. A rule, never a typed figure.
// 1568 is read at 900 since identity1210: the redraw's first screen, the lead that says what the site is over the tiles.
const LOOK_WIDTHS = [
  [1920, 1080],
  [1568, 900],
  [1440, 900],
  [1280, 800],
  [1024, 768],
  [390, 844],
] as const;

type Box = { top: number; bottom: number; left: number; right: number; height: number };

/** The page's direct sections, top to bottom, on the page, with what each holds. */
async function sections(page: Page) {
  return page.getByTestId('review-page').evaluate((route) =>
    [...route.children].map((section) => {
      const box = section.getBoundingClientRect();
      return {
        top: box.top + window.scrollY,
        bottom: box.bottom + window.scrollY,
        left: box.left,
        right: box.right,
        height: box.height,
        names: section.querySelector('[data-testid="review-names"]') !== null,
        content:
          Math.max(...[...section.children].map((child) => child.getBoundingClientRect().bottom)) -
          box.top,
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

for (const address of ['/?view=review', '/?view=review&for=ai']) {
  test(`${address} is one unit at every width: shared edges, no forced height, the picture's gaps and grids`, async ({
    page,
  }) => {
    test.setTimeout(150_000);
    await freshRoute(page);
    await answerBlog(page, POSTS);
    for (const [width, height] of LOOK_WIDTHS) {
      await page.setViewportSize({ width, height });
      await openTheYard(page, address);
      await expect(page.getByTestId('review-close')).toBeVisible();
      const at = `${address} at ${width}`;
      const parts = await sections(page);
      // 1. One unit: every section has the page's left and right edge.
      for (const part of parts) {
        expect(Math.abs(part.left - parts[0].left), `${at}: left edge`).toBeLessThanOrEqual(1);
        expect(Math.abs(part.right - parts[0].right), `${at}: right edge`).toBeLessThanOrEqual(1);
      }
      // 2. No forced height: 48 between sections (32 on a phone), the names 24 under the mirror.
      for (const [index, part] of parts.slice(1).entries()) {
        const gap = part.top - parts[index].bottom;
        const want = part.names ? 24 : width < 640 ? 32 : 48;
        expect(
          Math.abs(gap - want),
          `${at}: gap above section ${index + 2} is ${gap}`
        ).toBeLessThanOrEqual(2);
      }
      // 4. Three stops: one row of one height from 1280, each tile 196 tall; stacked under it.
      const cards = await boxes(page, '[data-testid^="review-path-"][data-testid$="-stop"]');
      const tiles = await boxes(
        page,
        '[data-testid="review-path-trend"], [data-testid="review-path-gate-tile"], [data-testid="review-path-lot"]'
      );
      expect(cards).toHaveLength(3);
      if (width >= 1280) {
        for (const card of cards) {
          expect(Math.abs(card.top - cards[0].top), `${at}: cards share a row`).toBeLessThanOrEqual(
            1
          );
          expect(
            Math.abs(card.height - cards[0].height),
            `${at}: cards share a height`
          ).toBeLessThanOrEqual(1);
        }
        for (const tile of tiles)
          expect(Math.abs(tile.height - 196), `${at}: tile height`).toBeLessThanOrEqual(1);
      } else {
        for (const [index, card] of cards.slice(1).entries())
          expect(card.top, `${at}: cards stack`).toBeGreaterThan(cards[index].bottom);
      }
      // 4. No voice touches a question: the six stand in their own band, three across and two rows of one height
      // from 1024 on the page's edges, two across under it, one column on a phone (the quality1120 picture).
      await expect(page.locator('[data-testid="review-path"] [data-testid="voice"]')).toHaveCount(
        0
      );
      const band = await boxes(page, '[data-testid="review-voices"] [data-testid="voice"]');
      expect(band, `${at}: six voices in the band`).toHaveLength(VOICES.band.length);
      const perRow = width >= 1024 ? 3 : width >= 640 ? 2 : 1;
      for (const [index, voice] of band.entries()) {
        const first = band[index - (index % perRow)];
        expect(
          Math.abs(voice.top - first.top),
          `${at}: voice ${index + 1}'s row`
        ).toBeLessThanOrEqual(1);
        expect(
          Math.abs(voice.height - first.height),
          `${at}: voice ${index + 1} is its row's height`
        ).toBeLessThanOrEqual(1);
        if (index % perRow === 0)
          expect(
            Math.abs(voice.left - parts[0].left),
            `${at}: the band's left edge`
          ).toBeLessThanOrEqual(1);
        if (index % perRow === perRow - 1)
          expect(
            Math.abs(voice.right - parts[0].right),
            `${at}: the band's right edge`
          ).toBeLessThanOrEqual(1);
        if (index >= perRow)
          expect(voice.top, `${at}: the next row`).toBeGreaterThan(band[index - perRow].bottom);
      }
      // 5. The posts: one row of one height from 1024; stacked under it.
      for (const [selector, count] of [['[data-testid="review-blog-post"]', 3]] as const) {
        const row = await boxes(page, selector);
        expect(row, `${at}: ${selector}`).toHaveLength(count);
        for (const [index, each] of row.entries()) {
          if (width >= 1024) {
            expect(Math.abs(each.top - row[0].top), `${at}: one row`).toBeLessThanOrEqual(1);
            expect(Math.abs(each.height - row[0].height), `${at}: one height`).toBeLessThanOrEqual(
              1
            );
          } else if (index > 0)
            expect(each.top, `${at}: stacked`).toBeGreaterThan(row[index - 1].bottom);
        }
      }
      // 7. On a phone no tour cell is drawn until the control is pressed, then eight are; from 640 up there is no control.
      const toggle = page.getByTestId('review-tour-toggle');
      if (width < 640) {
        await expect(page.locator('[data-testid="review-tour"] li:visible')).toHaveCount(0);
        await expect(toggle).toHaveAttribute('aria-expanded', 'false');
        await toggle.click();
        await expect(toggle).toHaveAttribute('aria-expanded', 'true');
        await expect(page.locator('[data-testid="review-tour"] li:visible')).toHaveCount(8);
      } else await expect(toggle).toBeHidden();
      // 5. Tour: eight cells, four across from 1024, one on a phone; a row shares one height; none over 140 at a desk.
      const cells = await boxes(page, '[data-testid="review-tour"] li');
      expect(cells).toHaveLength(8);
      const across = cells.filter((each) => Math.abs(each.top - cells[0].top) <= 1).length;
      expect(across, `${at}: cells across`).toBe(width >= 1024 ? 4 : width >= 640 ? 2 : 1);
      for (const each of cells) {
        const row = cells.filter((other) => Math.abs(other.top - each.top) <= 1);
        for (const other of row)
          expect(
            Math.abs(other.height - each.height),
            `${at}: a row shares a height`
          ).toBeLessThanOrEqual(1);
        if (width >= 1024) expect(each.height, `${at}: a cell's height`).toBeLessThanOrEqual(140);
      }
      // 9. Gone: no tall stop card, no ring of seven; the first screen is no taller than its content.
      for (const gone of ['Do this', 'Mark done', 'Stop 1 of 7'])
        await expect(page.getByText(gone, { exact: false })).toHaveCount(0);
      if (width === 1920)
        expect(
          parts[0].height,
          `${at}: the first screen holds no forced height`
        ).toBeLessThanOrEqual(parts[0].content + 2);
      // 7. Nothing scrolls sideways at any width.
      const sideways = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth
      );
      expect(sideways, `${at}: sideways`).toBeLessThanOrEqual(0);
      // 3. Height: under 5,250 at 1568 for the verdict, under 5,200 for the mirror (the sales1120 picture: 3,485, with
      // The work's three case cards under the first screen; the profileaudit1127 picture, with Where teams are
      // heading: 3,770; the verified1129 picture, with 01 Verified under the first screen: 4,214 and 4,340; the strengths1201
      // picture, with 02 Strengths under it: 4,801; the identity1210 redraw, with what the site is under the lede and Who
      // I am in 01 Verified: 5,156; the judgment1218 picture, with the Five calls card last in The work: 5,539; the
      // layout1222 picture, with Keep going's three doors before the close (ADR: One layout on every page): 5,865).
      if (width === 1568) {
        const tall = await page.evaluate(() => document.documentElement.scrollHeight);
        expect(tall, `${at}: page height`).toBeLessThan(address.includes('for=ai') ? 5850 : 5900);
      }
      // 3. At 390 with the tour closed: under 7,700 for the verdict, under 8,300 for the mirror (the sales1120 picture:
      // 7,415 with the work's three cards; before them 5,272 and 5,851; the
      // mirror's resume took a row of its own among its moves and the voices band its heading, quality1120).
      if (width === 390) {
        await page.getByTestId('review-tour-toggle').click();
        const tall = await page.evaluate(() => document.documentElement.scrollHeight);
        // Where teams are heading (A1) adds about 800 on a phone, 01 Verified about 550 (the verified1129 picture) and
        // 02 Strengths about 1,500 (the strengths1201 picture), the Five calls card about 950 (the judgment1218 picture),
        // Keep going's three doors in one column about 500 (the layout1222 picture: 12,336; ADR: One layout on every page).
        expect(tall, `${at}: page height`).toBeLessThan(address.includes('for=ai') ? 12800 : 12400);
      }
      // 6 and 7. The primary button is on the first screen at every width but 1024 by 768: 1280 by 800 is a
      // laptop's window, where it ended at 805 before the moves came first (ADR: One layout on every page).
      if (width !== 1024)
        expect(
          await bottomOf(page, 'review-proof'),
          `${at}: the primary button`
        ).toBeLessThanOrEqual(height);
    }
    // 5. Two across between 640 and 1024.
    await page.setViewportSize({ width: 768, height: 1024 });
    await openTheYard(page, address);
    const cells = await boxes(page, '[data-testid="review-tour"] li');
    expect(cells.filter((each) => Math.abs(each.top - cells[0].top) <= 1)).toHaveLength(2);
  });
}

// 6. At 1568 by 900 (since identity1210, the lead that says what the site is over the tiles) the verdict's primary button is on the first screen, and "01 Verified" is the section under it.
test('at 1568 by 900 the primary button is on the first screen and Verified comes next', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1568, height: 900 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  expect(await bottomOf(page, 'review-proof')).toBeLessThanOrEqual(900);
  await expect(page.getByRole('heading', { level: 2, name: '01 Verified' })).toBeVisible();
  const work = (await page.getByTestId('review-verified').boundingBox())!;
  const tiles = (await page.locator('[data-mock="hero-tiles"]').boundingBox())!;
  expect(work.y - (tiles.y + tiles.height)).toBeLessThan(200);
});

// Moves first (ADR: One layout on every page): from 640 the head reads the moves, the roles card with its five doors,
// then the proof tiles, the phone's order; at a laptop's 1280 by 800 window See the work and the five doors are on the
// first screen, as they are at 1440 by 900.
for (const [width, height] of [
  [1280, 800],
  [1440, 900],
] as const)
  test(`at ${width} by ${height} the moves and the five doors come before the proof tiles, on the first screen`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height });
    await freshRoute(page);
    await openTheYard(page, '/?view=review');
    const moves = (await page.locator('[data-mock="hero-moves"]').boundingBox())!;
    const roles = (await page.locator('[data-mock="roles"]').boundingBox())!;
    const tiles = (await page.locator('[data-mock="hero-tiles"]').boundingBox())!;
    expect(moves.y + moves.height).toBeLessThanOrEqual(roles.y);
    expect(roles.y + roles.height).toBeLessThanOrEqual(tiles.y);
    expect(await bottomOf(page, 'review-proof')).toBeLessThanOrEqual(height);
    for (const door of await page.locator('[data-mock="roles"] [data-mock="door"]').all())
      expect(
        (await door.boundingBox())!.y + (await door.boundingBox())!.height
      ).toBeLessThanOrEqual(height);
  });

// 8. Alive: on the seeded catalogue the lot tile shows a vehicle and a dollar amount, and never "No auction is live".
for (const address of ['/?view=review', '/?view=review&for=ai']) {
  test(`${address} shows a live lot with a bid on the seeded catalogue`, async ({ page }) => {
    await page.setViewportSize({ width: 1568, height: 772 });
    await freshRoute(page);
    await openTheYard(page, address);
    await expect(page.getByTestId('review-path-lot-name')).toHaveText(/\S/);
    await expect(page.getByTestId('review-path-bid')).toHaveText(/^CA\$\d{1,3}(,\d{3})*$/);
    await expect(page.getByTestId('review-path-closes')).toHaveText(/^\d+:\d{2}$/);
    await expect(page.getByText('No auction is live', { exact: false })).toHaveCount(0);
  });
}
// 8b. Never empty: the rendering service draws the lot in, so while the browser's own read is held the tile still shows
// its vehicle and bid and the button opens that lot; and the route opened again in the same visit starts from the lot
// already read, never from nothing (ADR-142).
test('the live lot is never empty while its read is held, and its button opens that lot', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await freshRoute(page);
  const lot = page.getByTestId('review-path-lot');
  const room = page.getByTestId('review-path-room');
  const alive = async () => {
    await expect(page.getByTestId('review-path-lot-name')).toHaveText(/\S/, { timeout: 1_000 });
    await expect(page.getByTestId('review-path-bid')).toHaveText(/^CA\$\d{1,3}(,\d{3})*$/, {
      timeout: 1_000,
    });
    await expect(room).toHaveAttribute('href', /^\/\?vehicle=/, { timeout: 1_000 });
  };
  let release: () => void = () => {};
  const held = () =>
    page.route('**/api/review/lot', async (route) => {
      await new Promise<void>((resolve) => {
        release = resolve;
        setTimeout(resolve, 2_000);
      });
      // A request the page let go of while it was held (the route opened again) is already answered.
      await route.continue().catch(() => {});
    });
  if (process.env.YARD_RENDER) {
    // Drawn by the service: the lot is in the page before the browser has asked for it.
    await held();
    await openTheYard(page, 'http://localhost:5220/?view=review');
    await lot.scrollIntoViewIfNeeded();
    await alive();
    release();
    await page.unrouteAll({ behavior: 'ignoreErrors' });
  }
  // Drawn by the browser: once one lot is read, the route opened again starts from it while the next read is held.
  await openTheYard(page, '/?view=review');
  await lot.scrollIntoViewIfNeeded();
  await alive();
  await held();
  const rail = page.getByTestId('side-rail');
  await rail.getByRole('button', { name: 'Home', exact: true }).click();
  await expect(page.getByTestId('landing')).toBeVisible();
  await rail.getByRole('button', { name: 'Check my work' }).click();
  await expect(page).toHaveURL(/\?view=review$/);
  await lot.scrollIntoViewIfNeeded();
  await alive();
  release();
});

// 10. Voices and posts are the API's: each voice's words are its entry's pull and it opens that person's card; each
// post card's title is the read's, opens its post in place and reports blog, as All posts does.
test('every voice is the answer’s own words and opens its card, and the blog row opens its posts and reports blog', async ({
  page,
}) => {
  const actions: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { action?: string };
    if (body.action) actions.push(body.action);
    await route.fulfill({ status: 204 });
  });
  const answer = (await (await page.request.get('/api/recommendations')).json()) as {
    recommendations: { name: string; pull: string }[];
  };
  await page.setViewportSize({ width: 1568, height: 772 });
  await freshRoute(page);
  await answerBlog(page, POSTS);
  await openTheYard(page, '/?view=review');
  // The first screen's voice under the quote, then the band's six: nobody twice.
  const names = [VOICES.hero[1], ...VOICES.band];
  const voices = page.getByTestId('review-page').getByTestId('voice');
  await expect(voices).toHaveCount(names.length);
  for (const [index, name] of names.entries()) {
    const entry = answer.recommendations.find((each) => each.name === name)!;
    await expect(voices.nth(index)).toHaveAttribute('data-name', name);
    await expect(voices.nth(index)).toHaveAttribute('href', cardAddress(name));
    await expect(voices.nth(index).getByTestId('voice-pull')).toHaveText(`"${entry.pull}"`);
  }
  await expect(page.getByTestId('review-blog-title')).toHaveText(POSTS.map((post) => post.title));
  await page.getByTestId('review-blog-post').first().click();
  await expect(page).toHaveURL(/[?&]view=blog&post=a-made-up-newest-post/);
  await expect.poll(() => actions).toEqual(['blog']);
  await page.goBack();
  await page.getByTestId('review-blog-all').click();
  await expect(page).toHaveURL(/\?view=blog$/);
});

// 7. The dock: under 640 only, off at load, on once the first screen's buttons have left the window, off when they
// return, and not drawn while the booking sheet is open; the page leaves room for it under the last section.
for (const address of ['/?view=review', '/?view=review&for=ai']) {
  test(`${address}: the phone's dock comes on after the first screen and never covers the page`, async ({
    page,
  }) => {
    await page.route('**/api/go/book', (route) => route.fulfill({ status: 204 }));
    await page.setViewportSize({ width: 390, height: 844 });
    await freshRoute(page);
    await openTheYard(page, address);
    const dock = page.getByTestId('review-dock');
    await expect(dock).toHaveAttribute('data-on', 'false');
    await page.getByTestId('review-path').scrollIntoViewIfNeeded();
    await expect(dock).toHaveAttribute('data-on', 'true');
    await expect(dock.getByRole('link', { name: 'Talk about a role' })).toBeInViewport();
    await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
    const close = await page.getByTestId('review-close').boundingBox();
    const bar = await dock.boundingBox();
    expect(close!.y + close!.height, 'the last section clears the dock').toBeLessThanOrEqual(
      bar!.y + 1
    );
    await page.evaluate(() => window.scrollTo(0, 0));
    await expect(dock).toHaveAttribute('data-on', 'false');
    await page.getByTestId('review-book').click();
    await expect(page.getByTestId('book-sheet')).toBeVisible();
    await expect(dock).toHaveCount(0);
    // From 640 up there is no dock to see.
    await page.keyboard.press('Escape');
    await page.setViewportSize({ width: 1024, height: 768 });
    await expect(dock).toBeHidden();
  });
}

// 9. No dead end: every "Talk about a role" reports book, follows the counted redirect and opens the sheet, which reads
// the address and the message from the site's settings with a copy control for each and the LinkedIn link; Escape,
// its close and its backdrop close it.
test('Talk about a role opens the booking sheet with the address, the message, copy controls and LinkedIn', async ({
  page,
  context,
}) => {
  const actions: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { action?: string };
    if (body.action) actions.push(body.action);
    await route.fulfill({ status: 204 });
  });
  const book: string[] = [];
  await page.route('**/api/go/book', (route) => {
    book.push(route.request().url());
    return route.fulfill({ status: 204 });
  });
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  const answer = (await (await page.request.get('/api/links/book')).json()) as {
    to: string;
    subject: string;
  };
  await page.setViewportSize({ width: 1568, height: 772 });
  await freshRoute(page);
  await openTheYard(page, '/?view=review');
  await page.getByTestId('review-book').click();
  const sheet = page.getByTestId('book-sheet');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: 'Talk about a role' })).toBeInViewport();
  await expect(sheet.getByTestId('book-sheet-to')).toHaveText(answer.to);
  await expect(sheet.getByTestId('book-sheet-message')).toContainText(`Subject: ${answer.subject}`);
  await expect(sheet.getByRole('link', { name: 'Open my email app' })).toHaveAttribute(
    'href',
    '/api/go/book'
  );
  const copy = sheet.getByRole('button', { name: 'Copy the address' });
  await expect(copy).toBeInViewport();
  await expect(sheet.getByTestId('book-sheet-linkedin')).toBeInViewport();
  await copy.click();
  await expect(sheet.getByRole('button', { name: 'Copied' })).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(answer.to);
  expect(book.length).toBeGreaterThanOrEqual(1);
  await expect.poll(() => actions).toContain('book');
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  // The close's Book opens it too, and its own X closes it.
  await page.getByTestId('review-close').getByRole('link', { name: 'Talk about a role' }).click();
  await expect(sheet).toBeVisible();
  await sheet.getByRole('button', { name: 'Close' }).click();
  await expect(sheet).toBeHidden();
});

// 9. The send line hands the page's own address to the share sheet where there is one, and otherwise copies it and
// says so for two seconds; either way it reports forward, and it never opens a mailto.
test('the send line shares the route’s address, or copies it where there is no share sheet, and reports forward', async ({
  page,
  context,
}) => {
  const actions: string[] = [];
  await page.route('**/api/review/reached', async (route) => {
    const body = route.request().postDataJSON() as { action?: string };
    if (body.action) actions.push(body.action);
    await route.fulfill({ status: 204 });
  });
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.addInitScript(() => {
    if (sessionStorage.getItem('share-spec-off') === null)
      Object.defineProperty(navigator, 'share', {
        configurable: true,
        value: (data: ShareData) => {
          (window as unknown as { shared: ShareData[] }).shared ??= [];
          (window as unknown as { shared: ShareData[] }).shared.push(data);
          return Promise.resolve();
        },
      });
    else Object.defineProperty(navigator, 'share', { configurable: true, value: undefined });
  });
  await freshRoute(page);
  await openTheYard(page, '/?view=review&for=ai');
  const line = page.getByTestId('review-forward');
  await expect(line).toHaveText('Send this page to your recruiter or your team');
  await line.click();
  const shared = await page.evaluate(() => (window as unknown as { shared: ShareData[] }).shared);
  expect(shared).toHaveLength(1);
  expect(shared[0].title).toBe('Steven Stout, Staff .NET engineer');
  expect(shared[0].text).toMatch(
    /^His site is the running system\. Two minutes: https?:\/\/[^/]+\/\?view=review&for=ai$/
  );
  await expect.poll(() => actions).toContain('forward');
  // Without a share sheet the address is copied and the line says so.
  await page.evaluate(() => sessionStorage.setItem('share-spec-off', '1'));
  await page.reload();
  await page.getByTestId('review-forward').click();
  await expect(page.getByTestId('review-forward')).toHaveText('Link copied');
  expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(
    /\/\?view=review&for=ai$/
  );
  await expect(page.getByTestId('review-forward')).toHaveText(
    'Send this page to your recruiter or your team',
    { timeout: 5_000 }
  );
});

// No post, or a read that fails: the blog row is not drawn and the gap closes.
test('the blog row is not drawn when the blog has no post', async ({ page }) => {
  await answerBlog(page, []);
  await openTheYard(page, '/?view=review');
  await expect(page.getByTestId('review-close')).toBeVisible();
  await expect(page.getByTestId('review-blog')).toHaveCount(0);
});
// #endregion the-look

// Where teams are heading (A1, aiteams1128; ADR-138, the addendum on it): the review route's 05, between the three
// questions and the voices, drawn once, its door opening Built with AI in place.
for (const width of [390, 1440]) {
  test(`Where teams are heading is the review route's 05, between the questions and the voices, at ${width}`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await freshRoute(page);
    await answerBlog(page, POSTS);
    await openTheYard(page, '/?view=review');
    const section = page.locator('#ai-teams');
    await expect(section).toHaveCount(1);
    await expect(section).toHaveAttribute('data-testid', 'review-ai-teams');
    await expect(section.locator('[data-mock="section-num"]')).toHaveText('05');
    await expect(section.locator('h2')).toContainText(AI_TEAMS.title);
    await expect(section.locator('[data-mock="case-panel"] dl > div')).toHaveCount(4);
    const questions = (await page.locator('#questions').boundingBox())!;
    const own = (await section.boundingBox())!;
    const voices = (await page.locator('#voices').boundingBox())!;
    expect(own.y).toBeGreaterThan(questions.y);
    expect(voices.y).toBeGreaterThan(own.y);
    await section.locator('a.op-door').click();
    await expect(page).toHaveURL(/[?&]doc=built-with-ai/);
    await expect(page.getByRole('dialog')).toBeVisible();
  });
}
