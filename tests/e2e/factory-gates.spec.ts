import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

// #region factory-gates
/**
 * The factory page leads with the gates (ADR: The factory page leads with the gates). The gate line draws from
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
// #endregion factory-gates
