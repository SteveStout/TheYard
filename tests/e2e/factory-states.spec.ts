import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region factory-states
/**
 * The software factory's states (ADR: The software factory is a page of its own): idle with nothing building, a quiet
 * server whose belt and clock stop, a lane in the gate, a lane the gate stopped with the job that failed, a second
 * attempt, a version CodeRabbit did not review, and an answer that never arrives. Each spec answers /api/factory with
 * a made-up reading built for its state. No name here is a real lane's.
 */
const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();

type Entry = Record<string, unknown>;

const shipped = (n: number, over: Entry = {}): Entry => ({
  key: `9.1.0.${n}`,
  title: `Example tidy ${n}`,
  area: 'Tests',
  note: null,
  state: 'live',
  version: `9.1.0.${n}`,
  landed_at: at(20 + n * 45),
  review: 'reviewed',
  tests: 7000 + n,
  lines: 50 + n,
  live_seconds: 540,
  commit: null,
  metric: null,
  model: 'Claude Opus 5.5',
  queued_at: null,
  started_at: null,
  finished_at: null,
  step: null,
  steps: null,
  attempt: 1,
  failed: [],
  ...over,
});

const lane = (over: Entry): Entry => ({
  ...shipped(0),
  key: 'fedcba987654',
  title: 'Example docs search',
  area: 'Docs',
  state: 'building',
  version: null,
  landed_at: null,
  review: null,
  tests: null,
  live_seconds: null,
  started_at: at(42),
  step: 3,
  steps: 5,
  ...over,
});

type Reading = {
  running?: Entry[];
  cards?: Entry[];
  quiet?: boolean;
  readingAt?: string | null;
  privateRunning?: number;
  theyardRunning?: number;
  lane?: Entry | null;
};

function answer({
  running = [],
  cards = [shipped(1), shipped(2)],
  quiet = false,
  readingAt = at(0),
  privateRunning = 0,
  theyardRunning = 0,
  lane: found = null,
}: Reading) {
  return {
    view: {
      window: '7d',
      as_of: at(0),
      reading_at: readingAt,
      quiet,
      private_running: privateRunning,
      theyard_running: theyardRunning,
      running,
      figures: { today: cards.length, week: cards.length, tests: 7001, stopped: 0 },
      cards,
      versions: cards.length,
      unlisted_today: 0,
      days: [],
      last_listed: cards[0] ?? null,
    },
    lane: found,
  };
}

/** Answers every read of the factory with the reading given, and a ?lane= read with the lane given. */
async function serve(page: Page, reading: Reading) {
  await page.route('**/api/factory?**', async (route) => {
    const asked = new URL(route.request().url()).searchParams.get('lane');
    const found = asked ? (reading.lane ?? null) : null;
    await route.fulfill({ json: answer({ ...reading, lane: found }) });
  });
}

/** The page has drawn no empty value: no lone dash, no NaN, no undefined, no null. */
async function noEmptyValue(page: Page) {
  const text = await page.locator('main').innerText();
  expect(text).not.toMatch(/\bNaN\b|\bundefined\b|\bnull\b/);
  expect(text.split('\n').map((line) => line.trim())).not.toContain('-');
}

test.beforeEach(async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
});

test('with nothing listed building, the band is idle and names the last version and the unlisted lanes', async ({
  page,
}) => {
  // The count is the lanes building this site; the box's other work is never a factory lane.
  await serve(page, { privateRunning: 9, theyardRunning: 2 });
  await openTheYard(page, '/?view=factory');
  const band = page.locator('[data-mock=factory-band]');
  await expect(band).toContainText('Idle');
  await expect(band).toContainText('No listed lane is building right now');
  await expect(band).toContainText('Last shipped 9.1.0.1, Example tidy 1');
  await expect(band).toContainText('2 unlisted lanes are at work.');
  await expect(band.locator('a')).toHaveCount(0);
  await expect(page.locator('[data-mock=factory-private]')).toHaveText(
    'Nothing else shipped today.'
  );
  await noEmptyValue(page);
});

test('with one unlisted lane at work, the idle band says one lane is', async ({ page }) => {
  await serve(page, { privateRunning: 4, theyardRunning: 1 });
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-band]')).toContainText(
    '1 unlisted lane is at work.'
  );
});

test('with nothing ever listed, the idle band still says the suite holds every version', async ({
  page,
}) => {
  await serve(page, { cards: [] });
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-band]')).toContainText(
    'Every version still passes the full test suite before it ships.'
  );
  await expect(page.locator('[data-mock=factory-card]')).toHaveCount(0);
  await expect(page.locator('main')).toContainText('No listed version matches these filters.');
  await noEmptyValue(page);
});

test('a quiet server stops the belt and the clock at its last reading and says when that was', async ({
  page,
}) => {
  await serve(page, {
    running: [lane({ started_at: at(50) })],
    quiet: true,
    readingAt: at(10),
  });
  await openTheYard(page, '/?view=factory');
  const band = page.locator('[data-mock=factory-band]');
  await expect(band).toContainText('No reading for 3 min');
  await expect(band).toContainText('The server last reported at');
  await expect(band).toContainText('the history below is still current');
  // Started 50 minutes ago, last read 10 minutes ago: the clock reads 40 minutes, not 50.
  await expect(band.locator('b')).toHaveText('40 min');
});

test('a reading older than three minutes is quiet even when the server did not say so', async ({
  page,
}) => {
  await serve(page, { running: [lane({})], readingAt: at(5) });
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-band]')).toContainText('No reading for 3 min');
});

test('two running lanes draw two bands, newest first, and a third waits for its page', async ({
  page,
}) => {
  await serve(page, {
    running: [
      lane({ key: 'aaaaaa111111', title: 'Example newest lane', started_at: at(5) }),
      lane({ key: 'bbbbbb222222', title: 'Example older lane', started_at: at(30) }),
      lane({ key: 'cccccc333333', title: 'Example oldest lane', started_at: at(60) }),
    ],
  });
  await openTheYard(page, '/?view=factory');
  const bands = page.locator('[data-mock=factory-band] > a');
  await expect(bands).toHaveCount(2);
  await expect(bands.nth(0)).toContainText('Example newest lane');
  await expect(bands.nth(1)).toContainText('Example older lane');
  await expect(page.locator('[data-mock=factory-band]')).not.toContainText('Example oldest lane');
});

test('a lane in the gate marks two stages done and says nothing is live yet', async ({ page }) => {
  const gate = lane({ state: 'gate' });
  await serve(page, { running: [gate], lane: gate });
  await openTheYard(page, '/?view=factory');
  const band = page.locator('[data-mock=factory-band]');
  await expect(band).toContainText('In the gate');
  await expect(band.locator('li')).toHaveText(['✓Queued', '✓Building', '3In the gate', '4Live']);
  await band.locator('a').first().click();
  await expect(page).toHaveURL(/lane=fedcba987654/);
  const panel = page.locator('[data-mock=lane-panel]');
  await expect(panel).toContainText('2 of 4');
  await expect(panel).toContainText('In the gate');
  await expect(page.locator('[data-mock=lane-stage]').nth(2)).toContainText(
    'The full test suite is running. Nothing is live yet.'
  );
  await noEmptyValue(page);
});

test('a lane the gate stopped names the failed job and goes back to building for its fix', async ({
  page,
}) => {
  const stopped = lane({ state: 'stopped', failed: ['browser 1 of 2'] });
  await serve(page, { running: [stopped], lane: stopped });
  await openTheYard(page, '/?view=factory&lane=fedcba987654');
  await expect(page.locator('[data-mock=lane-panel]')).toContainText('Stopped by the gate');
  const gateStage = page.locator('[data-mock=lane-stage]').nth(2);
  await expect(gateStage).toContainText('The browser 1 of 2 job failed.');
  await expect(gateStage).toContainText('the lane goes back to Building for its fix');
  await noEmptyValue(page);
});

test('a stopped lane with two failed jobs names both', async ({ page }) => {
  const stopped = lane({ state: 'stopped', failed: ['dotnet', 'browser 2 of 2'] });
  await serve(page, { running: [stopped], lane: stopped });
  await openTheYard(page, '/?view=factory&lane=fedcba987654');
  await expect(page.locator('[data-mock=lane-stage]').nth(2)).toContainText(
    'The dotnet, browser 2 of 2 jobs failed.'
  );
});

test('a second attempt is marked on the band and on its page', async ({ page }) => {
  const again = lane({ attempt: 2 });
  await serve(page, { running: [again], lane: again });
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=factory-band]')).toContainText('Attempt 2');
  await openTheYard(page, '/?view=factory&lane=fedcba987654');
  await expect(page.locator('[data-mock=lane-panel]')).toContainText('attempt 2');
});

test('a lane with no plan reported says so, and its band leaves the step out', async ({ page }) => {
  const early = lane({ step: null, steps: null, state: 'queued', started_at: null });
  await serve(page, { running: [early], lane: early });
  await openTheYard(page, '/?view=factory');
  const band = page.locator('[data-mock=factory-band]');
  await expect(band).toContainText('Queued');
  await expect(band).not.toContainText('of its plan');
  await openTheYard(page, '/?view=factory&lane=fedcba987654');
  await expect(page.locator('[data-mock=lane-panel]')).toContainText('not reported yet');
  await expect(page.locator('[data-mock=lane-panel]')).toContainText('0 of 4');
  await noEmptyValue(page);
});

test('a version CodeRabbit did not review says so on its card and its page', async ({ page }) => {
  const missed = shipped(1, { review: 'not_reviewed' });
  const limited = shipped(2, { review: 'rate_limited' });
  await serve(page, { cards: [missed, limited], lane: missed });
  await openTheYard(page, '/?view=factory');
  const cards = page.locator('[data-mock=factory-card]');
  await expect(cards.nth(0)).toContainText('Not reviewed');
  await expect(cards.nth(1)).toContainText('Rate limited');
  await openTheYard(page, '/?view=factory&lane=9.1.0.1');
  await expect(page.locator('main')).toContainText('CodeRabbit did not finish a review in time.');
  await expect(page.locator('[data-mock=lane-panel]')).toContainText('Shipped');
});

test('a shipped lane with a commit links into the public repository', async ({ page }) => {
  const withCommit = shipped(1, { commit: 'abcdef1234567', note: 'Example tests run faster.' });
  await serve(page, { cards: [withCommit], lane: withCommit });
  await openTheYard(page, '/?view=factory&lane=9.1.0.1');
  const link = page.getByRole('link', { name: /See the commit on GitHub/ });
  await expect(link).toHaveAttribute(
    'href',
    'https://github.com/SteveStout/TheYard/commit/abcdef1234567'
  );
  await expect(page.locator('main')).toContainText('Example tests run faster.');
  await expect(page.locator('main')).toContainText('7,001');
});

test('while the first read is out the lane page holds, and a failed read draws no empty value', async ({
  page,
}) => {
  let release: () => void = () => undefined;
  const held = new Promise<void>((done) => (release = done));
  await page.route('**/api/factory?**', async (route) => {
    await held;
    await route.fulfill({ status: 503, body: 'down' });
  });
  await openTheYard(page, '/?view=factory&lane=fedcba987654');
  await expect(page.locator('main')).toContainText('Reading the factory…');
  release();
  await noEmptyValue(page);
});

test('the rail item opens the factory from another page and the address bar goes back', async ({
  page,
}) => {
  await serve(page, {});
  await openTheYard(page, '/?view=inventory');
  await page.locator('button[title="Factory"]').first().click();
  await expect(page).toHaveURL(/view=factory/);
  await expect(page.locator('[data-mock=factory-head]')).toContainText(
    'AI writes it. My gates decide what ships.'
  );
  await page.goBack();
  await expect(page).not.toHaveURL(/view=factory/);
});
// #endregion factory-states
