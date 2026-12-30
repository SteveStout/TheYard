import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region factory-gates
/**
 * The factory page leads with the gates (ADR: The factory page leads with the gates). The gate line, the Gates tab, a
 * release's page and a stopped run's page draw from
 * /api/factory/releases, read once a visit: these read the real answer, then answer it changed, with one extra gate in
 * the list (a gate added later, newer than the release), a record with a failure, and a stopped run whose log names no
 * check. Measured at 390 and 1440: no sideways scroll, the stations' marks on one line at a desk and one under the
 * other on a phone, a release older than a gate's first version dashed, and a failure never drawn green.
 */
const WIDTHS = [1440, 390] as const;

type Answer = {
  gates: {
    id: string;
    name: string;
    line: number | null;
    since: string | null;
    items: unknown[];
    count: string[];
  }[];
  rows: {
    version: string;
    suites: { id: string; failed: number; carried: string | null }[] | null;
  }[];
  stops: { latest: { run: number; version: string; at: string; failed: string[] }[] };
  review: { major: number };
};

/** The real answer, as the API gives it to every visitor. */
async function realAnswer(page: Page): Promise<Answer> {
  const response = await page.request.get('http://localhost:5210/api/factory/releases');
  expect(response.status()).toBe(200);
  return (await response.json()) as Answer;
}

/** Every read of the releases answers this. */
async function answerWith(page: Page, answer: unknown) {
  await page.route('**/api/factory/releases**', (route) => route.fulfill({ json: answer }));
}

async function noSidewaysScroll(page: Page) {
  const over = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(over).toBeLessThanOrEqual(0);
}

/** The top of each station's mark, relative to the page. */
async function markTops(page: Page): Promise<number[]> {
  return page
    .locator('[data-mock=gate-station] > span:first-child')
    .evaluateAll((marks) =>
      marks.map((mark) => Math.round(mark.getBoundingClientRect().top + window.scrollY))
    );
}

test('the Live tab leads with the headline, the gate line and its line, the nine stations on one line at a desk', async ({
  page,
}) => {
  const real = await realAnswer(page);
  for (const width of WIDTHS) {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await openTheYard(page, '/?view=factory');
    await expect(page.locator('[data-mock=factory-head] h1')).toHaveText(
      'AI writes it. My gates decide what ships.'
    );
    const line = page.locator('[data-mock=gate-line]');
    await expect(line).toHaveAttribute('data-read', 'read');
    await expect(page.locator('[data-mock=gate-caption]')).toContainText(real.rows[0]!.version);
    await expect(page.locator('[data-mock=gate-station]')).toHaveCount(9);
    await expect(line).toContainText('Site check');
    await expect(page.locator('[data-mock=gate-proofline]')).toContainText(
      'releases carry their test record'
    );
    await expect(page.locator('[data-mock=gate-stopline]')).toContainText('Nothing shipped');
    await expect(page.locator('[data-mock=factory-lede]')).toContainText('Claude writes the code.');
    // The three tabs are one pill on one line, on a phone beside Filter and sort.
    const tabTops = await page
      .locator('[data-mock=factory-tabs] a')
      .evaluateAll((tabs) => tabs.map((tab) => Math.round(tab.getBoundingClientRect().top)));
    expect(tabTops).toHaveLength(3);
    expect(new Set(tabTops).size).toBe(1);
    const tops = await markTops(page);
    if (width === 1440) expect(new Set(tops).size).toBe(1);
    else expect(new Set(tops).size).toBe(9);
    // The head, the gate line and the tabs come in that order.
    const order = await Promise.all(
      ['factory-head', 'gate-line', 'factory-tabs', 'factory-band'].map((name) =>
        page
          .locator(`[data-mock=${name}]`)
          .first()
          .evaluate((node) => node.getBoundingClientRect().top)
      )
    );
    expect(order).toEqual([...order].sort((a, b) => a - b));
    await noSidewaysScroll(page);
  }
});

test('a gate added later takes its place on the line, a release older than it is dashed, and a failure is never green', async ({
  page,
}) => {
  const real = await realAnswer(page);
  const newest = real.rows[0]!;
  const extra = {
    ...real.gates.find((gate) => gate.id === 'browser')!,
    id: 'extra',
    name: 'Extra check',
    line: 7,
    tab: 11,
    since: '99.0.0.0',
  };
  const gates = [
    ...real.gates.map((gate) =>
      gate.line !== null && gate.line >= 7 ? { ...gate, line: gate.line + 1 } : gate
    ),
    extra,
  ];
  const failed = {
    ...newest,
    suites: (newest.suites ?? []).map((suite) =>
      suite.id === 'xunit-sqlite' ? { ...suite, failed: 1 } : suite
    ),
  };
  const stop = { ...real.stops.latest[0]!, failed: [] };
  await answerWith(page, {
    ...real,
    gates,
    rows: [failed, ...real.rows.slice(1)],
    stops: { ...real.stops, latest: [stop] },
  });
  for (const width of WIDTHS) {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await openTheYard(page, '/?view=factory');
    const stations = page.locator('[data-mock=gate-station]');
    await expect(stations).toHaveCount(10);
    const added = stations.nth(6);
    await expect(added).toContainText('Extra check');
    await expect(added).toHaveAttribute('data-mark', 'notyet');
    await expect(added).toContainText('Not in place yet');
    const dotnet = stations.filter({ hasText: '.NET' }).first();
    await expect(dotnet).toHaveAttribute('data-mark', 'red');
    await expect(dotnet).toContainText('1 failed');
    await expect(page.locator('[data-mock=gate-stopline]')).toContainText('The log names no check');
    const tops = await markTops(page);
    if (width === 1440) expect(new Set(tops).size).toBe(1);
    await noSidewaysScroll(page);
    await openTheYard(page, '/?view=factory&tab=gates');
    await expect(page.locator('[data-mock=gates-row]')).toHaveCount(12);
    await expect(page.locator('[data-mock=gates-row]').last()).toContainText('Not in place yet');
    await noSidewaysScroll(page);
  }
});

test('with no answer the stations wait unmarked and none is drawn green', async ({ page }) => {
  await page.route('**/api/factory/releases**', (route) =>
    route.fulfill({ status: 503, body: '' })
  );
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=gate-station]')).toHaveCount(9);
  await expect(page.locator('[data-mock=gate-line]')).toHaveAttribute('data-read', 'waiting');
  await expect(page.locator('[data-mock=gate-station][data-mark=ok]')).toHaveCount(0);
});
/** The left and right edge of each element a selector names, the first of each. */
async function edges(page: Page, names: string[]): Promise<[number, number][]> {
  return Promise.all(
    names.map((name) =>
      page
        .locator(`[data-mock=${name}]`)
        .first()
        .evaluate((node) => {
          const box = node.getBoundingClientRect();
          return [Math.round(box.left), Math.round(box.right)] as [number, number];
        })
    )
  );
}

async function heights(page: Page, selector: string): Promise<number[]> {
  return page
    .locator(selector)
    .evaluateAll((nodes) => nodes.map((node) => Math.round(node.getBoundingClientRect().height)));
}

test('the Gates tab draws every gate, a square a release, the charts, the fifteen numbers and the stops on one column', async ({
  page,
}) => {
  const real = (await realAnswer(page)) as Answer & { counts: { releases: number } };
  for (const width of WIDTHS) {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await openTheYard(page, '/?view=factory&tab=gates');
    await expect(page.locator('[data-mock=factory-head] h1')).toHaveText(
      'AI writes it. My gates decide what ships.'
    );
    await expect(page.locator('[data-mock=factory-tabs] a')).toHaveText([
      'Live',
      'History',
      'Gates',
    ]);
    await expect(page.locator('[data-mock=gates-figure]')).toHaveCount(4);
    await expect(page.locator('[data-mock=gates-row]')).toHaveCount(
      real.gates.filter((gate) => gate.tab !== null).length
    );
    await expect(page.locator('[data-mock=proof-cell]')).toHaveCount(real.counts.releases);
    await expect(page.locator('[data-mock=proof-release]')).toHaveCount(8);
    await expect(page.locator('[data-mock=gates-number]')).toHaveCount(15);
    await expect(page.locator('[data-mock=gates-stopped]')).toHaveCount(6);
    await expect(page.locator('[data-mock=gates-crchart]')).toContainText('rate limited');
    await expect(page.locator('[data-mock=gates-row]').first()).toContainText('No reading');
    // CodeRabbit's row carries its totals so far, read from the review counts.
    await expect(
      page.locator('[data-mock=gates-row]').filter({ hasText: 'CodeRabbit' })
    ).toContainText(`So far: ${real.review.major.toLocaleString('en-US')} major`);
    // One column: every section shares the page's left and right edge.
    const sides = await edges(page, [
      'gates-figures',
      'gates-list',
      'proof-section',
      'gates-ratchet',
      'gates-stoplist',
    ]);
    expect(new Set(sides.map((side) => side.join(','))).size).toBe(1);
    const tiles = await heights(page, '[data-mock=gates-figure]');
    expect(Math.max(...tiles) - Math.min(...tiles)).toBeLessThanOrEqual(2);
    if (width === 1440) {
      const charts = await heights(page, '[data-mock=gates-stopchart], [data-mock=gates-crchart]');
      expect(Math.abs(charts[0]! - charts[1]!)).toBeLessThanOrEqual(2);
    }
    await noSidewaysScroll(page);
  }
  await page.locator('[data-mock=proof-more]').click();
  await expect(page.locator('[data-mock=proof-release]')).toHaveCount(28);
});

test('a release has a page with its report card and three ways to check it, and a stopped run a page that shipped nothing', async ({
  page,
}) => {
  const real = await realAnswer(page);
  const run = real.stops.latest[0]!.run;
  for (const width of WIDTHS) {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await openTheYard(page, '/?view=factory&release=1.0.5.429');
    await expect(page.locator('h1')).toHaveText('Release 1.0.5.429');
    await expect(page.locator('[data-mock=report-card]')).toHaveCount(1);
    await expect(page.locator('[data-mock=report-check]')).toHaveCount(13);
    await expect(page.locator('[data-mock=proof-step]')).toHaveCount(3);
    await expect(page.locator('[data-mock=proof-command]')).toHaveText(
      'git show 35cfd15:data/test-results.json'
    );
    await expect(page.locator('[data-mock=proof-panel]')).toContainText('90 days');
    await expect(page.locator('[data-mock=report-check][data-mark=ok]').first()).toBeVisible();
    await noSidewaysScroll(page);

    await openTheYard(page, `/?view=factory&run=${run}`);
    await expect(page.locator('h1')).toHaveText('A run the gate stopped');
    await expect(page.locator('[data-mock=report-card]')).toContainText('Stopped by the gate');
    await expect(page.locator('[data-mock=report-card]')).toContainText('did not change');
    await expect(page.locator('[data-mock=report-card]')).toContainText('Not named in the log');
    await expect(page.locator('[data-mock=lane-panel]')).toContainText('Nothing');
    await noSidewaysScroll(page);
  }
  await openTheYard(page, '/?view=factory&run=1');
  await expect(page.getByText('This lane is not listed.')).toBeVisible();
  await openTheYard(page, '/?view=factory&release=1.0.3.65');
  await expect(page.locator('[data-mock=report-check][data-mark=ok]')).toHaveCount(0);
  await expect(page.locator('[data-mock=report-card]')).toContainText('No record of its own');
});

test('the gate line caption, the last stop and the proof line open the release, the run and the Gates tab', async ({
  page,
}) => {
  const real = await realAnswer(page);
  await openTheYard(page, '/?view=factory');
  await expect(page.locator('[data-mock=gate-caption]')).toHaveAttribute(
    'href',
    `/?view=factory&release=${real.rows[0]!.version}`
  );
  await expect(page.locator('[data-mock=gate-stopline]')).toHaveAttribute(
    'href',
    `/?view=factory&run=${real.stops.latest[0]!.run}`
  );
  await page.locator('[data-mock=gate-caption]').click();
  await expect(page).toHaveURL(
    new RegExp(`release=${real.rows[0]!.version.replaceAll('.', '\\.')}`)
  );
  await expect(page.locator('[data-mock=report-card]')).toHaveCount(1);
});
test('the states sheet draws: a signed proof, a run page GitHub deleted, a carried line, coverage not read yet and a failed record', async ({
  page,
}) => {
  const read = await page.request.get(
    'http://localhost:5210/api/factory/releases?release=1.0.5.430'
  );
  const real = (await read.json()) as Answer & {
    release: {
      version: string;
      ran_at: string;
      attested: boolean | null;
      coverage: unknown;
      suites: { id: string; carried: string | null }[];
    };
  };
  const old = new Date(Date.now() - 120 * 86_400_000).toISOString();
  await answerWith(page, {
    ...real,
    release: { ...real.release, attested: true, ran_at: old, coverage: null },
  });
  await openTheYard(page, '/?view=factory&release=1.0.5.430');
  const proof = page.locator('[data-mock=proof-panel]');
  await expect(proof).toContainText('GitHub signed that CI on main passed for this commit');
  await expect(proof).toContainText('GitHub has deleted the page');
  await expect(page.locator('[data-mock=proof-command]')).toContainText('gh attestation verify');
  const carried = page.locator('[data-mock=report-check]').filter({ hasText: '.NET tests again' });
  await expect(carried).toHaveAttribute('data-mark', 'carried');
  await expect(carried).toContainText('carried from 1.0.5.429');
  const coverage = page
    .locator('[data-mock=report-check]')
    .filter({ hasText: 'Coverage, after landing' });
  await expect(coverage).toHaveAttribute('data-mark', 'none');
  await expect(coverage).toContainText('no reading yet');
  await page.unrouteAll();

  await openTheYard(page, '/?view=factory&release=1.0.4.122');
  await expect(page.locator('[data-mock=report-card]')).toContainText(
    'The record shows a failed test'
  );
  await expect(page.locator('[data-mock=report-check][data-mark=red]')).toHaveCount(1);
  await expect(page.locator('[data-mock=proof-step]').first()).toHaveAttribute('data-mark', 'warn');
  await expect(page.locator('[data-mock=proof-step]').nth(1)).toContainText(
    'Releases name their run from 1.0.5.88 on.'
  );
});
test('on a phone the Gates tab lays its figures two by two and every gate row stacks, all inside the screen', async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openTheYard(page, '/?view=factory&tab=gates');
  await expect(page.locator('[data-mock=gates-figure]')).toHaveCount(4);
  const figures = await page
    .locator('[data-mock=gates-figure]')
    .evaluateAll((nodes) => nodes.map((node) => Math.round(node.getBoundingClientRect().top)));
  expect(new Set(figures).size).toBe(2);
  const rows = page.locator('[data-mock=gates-row]');
  const count = await rows.count();
  for (let at = 0; at < count; at++) {
    const box = await rows.nth(at).boundingBox();
    expect(box!.x + box!.width).toBeLessThanOrEqual(390);
  }
  const wall = await page.locator('[data-mock=proof-wall]').boundingBox();
  expect(wall!.x + wall!.width).toBeLessThanOrEqual(390);
  const releases = page.locator('[data-mock=proof-release]');
  await expect(releases.first()).toHaveAttribute('href', /release=/);
  await expect(page.locator('[data-mock=gates-stopped]').first()).toHaveAttribute('href', /run=/);
  await releases.first().click();
  await expect(page.locator('[data-mock=report-card]')).toHaveCount(1);
  await page.goBack();
  await expect(page.locator('[data-mock=gates-body]')).toBeVisible();
  await noSidewaysScroll(page);
});
// #endregion factory-gates
