import { expect, test, type Page } from '@playwright/test';
import { TILE_KEYS } from '../../src/lib/statTiles';
import { openTheYard } from './app';
import { signIn } from './signIn';

// #region open-card
/**
 * Open a card on the workbench from its rail, the way a visitor does (ADR: The
 * Admin tab, as a product, the addendum on the workbench): one card at a time,
 * so a test that reads three cards opens three.
 */
async function openCard(page: Page, slug: string): Promise<void> {
  await page.getByTestId(`bench-link-${slug}`).click();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', slug);
}
// #endregion open-card

test('the Admin tab shows the running system reporting on itself', async ({ page, request }) => {
  await openTheYard(page);
  await page
    .getByRole('navigation', { name: 'Project documents' })
    .getByRole('button', { name: 'Admin', exact: true })
    .click();
  await expect(page.getByRole('heading', { level: 1, name: 'Admin' })).toBeVisible();
  // The tab opens on the Overview (1.0.3.128); the health card is the next on the rail.
  await expect(page.getByTestId('overview-card')).toBeVisible();
  await openCard(page, 'health');
  // The health card waits on every store the container runs. On the gate's
  // Cosmos DB pass that is two real stores reached from this machine, each
  // behind a token acquisition on a cold process, and the relational one is a
  // serverless database that wakes in tens of seconds after a quiet stretch
  // (the connection carries a sixty-second resume budget for exactly that,
  // YardConnection's resume-budget region). Five seconds was the default
  // assertion budget, and on 2026-09-09 the card was still loading at five on
  // a pass that was otherwise green; the wait is the application's own, so
  // the assertion gets most of the test's minute rather than a twelfth of it.
  await expect(page.getByTestId('health-card')).toContainText('healthy', { timeout: 45_000 });
  // Every check shows how long it took (ADR-010, second pass).
  await expect(page.getByTestId('check-duration').first()).toHaveText(/^\d+ ms$/);
  expect(await page.getByTestId('check-duration').count()).toBeGreaterThanOrEqual(3);
  // One card at a time since the workbench: each one below is opened from the rail.
  await openCard(page, 'errors');
  await expect(page.getByTestId('errors-card')).toBeVisible();
  await openCard(page, 'azure');
  await expect(page.getByTestId('azure-card')).toBeVisible();
  // Telemetry is wired at deploy time, so a local run must render the card's
  // "not configured" state rather than an empty box or a crash (ADR-024).
  await openCard(page, 'telemetry');
  await expect(page.getByTestId('telemetry-card')).toBeVisible();
  await expect(page.getByTestId('telemetry-card')).toContainText('Traffic, last hour');
  await openCard(page, 'timing');
  await expect(page.getByTestId('timing-card')).toContainText('Path');
  // The status summary reads as a sentence. It used to render "367 of 200",
  // which is two numbers and no relationship between them, on the page whose
  // whole job is being readable by somebody who did not write it.
  await expect(page.getByTestId('timing-card')).toContainText(/Answers: \d+ with status \d{3}/);
  // The two stores get the same two lines, and a container with no document
  // store says so in words rather than leaving the line out (ADR: Backends,
  // side by side, the addendum on parity). The ship gate runs this on both
  // shapes: SQLite alone, and both stores with the document one the default.
  // A time the ring kept as zero whole milliseconds reads "under 1 ms", and an
  // empty window says it has nothing to time rather than printing a zero.
  const ms = '(under 1 ms|[\\d,]+ ms)';
  await expect(page.getByTestId('timing-sql')).toHaveText(
    new RegExp(
      `^SQL: (p50 ${ms}, p95 ${ms}, slowest ${ms}|no statements in the ring yet, so there is nothing to time)\\.$`
    )
  );
  const shape = (await (await request.get('http://localhost:5210/api/stores')).json()) as {
    stores: unknown[];
  };
  await expect(page.getByTestId('timing-store')).toHaveText(
    shape.stores.length > 1
      ? new RegExp(
          `^Document store: (p50 ${ms}, p95 ${ms}, slowest ${ms}|nothing to time), [\\d.]+ RU over the window, `
        )
      : /^Document store: none on this container/
  );
  // The SQL card on a relational container, the operations card on the
  // document one: the same page, whichever store it is on (ADR: What the store
  // is actually doing).
  // Every shape the gate runs has a relational store, so the SQL card is there.
  await openCard(page, 'sql');
  await expect(page.getByTestId('sql-card')).toBeVisible();
  await openCard(page, 'log');
  await expect(page.getByTestId('log-card')).toContainText('Category');
  // The document store gets a console line per operation, the way every SQL
  // statement gets one (ADR: What the store is actually doing, addendum); on
  // the two-store shape the log card shows it.
  if (shape.stores.length > 1) {
    await expect(page.getByTestId('log-card')).toContainText('Executed Cosmos DB');
  }
  await page.getByRole('button', { name: 'Back to inventory' }).click();
  await expect(page.getByRole('heading', { name: 'Inventory' })).toBeVisible();
});

test('every page this container serves is checked, and the card says what is down (ADR: Every page, checked at every roll)', async ({
  page,
  request,
}) => {
  await openTheYard(page, '/?view=admin&card=pages');
  const card = page.getByTestId('pages-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('Every page, checked');

  // The sweep runs when the container starts, so by the time a browser has
  // opened the tab it has either finished or is finishing. Eighty-odd
  // addresses on a cold process, each document expanding its live blocks as
  // it is served, is a second or two on a quiet machine and longer on a gate
  // running two suites beside itself; the button below is the fallback when
  // the cooldown has passed rather than the way in.
  const summary = card.getByTestId('pages-summary');
  await expect(summary).toBeVisible({ timeout: 120_000 });
  await expect(summary).toContainText(/\d+ of \d+ addresses answered/);
  await expect(card.getByTestId('pages-all-up')).toBeVisible();

  // Every address, and the same numbers on the wire as on the card.
  await card.getByTestId('pages-show-all').click();
  await expect(card.getByTestId('pages-table')).toContainText('/api/docs/performance');

  const wire = (await (await request.get('http://localhost:5210/api/admin/pages')).json()) as {
    status: string;
    report: {
      checked: number;
      up: number;
      entries: { address: string; kind: string; content_type: string | null }[];
    } | null;
  };
  expect(wire.report).not.toBeNull();
  expect(wire.report!.up).toBe(wire.report!.checked);
  expect(wire.report!.checked).toBeGreaterThan(50);
  const performance = wire.report!.entries.find(
    (entry) => entry.address === '/api/docs/performance'
  );
  expect(performance?.content_type).toBe('text/markdown');
});

test('the machines card shows the container, the relational store and the document store (ADR: What the machines are doing)', async ({
  page,
  request,
}) => {
  await openTheYard(page, '/?view=admin&card=machines');
  const card = page.getByTestId('machines-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('What the machines are doing');

  // The sampler takes its first reading as the process starts, so there is
  // always one by the time a browser has opened the tab.
  await expect(card.getByTestId('machines-container-line')).toContainText(/\d+(\.\d+)? MB of \d+/, {
    timeout: 60_000,
  });
  await expect(card.getByTestId('machines-container-table')).toContainText('MB');

  // The suite runs on SQLite, which keeps no resource view of itself, and the
  // card says which store it is looking at instead of drawing a zero. On the
  // Cosmos DB pass the document block carries the charges instead.
  const wire = (await (await request.get('http://localhost:5210/api/admin/machines')).json()) as {
    container: {
      memory_limit_mb: number;
      processors: number;
      samples: { working_set_mb: number }[];
    };
    relational: { available: boolean; note: string | null };
    document: { available: boolean; free_request_units_per_second: number };
  };
  expect(wire.container.samples.length).toBeGreaterThan(0);
  expect(wire.container.memory_limit_mb).toBeGreaterThan(0);
  expect(wire.container.processors).toBeGreaterThan(0);
  expect(wire.document.free_request_units_per_second).toBe(1000);

  // One chart per resource, drawn from the same readings the tables carry
  // (ADR: What the machines are doing, the addendum on drawing them). The
  // container always has one; the two stores have one each where the store
  // had something to say.
  await expect(card.getByTestId('machine-chart-container')).toBeVisible();
  await expect(card.getByTestId('machine-chart-container-memory')).toHaveCount(1);
  await expect(
    card.getByTestId('machine-chart-relational').or(card.getByTestId('machines-relational-note'))
  ).toBeVisible();
  await expect(
    card.getByTestId('machine-chart-document').or(card.getByTestId('machines-document-note'))
  ).toBeVisible();
  if (!wire.relational.available) {
    expect(wire.relational.note).toBeTruthy();
    await expect(card.getByTestId('machines-relational-note')).toBeVisible();
  } else {
    // Folded behind More since 1.0.3.129, so it is on the page and not yet open.
    await expect(card.getByTestId('machines-relational-table')).toBeAttached();
  }
});

test('the machines card offers a day, a week and a month beside the hour, and a window with nothing kept says so (ADR: What the machines are doing)', async ({
  page,
  request,
}) => {
  await openTheYard(page, '/?view=admin&card=machines&pin=traffic');
  const card = page.getByTestId('machines-card');
  await expect(card.getByTestId('machines-container-line')).toBeVisible({ timeout: 60_000 });

  // The hour is what the card opens on, and it is this process's own memory.
  // The window is chosen on the traffic card, and the machines card follows it.
  await expect(page.getByTestId('machines-window-1h')).toHaveAttribute('aria-pressed', 'true');
  await expect(card.getByTestId('machines-history')).toHaveCount(0);

  const wire = (await (
    await request.get('http://localhost:5210/api/admin/machines?window=24h')
  ).json()) as {
    windows: string[];
    history: { window: string; kept: boolean; available: boolean; bucket_minutes: number };
  };
  expect(wire.windows).toEqual(['1h', '24h', '7d', '30d']);
  expect(wire.history.window).toBe('24h');
  expect(wire.history.kept).toBe(true);
  expect(wire.history.bucket_minutes).toBe(5);

  await page.getByTestId('machines-window-24h').click();
  await expect(page.getByTestId('machines-window-24h')).toHaveAttribute('aria-pressed', 'true');
  if (wire.history.available) {
    // The Cosmos DB pass: the window is kept, and the card says how much of it
    // the store holds rather than drawing a full line through a day it was not
    // running for.
    await expect(card.getByTestId('machines-history-line')).toContainText('of 288 buckets', {
      timeout: 30_000,
    });
  } else {
    // SQLite has no document store beside it, so nothing is kept, and the card
    // says that in words instead of drawing an empty chart.
    await expect(card.getByTestId('machines-history-note')).toContainText('is not kept here', {
      timeout: 30_000,
    });
  }
  // The hour is still on the card under it, labelled as what it is.
  await expect(card).toContainText('as this process remembers the last hour');
});

test('the traffic card draws how busy, how fast and how many errors, a minute at a time (ADR: The Admin tab, as a product)', async ({
  page,
  request,
}) => {
  // Something to draw: a few real requests, which the ring keeps and this tab's own reads do not add to.
  for (const path of ['/api/vehicles?limit=5', '/api/facets', '/api/vehicles/not-a-vehicle']) {
    await request.get(`http://localhost:5210${path}`);
  }
  const wire = (await (await request.get('http://localhost:5210/api/admin/machines')).json()) as {
    traffic: {
      ring: number;
      minutes: {
        at: string;
        requests: number;
        p50_ms: number;
        p95_ms: number;
        client_errors: number;
      }[];
    };
  };
  expect(wire.traffic.ring).toBe(500);
  expect(wire.traffic.minutes.length).toBeGreaterThan(0);
  expect(wire.traffic.minutes.reduce((sum, minute) => sum + minute.requests, 0)).toBeGreaterThan(2);
  // The vehicle that does not exist is a 404, and a 404 is counted as one.
  expect(
    wire.traffic.minutes.reduce((sum, minute) => sum + minute.client_errors, 0)
  ).toBeGreaterThan(0);

  await openTheYard(page, '/?view=admin&card=traffic');
  const card = page.getByTestId('traffic-card');
  // Four numbers in plain words, in place of one sentence in status codes and percentiles.
  const requests = card.getByTestId('traffic-stat-requests');
  await expect(requests).toContainText(/requests in the last (hour|minute|\d+ minutes)/, {
    timeout: 60_000,
  });
  await expect(requests).toContainText(/\d/);
  await expect(card.getByTestId('traffic-stat-typical')).toContainText('Typical answer');
  await expect(card.getByTestId('traffic-stat-slow')).toContainText('Slow answers');
  await expect(card.getByTestId('traffic-stat-errors')).toContainText('turned away');
  await expect(card.getByTestId('traffic-chart-requests')).toBeVisible();
  await expect(card.getByTestId('traffic-chart-timing-p95')).toHaveCount(1);
  await expect(card.getByTestId('traffic-chart-errors-4xx')).toHaveCount(1);
});

test('the traffic card asks its three questions as headings, and says a clean run in words (ADR: The Admin tab, as a product)', async ({
  page,
  request,
}) => {
  // Something to draw, and one request the site turns away, which is not a failure of the site's.
  for (const path of ['/api/vehicles?limit=5', '/api/facets', '/api/vehicles/not-a-vehicle']) {
    await request.get(`http://localhost:5210${path}`);
  }
  await openTheYard(page, '/?view=admin&card=traffic');
  const card = page.getByTestId('traffic-card');
  await expect(card.getByTestId('traffic-stats')).toBeVisible({ timeout: 60_000 });
  // The one somebody opens the tab to find out comes first.
  await expect(card.getByRole('heading', { level: 3 })).toHaveText([
    'Did anything fail?',
    'How busy is it?',
    'How fast does it answer?',
  ]);
  // A flat line at zero reads as a chart that did not load, so zero is said in words.
  // The sentence and the block are made of the same count, so they are held to each other and
  // not to a number read a moment earlier: other tests share this API and its hour, and one of
  // them drawing a server error between two reads is not this card failing. A run with none,
  // which is what this suite is unless something else broke, says so in words and as good news.
  const fail = card.getByTestId('traffic-fail-line');
  const block = card.getByTestId('traffic-stat-errors');
  await expect(async () => {
    const clean = (await block.getAttribute('data-tone')) === 'good';
    await expect(block.locator('span').nth(1)).toHaveText(clean ? '0' : /^[1-9][\d,]*$/, {
      timeout: 2_000,
    });
    // The hour is the request ring, which on a busy run reaches back fewer
    // minutes than sixty and says how many.
    const stretch = 'hour|(minute|\\d+ minutes), all the request ring holds';
    await expect(fail).toHaveText(
      clean
        ? new RegExp(`^goodNo server errors in the last (${stretch})\\.$`)
        : new RegExp(`^needs attention[\\d,]+ server errors? in the last (${stretch})\\.$`),
      { timeout: 2_000 }
    );
  }).toPass({ timeout: 30_000 });
  // A number on an axis is a number of something.
  await expect(card.getByTestId('traffic-chart-errors-unit')).toHaveText('errors / min');
  await expect(card.getByTestId('traffic-chart-requests-unit')).toHaveText('requests / min');
  await expect(card.getByTestId('traffic-chart-timing-unit')).toHaveText('ms');
});

test('no series line on the traffic card wears a status colour it has not earned (ADR: The Admin tab, as a product)', async ({
  page,
  request,
}) => {
  for (const path of ['/api/vehicles?limit=5', '/api/facets', '/api/vehicles/not-a-vehicle']) {
    await request.get(`http://localhost:5210${path}`);
  }
  await openTheYard(page, '/?view=admin&card=traffic');
  const card = page.getByTestId('traffic-card');
  await expect(card.getByTestId('traffic-chart-timing')).toBeVisible({ timeout: 60_000 });
  // The status colours, read off the token sheet the page is running on.
  const status = await page.evaluate(() => {
    const probe = document.createElement('span');
    document.body.append(probe);
    const colours = ['--color-success', '--color-warning', '--color-danger'].map((token) => {
      probe.style.color = `var(${token})`;
      return getComputedStyle(probe).color;
    });
    probe.remove();
    return colours;
  });
  expect(new Set(status).size).toBe(3);
  const stroke = (testId: string) =>
    card
      .getByTestId(testId)
      .locator('path')
      .evaluate((path) => getComputedStyle(path).stroke);
  // The typical line and the slow line are two series, not a good one and a bad one.
  for (const line of ['traffic-chart-timing-p50', 'traffic-chart-timing-p95']) {
    expect(status).not.toContain(await stroke(line));
  }
  expect(await stroke('traffic-chart-timing-p50')).not.toBe(
    await stroke('traffic-chart-timing-p95')
  );
  // How busy is a series too, and a turned-away request is the visitor's, not something wrong with the site.
  expect(status).not.toContain(await stroke('traffic-chart-requests-requests'));
  expect(status).not.toContain(await stroke('traffic-chart-errors-4xx'));
  // A server error is something wrong, so its line is the one that may be the danger colour.
  expect(await stroke('traffic-chart-errors-5xx')).toBe(status[2]);
  // And nowhere on the tab is a chart's line a good one or a warning one.
  await expect(page.locator('svg [data-tone="good"], svg [data-tone="warn"]')).toHaveCount(0);
});

test('a browser error reaches the Admin tab (ADR-023)', async ({ page, request }) => {
  const marker = `e2e boundary probe ${Date.now()}`;
  const posted = await request.post('http://localhost:5210/api/errors/client', {
    data: { message: marker, stack: 'at VehicleCard', path: '/?probe=1' },
  });
  expect(posted.status()).toBe(204);

  await openTheYard(page, '/?view=admin&card=errors');
  await expect(page.getByTestId('errors-card')).toContainText(marker);
});

test('?view=admin deep-links straight to the Admin tab, on its first card, the Overview: four questions, each with its normal range (1.0.3.128)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin');
  await expect(page.getByRole('heading', { level: 1, name: 'Admin' })).toBeVisible();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'overview');
  const card = page.getByTestId('overview-card');
  await expect(card).toBeVisible();
  for (const row of ['up', 'fast', 'cost', 'broke']) {
    await expect(card.getByTestId(`overview-${row}`)).toHaveCount(1);
    await expect(card.getByTestId(`overview-${row}-range`)).toContainText(/^Normal: .+/);
  }
  await expect(card.getByTestId('overview-cost-range')).toContainText('$60');
  // Up says every check and every page once the health read lands, and when the process started.
  await expect(card.getByTestId('overview-up')).toContainText(/\d+ of \d+ checks/, {
    timeout: 45_000,
  });
  await expect(card.getByTestId('overview-up')).toContainText('restarted');
});

// #region workbench
test('an address naming a card opens that card, and the rail marks it (the workbench)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=timing');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
  await expect(page.getByTestId('timing-card')).toBeVisible();
  // One card at a time: the others are not on the page at all.
  await expect(page.getByTestId('health-card')).toHaveCount(0);
  await expect(page.getByTestId('bench-link-timing')).toHaveAttribute('aria-current', 'page');
  await expect(page.getByTestId('bench-crumb')).toContainText('Is it fast?');
  await expect(page).toHaveURL(/[?&]card=timing(&|$)/);
});

test('a name that is no card opens the Overview, and the rail says so (the workbench)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=nothing-by-this-name');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'overview');
  await expect(page.getByTestId('overview-card')).toBeVisible();
  await expect(page.getByTestId('bench-unknown')).toContainText('nothing-by-this-name');
  // The address stops naming what is not there.
  await expect(page).not.toHaveURL(/card=/);
});

test('Back after two cards returns to the first, and the back button leaves the tab in one step (the workbench)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin');
  await openCard(page, 'timing');
  await openCard(page, 'errors');
  await page.goBack();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
  await page.goBack();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'overview');
  await page.goForward();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
  // Two cards deep, the view's own back button still goes where it says.
  await openTheYard(page);
  await page
    .getByRole('navigation', { name: 'Project documents' })
    .getByRole('button', { name: 'Admin', exact: true })
    .click();
  await openCard(page, 'timing');
  await openCard(page, 'errors');
  await page.getByRole('button', { name: 'Back to inventory' }).click();
  await expect(page.getByRole('heading', { name: 'Inventory' })).toBeVisible();
});

test("the strip's Health tile opens the health card (the workbench)", async ({ page }) => {
  await openTheYard(page, '/?view=admin&card=timing');
  await expect(page.getByTestId('tile-health')).toHaveAttribute('href', '?view=admin&card=health');
  await page.getByTestId('tile-health').click();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'health');
  await expect(page.getByTestId('health-card')).toBeVisible();
});

// #region every-card
test('Next walks every card on the rail, and every one opens to a card with its name, the key-only one too (1.0.3.30)', async ({
  page,
}) => {
  // The reset card drew nothing without the key, so Previous from the first card landed on an empty bench.
  // The walk starts on the first card on the rail, the Overview since 1.0.3.128.
  await openTheYard(page, '/?view=admin');
  const open = page.getByTestId('bench-open');
  // The rail comes with the tab's own chunk; its links are waited for, not assumed
  // (1.0.3.31: the gate read them once before they had drawn and found none).
  const rail = page.getByTestId('bench-rail').first().locator('[data-testid^="bench-link-"]');
  await expect(rail.first()).toBeAttached({ timeout: 30_000 });
  const slugs = await rail.evaluateAll((links) =>
    links.map((link) => (link.getAttribute('data-testid') ?? '').replace('bench-link-', ''))
  );
  expect(slugs.length).toBeGreaterThanOrEqual(19);
  for (const slug of slugs) {
    await expect(open).toHaveAttribute('data-card', slug);
    await expect(open.locator('article h2').first()).toBeVisible({ timeout: 30_000 });
    await expect(page.getByTestId('render-error')).toHaveCount(0);
    await page.getByTestId('bench-next').first().click();
  }
  await expect(open).toHaveAttribute('data-card', slugs[0]);
});
// #endregion every-card

test('j walks the rail forward and k walks it back, and neither is heard in a field (the workbench)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=timing');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
  await page.keyboard.press('j');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'backends');
  await page.keyboard.press('k');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
  // Typing in the rail's search is typing, not walking.
  await page.getByTestId('bench-find').fill('jk');
  await page.getByTestId('bench-find').press('j');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
});

test('a pin keeps a second card beside the open one, by address, and unpinning drops it (the workbench)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=timing&pin=errors');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'timing');
  await expect(page.getByTestId('bench-pinned')).toHaveAttribute('data-card', 'errors');
  await expect(page.getByTestId('timing-card')).toBeVisible();
  await expect(page.getByTestId('errors-card')).toBeVisible();
  // The pin stays while the rail opens another card beside it.
  await openCard(page, 'health');
  await expect(page.getByTestId('bench-pinned')).toHaveAttribute('data-card', 'errors');
  await expect(page).toHaveURL(/[?&]pin=errors(&|$)/);
  await page.getByTestId('bench-unpin').click();
  await expect(page.getByTestId('bench-pinned')).toHaveCount(0);
  await expect(page).not.toHaveURL(/pin=/);
  // And a card pinned from its own column stays when the next one opens.
  await page.getByTestId('bench-pin').click();
  await openCard(page, 'errors');
  await expect(page.getByTestId('bench-pinned')).toHaveAttribute('data-card', 'health');
});

test('Pin sits in the card header beside Previous and Next, and This hour stands only with the home, timing and traffic cards (the tweaks pass, A7)', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await openTheYard(page, '/?view=admin&card=errors');
  await expect(page.getByTestId('errors-card')).toBeVisible();
  const row = await page.evaluate(() => {
    const top = (id: string) =>
      document.querySelector(`[data-testid="${id}"]`)?.getBoundingClientRect().top ?? -1;
    return { pin: top('bench-pin'), previous: top('bench-previous'), next: top('bench-next') };
  });
  expect(Math.abs(row.pin - row.previous)).toBeLessThanOrEqual(2);
  expect(Math.abs(row.pin - row.next)).toBeLessThanOrEqual(2);
  // The lone Pin row over the card is gone.
  await expect(page.getByTestId('bench-open').getByTestId('bench-pin')).toHaveCount(0);
  await expect(page.getByTestId('bench-hour')).toHaveCount(0);
  for (const card of ['overview', 'timing', 'traffic']) {
    await openCard(page, card);
    await expect(page.getByTestId('bench-hour')).toHaveCount(1);
  }
  await openCard(page, 'sql');
  await expect(page.getByTestId('bench-hour')).toHaveCount(0);
  // A toggle keeps its name; its state is aria-pressed (the self-review of 25 September).
  const pin = page.getByTestId('bench-pin');
  await expect(pin).toHaveAttribute('aria-pressed', 'false');
  await pin.click();
  await expect(pin).toHaveAttribute('aria-pressed', 'true');
  await expect(pin).toHaveText('Pin');
});

// #region stale-chunk
// Steve's iPhone, 25 September: a page left open across the 1.0.3.26 roll asked for the
// old version's card chunks by their hashed names, and every card he opened said
// "Importing a module script failed". A chunk that is not on the server any more loads
// the page again onto the new version, once; a chunk that keeps failing is shown, not
// looped. The deploy is stood in for by refusing the Errors card's chunk.
const errorsChunk = /ErrorsCard[^/]*\.(js|tsx)(\?.*)?$/;

test('a card whose code a deploy replaced loads the page again onto the new version, once', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await openTheYard(page, '/?view=admin&card=health');
  await expect(page.getByTestId('health-card')).toBeVisible();
  let refused = 0;
  await page.route(errorsChunk, async (route) => {
    refused++;
    await route.fulfill({ status: 404, body: 'gone' });
    // Refused once, as a deploy refuses the old name: the reload asks again and is answered.
    await page.unroute(errorsChunk);
  });
  const reloaded = page.waitForEvent('framenavigated');
  await page.getByTestId('bench-link-errors').click();
  await reloaded;
  await expect(page.getByTestId('errors-card')).toBeVisible({ timeout: 30_000 });
  expect(refused).toBe(1);
  await expect(page.getByTestId('render-error')).toHaveCount(0);
});

test('a card whose code keeps failing is shown as the error after one reload, never a loop', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1280, height: 900 });
  await openTheYard(page, '/?view=admin&card=health');
  await expect(page.getByTestId('health-card')).toBeVisible();
  let refused = 0;
  await page.route(errorsChunk, async (route) => {
    refused++;
    await route.fulfill({ status: 404, body: 'gone' });
  });
  let loads = 0;
  page.on('load', () => loads++);
  await page.getByTestId('bench-link-errors').click();
  await expect(page.getByTestId('render-error')).toBeVisible({ timeout: 30_000 });
  expect(loads).toBe(1);
  expect(refused).toBeGreaterThanOrEqual(2);
});
// #endregion stale-chunk

// The self-review of 25 September: at 1024 the site's rail and the Admin rail left a card
// 460 px wide and three of its tables scrolled sideways. Under 1280 the Admin rail is the
// drawer behind Cards, and the card has the width its tables need.
test('under 1280 the Admin rail is the drawer behind Cards, and the open card is wide enough for its tables', async ({
  page,
}) => {
  await page.setViewportSize({ width: 1024, height: 900 });
  await openTheYard(page, '/?view=admin&card=errors');
  await expect(page.getByTestId('errors-card')).toBeVisible();
  await expect(page.getByTestId('bench-rail')).toHaveCount(0);
  await expect(page.getByTestId('bench-cards')).toBeVisible();
  const width = await page
    .getByTestId('bench-open')
    .evaluate((node) => node.getBoundingClientRect().width);
  expect(width).toBeGreaterThan(600);
  await page.setViewportSize({ width: 1280, height: 900 });
  await expect(page.getByTestId('bench-rail')).toBeVisible();
  await expect(page.getByTestId('bench-cards')).toHaveCount(0);
});

test('the tab reads what the strip and the open card need, and a card is fetched when it is opened (the workbench)', async ({
  page,
}) => {
  const asked: string[] = [];
  page.on('request', (request) => asked.push(new URL(request.url()).pathname));
  await openTheYard(page, '/?view=admin&card=health');
  await expect(page.getByTestId('health-card')).toBeVisible();
  // The tab's first paint has made its reads: the health card's own read has gone out and the list
  // this test reads has stopped growing. That is the fact the test needs; half a second with no
  // connection open was a guess at it, and Playwright's own documentation discourages it.
  await expect.poll(() => asked, { timeout: 30_000 }).toContain('/api/health');
  await expect
    .poll(
      () => {
        const seen = asked.length;
        return new Promise<boolean>((settled) =>
          setTimeout(() => settled(asked.length === seen), 600)
        );
      },
      { timeout: 30_000 }
    )
    .toBe(true);
  // Before the workbench every card read on the tab's first paint, which is how
  // the tab's own reads became most of the slow requests on the site. Azure's view of
  // the container is read on the first paint for the rail's status dot, as every card
  // under Cloud infrastructure is (ADR: One frame for every resource), and its answer
  // is kept a minute, so it is not in this list.
  for (const unread of [
    '/api/admin/sql',
    '/api/admin/logs',
    '/api/admin/store',
    '/api/admin/experiment',
    '/api/admin/proof',
    '/api/admin/telemetry',
  ]) {
    expect(asked, `${unread} read with only health open`).not.toContain(unread);
  }
  expect(asked.filter((path) => path.includes('SqlCard'))).toEqual([]);
  await openCard(page, 'sql');
  await expect(page.getByTestId('sql-card')).toBeVisible();
  // The card is drawn a moment before its read goes out (a precheck read the list in between).
  await expect.poll(() => asked).toContain('/api/admin/sql');
  expect(asked.filter((path) => path.includes('SqlCard')).length).toBeGreaterThan(0);
});
// #endregion workbench

test('the SQL section shows statements and never a parameter value', async ({ page, request }) => {
  // Register through the API so the browser is not the thing under test here.
  // A registration is the request whose parameters carry an email address, and
  // it is the reason this section shows names and types and nothing else.
  const email = `sql-canary-${Date.now()}@example.com`;
  const registered = await request.post('http://localhost:5210/api/auth/register', {
    data: { email, password: 'correct horse battery' },
  });
  expect(registered.status(), await registered.text()).toBe(200);

  // Which store this API is on decides which card the page shows, and the
  // test holds the same rule against both (ADR: What the store is actually doing).
  const store = (await (await request.get('http://localhost:5210/api/admin/store')).json()) as {
    store: string;
  };
  const cosmos = store.store === 'Azure Cosmos DB';

  await openTheYard(page, `/?view=admin&card=${cosmos ? 'store' : 'sql'}`);
  const card = page.getByTestId(cosmos ? 'store-card' : 'sql-card');
  await expect(card).toBeVisible();
  // A statement, with the request that caused it and a parameter described;
  // on the document store, an operation on the users container, pinned to a
  // partition that is described and never named.
  await expect(card).toContainText(cosmos ? 'users' : 'AspNetUsers');
  await expect(card).toContainText('POST /api/auth/register');
  await expect(card).toContainText(cosmos ? /pinned to the (account|address)/ : /@\w+ \w+/);
  // The address itself is nowhere on the page.
  await expect(page.locator('body')).not.toContainText(email);
  await expect(page.locator('body')).not.toContainText('sql-canary');
});

// #region backends-card
test('the comparison card stands when there is no peer to compare with (ADR: Backends, side by side)', async ({
  page,
  request,
}) => {
  // A local run has no peer configured, which is the first of the four ways the
  // peer column can be empty, and the card has to read as a card rather than
  // as an error: this container's column filled in, the other's saying why not,
  // and every other card on the page untouched. A run with both stores in the
  // one process compares those two instead, and says so (ADR: One container,
  // both stores).
  const stores = (await (await request.get('http://localhost:5210/api/stores')).json()) as {
    stores: { name: string }[];
  };
  await openTheYard(page, '/?view=admin&card=backends&pin=health');
  const card = page.getByTestId('backends-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('Backends, side by side');
  if (stores.stores.length > 1) {
    await expect(card).toContainText('Both stores run in this container');
    for (const store of stores.stores) {
      await expect(card.getByRole('columnheader', { name: new RegExp(store.name) })).toBeVisible();
    }
  } else {
    await expect(card).toContainText('No peer is configured on this container');
    await expect(card).toContainText(/This site \((SQLite|Azure SQL Database|Azure Cosmos DB)\)/);
  }
  // The label and the number are neighbouring cells, and a cell boundary is
  // no whitespace at all in the text Playwright reads, so \s* rather than \s+.
  // A duration is grouped by thousands and written in seconds from ten
  // seconds up (src/lib/duration.ts), so the reading is "1,183 ms" or "68.5 s".
  await expect(card).toContainText(/Cold start, process start to ready\s*(under 1 ms|[\d,.]+ m?s)/);
  await expect(card).toContainText(/Catalogue load\s*(under 1 ms|[\d,.]+ m?s)/);
  await expect(card).toContainText('Bid write');
  await expect(card).toContainText('Sign in');
  // And the card pinned beside it is untouched by the empty peer column.
  await expect(page.getByTestId('bench-pinned').getByTestId('health-card')).toContainText(
    'healthy'
  );
});
// #endregion backends-card

// #region telemetry-proof-words
// A local run has no Application Insights, so the card's figures are held here
// in the live shape: whose requests they count, an average labelled as one, and
// a long duration written in seconds rather than as six raw digits.
test('the telemetry card names the site it counts, labels the average, and writes long times in seconds', async ({
  page,
}) => {
  await page.route('**/api/admin/telemetry', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        configured: true,
        available: true,
        window: 'the last hour',
        site: 'theyard-cosmos',
        scope: 'Counts theyard-cosmos only. The other site is left out.',
        summary: { total: 2106, failed: 0, p50_ms: 12.5, p95_ms: 194912 },
        slowest: [{ name: 'GET /api/admin/costs', calls: 3, avg_ms: 68479.1 }],
        exceptions: [],
        browser: { count: 0, last_at: '' },
        newest_request_at: '2026-10-02T13:00:00Z',
      }),
    })
  );
  await openTheYard(page, '/?view=admin&card=telemetry');
  const card = page.getByTestId('telemetry-card');
  await expect(card.getByTestId('telemetry-scope')).toContainText('Counts theyard-cosmos only');
  await expect(card).toContainText('p95 194.9 s');
  await expect(card).toContainText('Slowest routes, by average time');
  await expect(card.getByTestId('telemetry-route')).toContainText('avg 68.5 s');
});

// The proof's differences are signed, so the header says which store was taken from which.
test('the proof card says which way round its differences are taken', async ({ page }) => {
  const cell = (store: string, p50: number) => ({
    store,
    samples: 4,
    p50_ms: p50,
    p95_ms: p50 + 6,
    operations_per_request: 1,
    request_units_per_request: null,
    failures: 0,
  });
  await page.route('**/api/admin/proof', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        status: 'done',
        result: {
          status: 'done',
          reason: null,
          started_at: '2026-10-02T13:00:00Z',
          finished_at: '2026-10-02T13:00:30Z',
          rounds: 4,
          stores: [
            { key: 'sql', name: 'Azure SQL Database', hop_ms: 3 },
            { key: 'cosmos', name: 'Azure Cosmos DB', hop_ms: 2 },
          ],
          rows: [
            {
              path: 'listing',
              label: 'Listing',
              cells: [cell('Azure SQL Database', 40), cell('Azure Cosmos DB', 35)],
              median_difference_ms: -5,
              difference_without_hops_ms: -4,
              verdict: 'the same',
            },
          ],
          sentence: 'Both stores answer in the same time.',
          difference_order: 'Azure Cosmos DB minus Azure SQL Database',
        },
      }),
    })
  );
  await openTheYard(page, '/?view=admin&card=proof');
  const card = page.getByTestId('proof-card');
  await expect(
    card.getByRole('columnheader', {
      name: 'Difference, Azure Cosmos DB minus Azure SQL Database',
      exact: true,
    })
  ).toHaveCount(1);
  await expect(card).toContainText('-5 ms');
});
// #endregion telemetry-proof-words

// #region experiment-card
test('the partition key card explains itself when there is no catalogue to query (ADR: The partition key)', async ({
  page,
  request,
}) => {
  const store = (await (await request.get('http://localhost:5210/api/admin/store')).json()) as {
    store: string;
  };
  await openTheYard(page, '/?view=admin&card=experiment');
  const card = page.getByTestId('experiment-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('The partition key, live');
  if (store.store === 'Azure Cosmos DB') {
    // Against the test containers the catalogue is either seeded or not; both
    // are sentences on the card rather than an empty box.
    await expect(card).toContainText(/(Not available here|documents on \d+ physical partition)/);
  } else {
    await expect(card.getByTestId('experiment-note')).toContainText('not on Azure Cosmos DB');
  }
});
// #endregion experiment-card

// #region proof-card
test('the proof card offers a run and says what it needs (ADR: Same performance, proven)', async ({
  page,
  request,
}) => {
  // A two-store run takes the proof about a minute; the default budget is one.
  test.setTimeout(180_000);
  const stores = (await (await request.get('http://localhost:5210/api/stores')).json()) as {
    stores: { name: string }[];
  };
  await openTheYard(page, '/?view=admin&card=proof');
  const card = page.getByTestId('proof-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('Same performance, proven');
  // Signed out, the button says what it needs and takes the visitor to the
  // account view: starting a run is a write (ADR: The one write a stranger
  // can make, addendum), and a disabled button that reads like a call to
  // action is a broken button to the person tapping it.
  const run = card.getByTestId('proof-run');
  await expect(run).toBeEnabled();
  await expect(run).toHaveText('Sign in to run the proof');
  await run.click();
  await expect(page).toHaveURL(/view=account/);
  await signIn(page);
  await openTheYard(page, '/?view=admin&card=proof');
  await expect(run).toHaveText(/Run the proof|Run it again/);
  await run.click();
  // On one store the run fails at once with its reason; on two it runs for a
  // while and lands a sentence. Either is a sentence on the card, never a hang.
  if (stores.stores.length < 2) {
    await expect(card.getByTestId('proof-note')).toContainText('one store', { timeout: 30_000 });
  } else {
    // The start is asserted on its own, so a POST that did not land fails
    // here in seconds with the button's own words, not two minutes later as
    // a sentence that never came (the 1.0.0.109 gate, take one).
    await expect(run).toHaveText('Running…', { timeout: 15_000 });
    await expect(card.getByTestId('proof-sentence')).toBeVisible({ timeout: 120_000 });
    await expect(card).toContainText('Bid write');
  }
});
// #endregion proof-card

// #region activity-card
/**
 * Site activity (ADR: Site activity, and the line an address does not cross).
 * The graph draws, one line per store the container runs; the totals read as
 * a sentence; and the rule the feature is built on is asserted on the wire:
 * neither response carries an at sign, so no email address can be in it,
 * whatever a visitor put in a URL.
 */
test('the activity graph draws at the top of the tab and its response names nobody', async ({
  page,
  request,
}) => {
  // A few requests with an address in the path and a query string, so there
  // is something in the window and the thing that must not appear was offered.
  await request.get('http://localhost:5210/api/vehicles?limit=1&who=someone@example.com');
  await request.get('http://localhost:5210/api/vehicles/someone@example.com');
  const stores = (await (await request.get('http://localhost:5210/api/stores')).json()) as {
    stores: { key: string }[];
  };
  await openTheYard(page, '/?view=admin&card=activity');
  const card = page.getByTestId('activity-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('Site activity');
  await expect(card.getByTestId('activity-graph')).toBeVisible();
  // By kind is the default (1.0.3.12): the people band alone under Visitors
  // only; the store lines are the other view.
  await expect(card.getByTestId('activity-view-kind')).toHaveAttribute('aria-pressed', 'true');
  await expect(card.getByTestId('activity-band-people')).toHaveCount(1);
  await expect(card.getByTestId('activity-band-scanners')).toHaveCount(0);
  await expect(card.getByTestId('activity-legend')).toHaveCount(0);
  await card.getByTestId('activity-view-store').click();
  for (const store of stores.stores) {
    await expect(card.getByTestId(`activity-line-${store.key}`)).toHaveCount(1);
  }
  await card.getByTestId('activity-view-kind').click();
  await expect(card.getByTestId('activity-totals')).toContainText(/\d+ requests in the window/);
  // Visitors only is the default (1.0.3.11), and says what it left out; All
  // traffic counts the three kinds together, and the toggle fetches nothing.
  await expect(card.getByTestId('activity-who-people')).toHaveAttribute('aria-pressed', 'true');
  await expect(card.getByTestId('activity-left-out')).toContainText("the site's own reads");
  await card.getByTestId('activity-who-all').click();
  await expect(card.getByTestId('activity-who-all')).toHaveAttribute('aria-pressed', 'true');
  // Counts past a thousand carry a comma ("1,048 scanners"), so the digits allow one.
  await expect(card.getByTestId('activity-totals')).toContainText(
    /[\d,]+ people, [\d,]+ scanners and crawlers/
  );
  await expect(card.getByTestId('activity-left-out')).toHaveCount(0);
  // What people asked for is named by page; the collector is one line with its numbers behind Details.
  await expect(card.getByTestId('activity-asked-for')).toContainText('What people asked for');
  await expect(card.getByTestId('activity-collector')).toContainText(
    /Collector (fine|: [\d,]+ batch(es)? failed|: [\d,]+ hits? dropped)/
  );
  // Behind Details: the drop count and the one keeper, not "one batch per store";
  // the keeper's retention on the card while the store is up (25 September).
  await expect(card.getByTestId('activity-collector-details')).toContainText(
    /[\d,]+ dropped by a full queue/
  );
  await expect(card.getByTestId('activity-collector-details')).toContainText(
    'as one batch to the keeper'
  );
  await expect(card.getByTestId('activity-collector-details')).not.toContainText('per store');
  await expect(card.getByTestId('activity-retention')).toContainText(/^Rows kept in /);
  // All traffic stacks the three kinds, bottom to top, with a legend naming them.
  for (const kind of ['people', 'scanners', 'self']) {
    await expect(card.getByTestId(`activity-band-${kind}`)).toHaveCount(1);
  }
  await expect(card.getByTestId('activity-legend')).toContainText('Scanners and crawlers');
  await expect(card.getByTestId('activity-days-table')).toHaveCount(1);
  // The axis is named, and a pointer over the chart reads the day out (1.0.3.14).
  await expect(card.getByTestId('activity-axis-name')).toContainText('Visitor-days per day');
  // No day label runs into the next, and a part-day says so above the drawing
  // rather than on the axis, where at a week it ran into the day before (1.0.3.15).
  const axis = await card.getByTestId('activity-x-label').evaluateAll((labels) => {
    const boxes = labels.map((label) => label.getBoundingClientRect());
    return {
      count: boxes.length,
      overlaps: boxes.filter(
        (box, index) => index > 0 && box.left < (boxes[index - 1]?.right ?? -Infinity)
      ).length,
    };
  });
  expect(axis.count).toBeGreaterThan(1);
  expect(axis.overlaps).toBe(0);
  await expect(card.getByTestId('activity-today-note')).toContainText(/today \(UTC\), \d+ h in/);
  await card.getByTestId('activity-graph').hover();
  await expect(card.getByTestId('activity-crosshair')).toHaveCount(1);
  await expect(card.getByTestId('activity-tooltip')).toContainText('People');
  // Where they came from (1.0.3.17): the tile is there whether or not anything has been counted yet.
  await expect(card.getByTestId('activity-sources')).toContainText('Where they came from');
  // The path to the resume: four steps, in the order they are walked.
  for (const step of ['site', 'inventory', 'author', 'resume']) {
    await expect(card.getByTestId(`activity-path-${step}`)).toHaveCount(1);
  }
  await expect(card.getByTestId('activity-graph')).toHaveAttribute('aria-label', /all traffic/);
  await card.getByTestId('activity-who-people').click();
  // A week is the default; a month is a change, and the graph redraws for it.
  await expect(card.getByTestId('activity-window-7d')).toHaveAttribute('aria-pressed', 'true');
  await card.getByTestId('activity-window-30d').click();
  await expect(card.getByTestId('activity-window-30d')).toHaveAttribute('aria-pressed', 'true');
  await expect(card.getByTestId('activity-graph')).toHaveAttribute('aria-label', /30d window/);
  // And a click on the window already showing changes nothing and blanks nothing.
  await card.getByTestId('activity-window-30d').click();
  await expect(card.getByTestId('activity-graph')).toBeVisible();

  // The wire, for both windows the page just asked for.
  for (const window of ['24h', '7d', '30d']) {
    const response = await request.get(`http://localhost:5210/api/admin/activity?window=${window}`);
    expect(response.ok()).toBe(true);
    const body = await response.text();
    expect(body).not.toContain('@');
    expect(body).toContain('"series"');
  }
  const refused = await request.get('http://localhost:5210/api/admin/activity?window=1y');
  expect(refused.status()).toBe(400);
});

test('the visitor table exists only behind the key, and its response names nobody', async ({
  page,
  request,
}) => {
  await request.get('http://localhost:5210/api/vehicles?limit=1');
  // Without the key, or with a wrong one, the endpoint does not exist.
  expect((await request.get('http://localhost:5210/api/admin/activity/visitors')).status()).toBe(
    404
  );
  expect(
    (
      await request.get('http://localhost:5210/api/admin/activity/visitors', {
        headers: { 'X-Admin-Key': 'not-the-key' },
      })
    ).status()
  ).toBe(404);
  // With it, the rows: a token, a network to three octets and an x, a store,
  // and never an at sign. The key is the one playwright.config.ts hands the
  // API for this run and nothing else. The collector writes every five
  // seconds, so the first row is waited for rather than assumed.
  const visitorsUrl = 'http://localhost:5210/api/admin/activity/visitors?window=24h';
  const headers = { 'X-Admin-Key': 'e2e-admin-key' };
  await expect
    .poll(
      async () => {
        const r = await request.get(visitorsUrl, { headers });
        return r.ok() ? ((await r.json()) as { count: number }).count : -1;
      },
      { timeout: 20_000 }
    )
    .toBeGreaterThan(0);
  const admitted = await request.get(visitorsUrl, { headers });
  expect(admitted.ok()).toBe(true);
  const body = await admitted.text();
  expect(body).not.toContain('@');
  const rows = JSON.parse(body) as {
    visitors: { visitor: string; network: string; store: string }[];
  };
  expect(rows.visitors.length).toBeGreaterThan(0);
  for (const row of rows.visitors) {
    expect(row.visitor).toMatch(/^[0-9a-f]{32}$/);
    expect(row.network).toMatch(/x$/);
    expect(row.network).not.toMatch(/^\d+\.\d+\.\d+\.\d+$/);
  }

  // On the page: no table without the key in the address bar, a table with it.
  await openTheYard(page, '/?view=admin&card=activity');
  await expect(page.getByTestId('activity-visitors')).toHaveCount(0);
  await openTheYard(page, '/?view=admin&card=activity&key=e2e-admin-key');
  const table = page.getByTestId('activity-visitors');
  await expect(table).toBeVisible();
  await expect(table.getByRole('columnheader', { name: 'Requests' })).toBeVisible();
  // Grouped by day: at least today's heading row sits above its visitors.
  expect(await table.getByTestId('activity-day').count()).toBeGreaterThanOrEqual(1);
  await table.getByRole('button', { name: 'Requests' }).click();
  await expect(table.locator('tbody tr').first()).toBeVisible();
});
// #endregion activity-card

// #region kept-logs-card
test('the kept log is a 404 without the key, carries no at sign with it, and the page shows it grouped by day', async ({
  page,
  request,
}) => {
  // A request with an address in its path, so the rule has something to hold.
  await request.get('http://localhost:5210/api/vehicles/someone@example.com');
  expect((await request.get('http://localhost:5210/api/admin/logs/kept')).status()).toBe(404);
  expect(
    (
      await request.get('http://localhost:5210/api/admin/logs/kept', {
        headers: { 'X-Admin-Key': 'not-the-key' },
      })
    ).status()
  ).toBe(404);

  const headers = { 'X-Admin-Key': 'e2e-admin-key' };
  const url = 'http://localhost:5210/api/admin/logs/kept?window=24h&kind=request&path=someone';
  const first = await request.get(url, { headers });
  expect(first.ok()).toBe(true);
  const kept = (
    (await first.json()) as { kept: { available: boolean }; counts: { kind: string }[] }
  ).kept.available;
  // The collector writes once a minute on the live site and every two
  // seconds here (playwright.config.ts hands the API Logs__DrainSeconds), so
  // the first line is waited for rather than assumed. The SQLite run keeps
  // nothing and asserts the honest empty answer instead.
  if (kept) {
    await expect
      .poll(
        async () => {
          const r = await request.get(url, { headers });
          return r.ok() ? ((await r.json()) as { count: number }).count : -1;
        },
        { timeout: 20_000 }
      )
      .toBeGreaterThan(0);
  }
  const admitted = await request.get(url, { headers });
  const body = await admitted.text();
  expect(body).not.toContain('@');
  const parsed = JSON.parse(body) as {
    counts: { kind: string; count: number }[];
    events: { kind: string; path: string; network: string }[];
  };
  expect(parsed.counts.map((c) => c.kind)).toEqual(['request', 'error', 'app']);
  if (kept) {
    expect(parsed.events.some((e) => e.path.includes('someone%40example.com'))).toBe(true);
    for (const e of parsed.events) expect(e.network).toMatch(/x$/);
  } else {
    expect(parsed.events).toEqual([]);
  }

  // On the page: a keyless note without the key, the card with it, narrowed
  // to requests whose path contains the marker.
  await openTheYard(page, '/?view=admin&card=kept');
  await expect(page.getByTestId('kept-logs-keyless')).toBeVisible();
  await expect(page.getByTestId('kept-logs')).toHaveCount(0);
  await openTheYard(page, '/?view=admin&card=kept&key=e2e-admin-key');
  const card = page.getByTestId('kept-logs-card');
  await expect(card.getByTestId('kept-logs-summary')).toBeVisible();
  await card.getByTestId('kept-logs-kind').selectOption('request');
  await card.getByTestId('kept-logs-path').fill('someone');
  await card.getByTestId('kept-logs-apply').click();
  const table = card.getByTestId('kept-logs');
  await expect(table).toBeVisible();
  if (kept) {
    expect(await table.getByTestId('kept-logs-day').count()).toBeGreaterThanOrEqual(1);
    await expect(table.locator('tbody')).toContainText('someone%40example.com');
  }
  await expect(card).not.toContainText('@');
});
// #endregion kept-logs-card

// #region remembered-key
test('the browser remembers the key after one keyed visit, and forgets it on request', async ({
  page,
}) => {
  // Once with the key in the address bar, then plain: the operator's cards
  // still show, because the browser kept the key (the operator reads the
  // site from a phone, and the file the key lives in is on one machine).
  // Three cards take part, so the activity card is pinned beside the one open.
  await openTheYard(page, '/?view=admin&card=activity&key=e2e-admin-key');
  await expect(page.getByTestId('activity-visitors')).toBeVisible();
  await openTheYard(page, '/?view=admin&card=kept&pin=activity');
  await expect(page.getByTestId('activity-visitors')).toBeVisible();
  await expect(page.getByTestId('kept-logs-keyless')).toHaveCount(0);

  // Forgetting takes effect at once and survives a reload.
  await openCard(page, 'operator');
  await page.getByTestId('admin-forget-key').click();
  await expect(page.getByTestId('activity-visitors')).toHaveCount(0);
  await openCard(page, 'kept');
  await expect(page.getByTestId('kept-logs-keyless')).toBeVisible();
  await openTheYard(page, '/?view=admin&card=kept&pin=activity');
  await expect(page.getByTestId('activity-visitors')).toHaveCount(0);
  await expect(page.getByTestId('kept-logs-keyless')).toBeVisible();

  // And the key can be typed into the page, with no link carrying it: the
  // cards open at once and the key is remembered for the next plain visit.
  await openCard(page, 'operator');
  await page.getByTestId('admin-key-entry').fill('e2e-admin-key');
  await page.getByTestId('admin-key-submit').click();
  await expect(page.getByTestId('activity-visitors')).toBeVisible();
  await openCard(page, 'kept');
  await expect(page.getByTestId('kept-logs')).toBeVisible();
  await openTheYard(page, '/?view=admin&card=activity');
  await expect(page.getByTestId('activity-visitors')).toBeVisible();
});
// #endregion remembered-key

// #region password-reset
test('a reset link minted behind the key sets a new password and signs the visitor in', async ({
  page,
  request,
}) => {
  const email = `reset-${Date.now()}-${Math.floor(Math.random() * 1_000_000)}@example.com`;
  const registered = await request.post('http://localhost:5210/api/auth/register', {
    data: { email, password: 'first password' },
  });
  expect(registered.ok()).toBe(true);

  // Without the key the endpoint does not exist; with it, a link for this site.
  expect(
    (
      await request.post('http://localhost:5210/api/admin/reset-links', { data: { email } })
    ).status()
  ).toBe(404);
  const minted = await request.post('http://localhost:5210/api/admin/reset-links', {
    data: { email },
    headers: { 'X-Admin-Key': 'e2e-admin-key' },
  });
  expect(minted.ok()).toBe(true);
  const { url } = (await minted.json()) as { url: string };
  const link = new URL(url);

  // The link opens the account view on the form; a new password signs the visitor in.
  await openTheYard(page, `/?view=account&reset=${link.searchParams.get('reset')}`);
  await expect(page.getByRole('heading', { name: 'Choose a new password' })).toBeVisible();
  await page.getByTestId('reset-password').fill('second password');
  // Wait on the reset response, as account.spec.ts waits on register and
  // login: setting the password costs a hash, and on a loaded machine the
  // round trip has overrun the default five seconds (1.0.0.127, take three).
  const reset = page.waitForResponse(
    (response) =>
      response.url().includes('/api/auth/reset') && response.request().method() === 'POST'
  );
  await page.getByTestId('reset-submit').click();
  const answered = await reset;
  expect(answered.status(), await answered.text()).toBe(200);
  await expect(page.getByRole('heading', { name: email })).toBeVisible();

  // And the new password is the password now.
  const again = await request.post('http://localhost:5210/api/auth/login', {
    data: { email, password: 'second password' },
  });
  expect(again.ok()).toBe(true);
  const old = await request.post('http://localhost:5210/api/auth/login', {
    data: { email, password: 'first password' },
  });
  expect(old.status()).toBe(401);
});
// #endregion password-reset

test('the Admin tab opens on tiles that answer four questions and go to the cards behind them, on the workbench', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin');
  const strip = page.getByTestId('stat-strip');
  // Each tile is a link to the card that answers it.
  // One link per tile, counted from the list the strip is built from, so a tile added there is
  // counted here in the same change.
  await expect(strip.getByRole('link')).toHaveCount(TILE_KEYS.length);
  // A tile is made of what a card has read, so it waits as long as the card does and then says the same thing.
  await expect(strip.getByTestId('tile-health')).toHaveAttribute('data-tone', 'good', {
    timeout: 45_000,
  });
  await expect(strip.getByTestId('tile-health')).toContainText(/\d+ of \d+ checks pass/);
  // The version is the build's own, "dev" on a developer's machine, and the line under it is how long it has been up.
  await expect(strip.getByTestId('tile-version')).toContainText(/, up \d+[dhm]/);
  await expect(strip.getByTestId('tile-memory')).toContainText(/[\d,]+ of [\d,]+ MB/, {
    timeout: 60_000,
  });
  // A ring cut short is the line itself, the requests after it (ADR-102, the addendum on a ring cut short).
  await expect(strip.getByTestId('tile-speed')).toContainText(
    /requests in the last (hour|minute|\d+ minutes)|last (minute|\d+ minutes), all the request ring holds: .*requests/
  );
  // The tone is a word as well as a colour.
  await expect(strip.getByTestId('tile-health')).toContainText('fine');
  // The questions are the rail's headings, in the order somebody asks them, and every card is under one.
  for (const question of ['Is it up?', 'Is it fast?', 'Is it costing anything?', 'What broke?']) {
    await expect(page.getByRole('heading', { level: 2, name: question })).toBeVisible();
  }
  await expect(page.getByTestId('question-up').getByTestId('bench-link-health')).toBeVisible();
  await expect(page.getByTestId('question-fast').getByTestId('bench-link-traffic')).toBeVisible();
  await expect(page.getByTestId('question-cloud').getByTestId('bench-link-machines')).toBeVisible();
  await expect(page.getByTestId('question-broke').getByTestId('bench-link-errors')).toBeVisible();
  // What broke? opens on the incidents, each linked to its root cause analysis (1.0.4.80).
  await page.getByTestId('question-broke').getByTestId('bench-link-incidents').click();
  await expect(page.getByTestId('incidents-card').getByTestId('incident-INC-001')).toHaveAttribute(
    'href',
    '/?doc=inc-001-the-share-that-billed-for-looking'
  );
  // The Foreman's page sits under it, its first section a sentence with the window (1.0.4.82).
  await page.getByTestId('question-broke').getByTestId('bench-link-foreman').click();
  await expect(page.getByTestId('foreman-what')).toContainText('In the 24 hours to');
  // A tile goes to its card.
  await strip.getByTestId('tile-errors').click();
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'errors');
  await expect(page.getByTestId('errors-card')).toBeVisible();
  // What a card is and how to read it is one tap away and out of the way until then.
  await openCard(page, 'machines');
  const about = page.getByTestId('machines-card').locator('details').first();
  await expect(about).not.toHaveAttribute('open', '');
  await about.locator('summary').click();
  await expect(about).toContainText('The three machines under this site');
});

test('a public list reads a month back from the store, or says that nothing is kept here', async ({
  page,
  request,
}) => {
  // Something to keep: a registration, which is a statement on one store and an operation on the other.
  const email = `kept-canary-${Date.now()}@example.com`;
  const registered = await request.post('http://localhost:5210/api/auth/register', {
    data: { email, password: 'correct horse battery' },
  });
  expect(registered.status(), await registered.text()).toBe(200);
  const store = (await (await request.get('http://localhost:5210/api/admin/store')).json()) as {
    store: string;
  };
  const card = store.store === 'Azure Cosmos DB' ? 'store' : 'sql';
  const url = `http://localhost:5210/api/admin/kept?card=${card}&window=30d`;
  const first = (await (await request.get(url)).json()) as { kept: { available: boolean } };
  // The collector writes every two seconds here, so the entry is waited for
  // and not assumed. The SQLite run keeps nothing and the card says so.
  if (first.kept.available) {
    await expect
      .poll(
        async () =>
          JSON.stringify(
            ((await (await request.get(url)).json()) as { entries: unknown[] }).entries
          ),
        { timeout: 30_000 }
      )
      .toContain('POST /api/auth/register');
  }
  // No window and no card but the ones it names.
  expect(
    (await request.get('http://localhost:5210/api/admin/kept?card=secrets&window=30d')).status()
  ).toBe(400);

  await openTheYard(page, `/?view=admin&card=${card}`);
  const shown = page.getByTestId(`${card}-card`);
  const line = shown.getByTestId(`kept-line-${card}`);
  await expect(line).toContainText('a roll empties');
  await shown.getByTestId(`kept-window-${card}-30d`).click();
  await expect(shown.getByTestId(`kept-window-${card}-30d`)).toHaveAttribute(
    'aria-pressed',
    'true'
  );
  if (first.kept.available) {
    await expect(line).toContainText(
      /The last 30 days, kept in Azure Cosmos DB for 35 days: (all|the newest) \d+/,
      { timeout: 30_000 }
    );
    await expect(shown).toContainText('POST /api/auth/register');
  } else {
    await expect(line).toContainText('Not kept here: no document store is configured');
  }
  // What is kept is what the ring serves: the address is nowhere in it.
  await expect(page.locator('body')).not.toContainText('kept-canary');
  await shown.getByTestId(`kept-window-${card}-now`).click();
  await expect(line).toContainText('a roll empties');
});

test('one window for every chart: the buttons over the tiles, on the traffic card and on the machines card are the same buttons', async ({
  page,
  request,
}) => {
  const wire = (await (
    await request.get('http://localhost:5210/api/admin/machines?window=30d')
  ).json()) as { history: { available: boolean } };
  await openTheYard(page, '/?view=admin&card=machines&pin=traffic');
  await expect(
    page.getByTestId('machines-card').getByTestId('machines-container-line')
  ).toBeVisible({
    timeout: 60_000,
  });
  await expect(page.getByTestId('strip-caption')).toHaveText(
    'The line under a tile is the last hour.'
  );
  // Every row of buttons offers the hour and the three windows, and a month is one of them.
  for (const row of ['strip-window', 'machines-window', 'machines-card-window']) {
    for (const option of ['1h', '24h', '7d', '30d']) {
      await expect(page.getByTestId(`${row}-${option}`)).toHaveCount(1);
    }
  }
  // Chosen on the machines card, pressed everywhere.
  await page.getByTestId('machines-card-window-30d').click();
  for (const row of ['strip-window', 'machines-window', 'machines-card-window']) {
    await expect(page.getByTestId(`${row}-30d`)).toHaveAttribute('aria-pressed', 'true');
  }
  // The tiles do not go back to waiting because a chart was asked for a month.
  await expect(page.getByTestId('tile-memory')).not.toHaveAttribute('data-tone', 'waiting');
  await expect(page.getByTestId('strip-caption')).toContainText(
    wire.history.available
      ? 'The line under a tile is the last 30 days'
      : 'The last 30 days is not kept here',
    { timeout: 30_000 }
  );
  await expect(page.getByTestId('traffic-card')).toContainText(
    wire.history.available ? 'in the last 30 days' : 'Last 30 days is not kept here',
    { timeout: 30_000 }
  );
  // And back, from over the tiles.
  await page.getByTestId('strip-window-1h').click();
  await expect(page.getByTestId('machines-card-window-1h')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByTestId('strip-caption')).toHaveText(
    'The line under a tile is the last hour.'
  );
});

test('the tests card shows every suite and every test the gate ran, failures first (ADR: The five-minute gate)', async ({
  page,
}) => {
  // The gate writes the real file after the suites pass, so this run cannot read its own; the
  // card is held to a fixed file in the gate's shape, one failure in it so the order shows.
  await page.route('**/api/admin/tests', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        version: '1.0.0.999',
        ranAt: '2026-09-21T17:40:00Z',
        gateSeconds: 400,
        checks: [{ name: 'Prettier', passed: true, seconds: 9 }],
        suites: [
          {
            id: 'xunit-sqlite',
            name: 'xUnit on SQLite',
            seconds: 12,
            passed: 2,
            failed: 1,
            skipped: 0,
            tests: [
              ['AuthTests', 'Sign in', 'p', 40],
              ['BidRulesTests', 'A bid under the reserve', 'p', 900],
              ['AuthTests', 'Lockout', 'f', 5],
            ],
          },
          {
            id: 'vitest',
            name: 'Vitest',
            seconds: 4,
            passed: 1,
            failed: 0,
            skipped: 0,
            tests: [['format.test.ts', 'a price in dollars', 'p', 3]],
          },
        ],
      }),
    })
  );
  await openTheYard(page, '/?view=admin&card=tests');
  const card = page.getByTestId('tests-card');
  await expect(card.getByTestId('tests-summary')).toContainText(
    '3 of 4 tests passed, 1 failed, for 1.0.0.999'
  );
  await expect(card.getByTestId('tests-checks')).toContainText('Prettier passed in 9 s');
  await expect(card.getByTestId('tests-suite-xunit-sqlite')).toContainText('xUnit on SQLite');
  // The verdict is a mark nobody has to read: a red cross beside the sentence when anything
  // failed, and a mark on every suite that says which one it was.
  await expect(card.locator('[data-verdict]').first()).toHaveAttribute('data-verdict', 'fail');
  await expect(
    card.getByTestId('tests-suite-xunit-sqlite').getByRole('img', { name: 'failed' })
  ).toBeVisible();
  await expect(
    card.getByTestId('tests-suite-vitest').getByRole('img', { name: 'passed' })
  ).toBeVisible();

  // A suite with a failure opens by itself, the failure on top; a green one opens on request.
  const failing = card.getByTestId('tests-list-xunit-sqlite');
  await expect(failing.locator('tbody tr').first()).toContainText('Lockout');
  await expect(failing.locator('tbody tr').first()).toContainText('failed');
  await expect(failing.locator('tbody tr').nth(1)).toContainText('A bid under the reserve');
  const green = card.getByTestId('tests-list-vitest');
  await expect(green.locator('tbody tr')).toHaveCount(0);
  await green.locator('summary').click();
  await expect(green.locator('tbody tr')).toHaveCount(1);

  // The filter narrows every suite by the words in a test's group or name.
  await card.getByTestId('tests-filter').fill('auth sign');
  await expect(failing.locator('tbody tr')).toHaveCount(1);
  await expect(failing.locator('summary')).toContainText('1 of 3 tests');
});

test('the store and the log never scroll sideways on a desk: a table too wide for its card stacks, and a time stays on one line (1.0.3.31)', async ({
  page,
}) => {
  // The gate's own store log is empty on SQLite, which is why the desk coverage never saw
  // the store's nine columns cut at the card's edge on 1.0.3.29; this holds it to rows in
  // the live site's shape (read from theyard.stevenstout.biz, 25 September).
  const operation = (at: string, container: string, kind: string, text: string, ms: number) => ({
    at,
    container,
    kind,
    text,
    parameters: [{ name: '@make', type: 'String', size: 6 }],
    partition: kind === 'query' ? 'cross-partition' : 'n/a',
    physical_partitions: kind === 'query' ? 1 : 0,
    request_charge: 2.89,
    duration_ms: ms,
    outcome: '1 document(s) in 1 page(s)',
    request: null,
    request_id: null,
  });
  await page.route('**/api/admin/store', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        store: 'Azure Cosmos DB',
        operations: [
          operation(
            '2026-09-25T20:54:58.1783069+00:00',
            'vehicles',
            'query',
            'SELECT VALUE COUNT(1) FROM c WHERE c.make = @make',
            3590
          ),
          operation('2026-09-25T20:54:53.6375509+00:00', 'users', 'metadata', 'ReadContainer', 53),
        ],
      }),
    })
  );
  // The log in the shape that pushed it sideways on 5 November, in a twenty-times run where the local log had filled
  // with them: a browser error whose message carries a seventy-character address with nowhere to break, beside a
  // framework category and a statement. Stubbed, so the test holds the hardest line every run rather than whatever
  // the log happens to hold when it runs.
  const at = new Date().toISOString();
  await page.route('**/api/admin/logs', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify([
        {
          at,
          level: 'Error',
          category: 'TheYard.Browser',
          message:
            'TypeError: Failed to fetch dynamically imported module: http://localhost:5173/src/components/admin/ErrorsCard/ErrorsCard.tsx?t=1793892707162',
          exception: null,
        },
        {
          at,
          level: 'Information',
          category: 'Microsoft.EntityFrameworkCore.Database.Command',
          message:
            'Executed DbCommand (0ms) [Parameters=[], CommandType=\'Text\', CommandTimeout=\'30\']\nSELECT "p"."Id", "p"."ReferrerHost" FROM "PostView" AS "p"',
          exception: null,
        },
      ]),
    })
  );
  for (const width of [768, 1024, 1280, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    for (const card of ['store', 'log']) {
      await openTheYard(page, `/?view=admin&card=${card}`);
      // The log's table is folded under its level count since 1.0.3.129; open the fold to measure it.
      if (card === 'log')
        await page.getByTestId('log-more').locator('summary').click({ timeout: 60_000 });
      const table = page.getByTestId('bench-open').locator('table').first();
      await expect(table).toBeVisible({ timeout: 60_000 });
      const read = await table.evaluate((element) => {
        const box = element.parentElement ?? element;
        const time = element.querySelector('tbody td');
        // The line boxes the time's words were laid out in: one, or it broke.
        const range = document.createRange();
        if (time !== null) range.selectNodeContents(time);
        return {
          sideways: box.scrollWidth - box.clientWidth,
          timeLines:
            time === null
              ? 0
              : new Set(Array.from(range.getClientRects()).map((rect) => Math.round(rect.top)))
                  .size,
        };
      });
      expect(read.sideways, `${card} at ${width}`).toBeLessThanOrEqual(1);
      expect(read.timeLines, `${card}'s time at ${width}`).toBeLessThanOrEqual(1);
    }
  }
});

// #region spend-bill
/** The cost card's fixed answer in the endpoint's shape: two reported days, the newest still partial, and one forecast day. */
const spendBill = {
  window: '30d',
  windows: ['24h', '7d', '30d'],
  available: true,
  note: null,
  currency: 'USD',
  read_at_ms: 1_790_000_000_000,
  newest_day: '2026-09-29',
  newest_partial: true,
  month: '2026-09',
  month_to_date: 47.18,
  forecast_month: 49.03,
  month_at_yesterday: 47.95,
  yesterday_day: '2026-09-28',
  yesterday_cost: 0.77,
  spike_days: [
    {
      day: '2026-09-29',
      cost: 9.85,
      partial: true,
      median: 0.77,
      days: 1,
      multiple: 12.8,
      biggest: 'stjobhuntss',
      biggest_cost: 9,
    },
    {
      day: '2026-09-28',
      cost: 0.77,
      partial: false,
      median: null,
      days: 0,
      multiple: null,
      biggest: 'plan-theyard-ss',
      biggest_cost: 0.77,
    },
  ],
  meters: [
    {
      meter: 'File transactions',
      watches: 'the job-hunt share',
      rule: 'alert-jobhunt-share-transactions',
      state: 'exists',
      line: 'Transactions over 20,000 in 1 hour',
    },
    {
      meter: 'Blob egress',
      watches: "the job-hunt account's blobs",
      rule: 'alert-jobhunt-blob-egress',
      state: 'not set',
      line: 'no rule by this name: it waits for its deploy',
    },
  ],
  window_total: 1.62,
  rate_days: 1,
  month_days: 30,
  days: [
    { day: '2026-09-28', cost: 0.77, total: 0.77, partial: false },
    { day: '2026-09-29', cost: 0.85, total: 1.62, partial: true },
  ],
  forecast: [{ day: '2026-09-30', cost: 1.62, total: 3.24, partial: false }],
  resources: [
    {
      name: 'plan-theyard-ss',
      type: 'microsoft.web/serverfarms',
      cost: 0.82,
      monthly: 23.1,
      share: 50.6,
      count: 1,
    },
    {
      name: 'crtheyardss',
      type: 'microsoft.containerregistry/registries',
      cost: 0.33,
      monthly: 9.9,
      share: 20.4,
      count: 1,
    },
    {
      name: 'sqldb-theyard-ss-basic',
      type: 'microsoft.sql/servers/databases',
      cost: 0.32,
      monthly: 9.6,
      share: 19.8,
      count: 1,
    },
    {
      name: 'cosmos-theyard-ss',
      type: 'microsoft.documentdb/databaseaccounts',
      cost: 0.1,
      monthly: 3,
      share: 6.2,
      count: 1,
    },
    { name: 'Others', type: 'others', cost: 0.05, monthly: 1.5, share: 3.1, count: 3 },
  ],
  // The costliest type first, as the server orders them.
  types: [
    {
      type: 'microsoft.web/serverfarms',
      label: 'App Service plans',
      resources: 1,
      cost: 0.82,
      monthly: 23.1,
    },
    {
      type: 'microsoft.web/sites',
      label: 'App Service apps',
      resources: 3,
      cost: 0,
      monthly: 0,
    },
  ],
};
// #endregion spend-bill

// #region spend-card
test('the cost card draws the spend with its forecast, the cost by resource and the resources by type (ADR: What Azure charges)', async ({
  page,
}) => {
  // A local run is not on Azure and reads no bill, so the card is held to a fixed answer in the
  // endpoint's shape: two reported days, the newest still partial, and one forecast day.
  await page.route('**/api/admin/costs?*', (route) =>
    route.fulfill({ contentType: 'application/json', body: JSON.stringify(spendBill) })
  );
  await openTheYard(page, '/?view=admin&card=spend');
  const card = page.getByTestId('spend-card');
  await expect(card).toBeVisible({ timeout: 60_000 });
  await expect(card.getByTestId('spend-headline')).toContainText('September so far: $47.18.');
  await expect(card.getByTestId('spend-headline')).toContainText('Forecast: $49.03');
  await expect(card.getByTestId('spend-partial')).toBeAttached();
  // The card's line is the budget the Overview grades against: the typed $70 when the read carries none.
  await expect(card.getByTestId('range-cost')).toContainText('amber at $60, red at $70');
  await expect(card.getByTestId('spend-resource')).toHaveCount(5);
  await expect(card.getByTestId('spend-resource').last()).toContainText('Others (3 resources)');
  // Every resource and type figure is a month at the window's rate, worked out by the server, and
  // the card says so: a day's cents are never shown where a month's bill is read.
  await expect(card.getByTestId('spend-rate')).toHaveText(
    'Each figure is a month at the rate of the last finished day, over the 30 days of September.'
  );
  await expect(card.getByTestId('spend-resource').first()).toContainText('$23.10 a month');
  // A bar measures what a type comes to in a month: the plan's bar is the whole track and the
  // apps' is empty, because the plan carries their bill.
  await expect(card.getByTestId('spend-type-0')).toContainText('App Service plans');
  await expect(card.getByTestId('spend-type-0')).toContainText('$23.10 a month');
  await expect(card.getByTestId('spend-type-0').getByRole('meter')).toHaveAttribute(
    'aria-valuenow',
    '23.1'
  );
  await expect(card.getByTestId('spend-type-1')).toContainText('3 resources');
  await expect(card.getByTestId('spend-type-1').getByRole('meter')).toHaveAttribute(
    'aria-valuenow',
    '0'
  );
  // The forecast is dashed on the month, where its end is inside the chart.
  await card.getByTestId('spend-window-30d').click();
  await expect(card.getByTestId('spend-forecast')).toBeAttached();
  // The spike guard: a bar a day oldest first, and the day still being added to past its line reads
  // in the tile's words, never WARNING.
  await expect(card.getByTestId('spend-spike-bar')).toHaveCount(2);
  const spikeTable = card.getByTestId('spend-spike-table');
  await expect(spikeTable).toContainText('29 Sep (so far)');
  await expect(spikeTable).toContainText("12.8x 1 day's median $0.77");
  await expect(spikeTable).toContainText('needs attention');
  await expect(spikeTable).toContainText('no finished week before it yet');
  // The meters: a rule that exists reads fine, one that waits says so and is never red.
  await expect(card.getByTestId('spend-meters-answer')).toHaveText(
    '1 of 2 meters have a rule that is on; the rest wait'
  );
  await expect(card.getByTestId('spend-meters-table')).toContainText('alert-jobhunt-blob-egress');
});
// #endregion spend-card

/**
 * The cost card on the live bill's own names: two alert types the server has no label for, so it hands their ARM
 * type, one long word with nowhere to break, and the meters' longest rule names. The card ran 3 to 6 px past its
 * edge on the live bill at a phone and a desk and no local run saw it, because a local run reads no bill.
 */
test('the cost card states the budget Azure holds, the one the Overview grades against (CodeRabbit on 1.0.5.76)', async ({
  page,
}) => {
  await page.route('**/api/admin/costs?*', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({ ...spendBill, budget_dollars: 80 }),
    })
  );
  await openTheYard(page, '/?view=admin&card=spend');
  const card = page.getByTestId('spend-card');
  await expect(card.getByTestId('spend-headline')).toBeVisible({ timeout: 60_000 });
  await expect(card.getByTestId('range-cost')).toContainText('amber at $70, red at $80');
});

test("the cost card fits a phone and a desk with the live bill's long type and meter names", async ({
  page,
}) => {
  const bill = {
    ...spendBill,
    types: [
      ...spendBill.types,
      {
        type: 'microsoft.insights/scheduledqueryrules',
        label: 'microsoft.insights/scheduledqueryrules',
        resources: 4,
        cost: 0,
        monthly: 0,
      },
      {
        type: 'microsoft.insights/metricalerts',
        label: 'microsoft.insights/metricalerts',
        resources: 6,
        cost: 0,
        monthly: 0,
      },
    ],
    meters: [
      ...spendBill.meters,
      {
        meter: 'Function executions',
        watches: "the job hunt's Function app",
        rule: 'alert-jobhunt-function-executions',
        state: 'exists',
        line: 'OnDemandFunctionExecutionCount over 1,000 in 1 hour',
      },
    ],
  };
  await page.route('**/api/admin/costs?*', (route) =>
    route.fulfill({ contentType: 'application/json', body: JSON.stringify(bill) })
  );
  for (const width of [390, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    await openTheYard(page, '/?view=admin&card=spend');
    const card = page.getByTestId('spend-card');
    await expect(
      card.getByTestId(/^spend-type-\d+$/).filter({ hasText: 'scheduledqueryrules' })
    ).toContainText('4 resources', { timeout: 60_000 });
    await expect(card.getByTestId('spend-meters-table')).toContainText(
      'alert-jobhunt-function-executions'
    );
    // Nothing in the card reaches past its edge, and the page does not scroll sideways, at both widths. The card's
    // own scrollWidth is not read: it rounds a fraction of a pixel up on every bill, long names or not.
    const past = await card.evaluate((node) => {
      const edge =
        node.getBoundingClientRect().right - parseFloat(getComputedStyle(node).borderRightWidth);
      return [...node.querySelectorAll('*')]
        .filter((part) => part.getBoundingClientRect().right > edge + 0.5)
        .map(
          (part) =>
            `${part.tagName} ${part.getAttribute('data-testid') ?? ''} by ${(part.getBoundingClientRect().right - edge).toFixed(1)} px`
        );
    });
    expect(past, `at ${width} px`).toEqual([]);
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1),
      `the page scrolls sideways at ${width} px`
    ).toBe(false);
  }
});

test('a week or a month names its Mondays and Fridays and washes its weekends, on the activity chart and the kept machine charts (1.0.3.127)', async ({
  page,
  request,
}) => {
  await openTheYard(page, '/?view=admin&card=activity');
  const card = page.getByTestId('activity-card');
  await expect(card.getByTestId('activity-graph')).toBeVisible();
  await card.getByTestId('activity-window-30d').click();
  await expect(card.getByTestId('activity-graph')).toHaveAttribute('aria-label', /30d window/);
  // Thirty days always hold at least four weekends and four Mondays, whatever today is.
  await expect(
    card.getByTestId('activity-day-label').filter({ hasText: 'Mon' }).first()
  ).toBeVisible();
  expect(await card.getByTestId('activity-weekend').count()).toBeGreaterThan(0);

  // The kept machine charts draw the same marks, where the store keeps a window
  // (the Cosmos DB pass) and its readings span at least two days. A store that
  // started with the test run has only minutes, so the chart is all there is to
  // see; SQLite keeps none, and the card says so in words instead.
  const wire = (await (
    await request.get('http://localhost:5210/api/admin/machines?window=30d')
  ).json()) as { history: { available: boolean; buckets?: { at: string }[] } };
  const kept = (wire.history.buckets ?? []).map((bucket) => Date.parse(bucket.at));
  const span = kept.length > 1 ? Math.max(...kept) - Math.min(...kept) : 0;
  await openTheYard(page, '/?view=admin&card=machines');
  await page.getByTestId('machines-card-window-30d').click();
  const machines = page.getByTestId('machines-card');
  if (wire.history.available && span >= 2 * 86_400_000) {
    await expect(machines.getByTestId('machine-history-container-day-label').first()).toBeVisible({
      timeout: 30_000,
    });
  } else if (wire.history.available) {
    await expect(machines.getByTestId('machines-history')).toBeVisible({ timeout: 30_000 });
  } else {
    await expect(machines.getByTestId('machines-history-note')).toContainText('is not kept here', {
      timeout: 30_000,
    });
  }
});

test('the Backends card names this build beside the other site, and the process under both columns (1.0.3.128)', async ({
  page,
  request,
}) => {
  const peer = (await (await request.get('http://localhost:5210/api/admin/peer')).json()) as {
    configured: boolean;
    version?: string | null;
  };
  // The peer answer carries a version field now, null when there is no peer to read.
  expect('version' in peer).toBe(true);
  await openTheYard(page, '/?view=admin&card=backends');
  const card = page.getByTestId('backends-card');
  await expect(card.getByTestId('range-coldStart')).toContainText('amber at 30 s, red at 60 s');
  await expect(card.getByTestId('backends-versions')).toContainText('This site runs v', {
    timeout: 30_000,
  });
  await expect(card.getByTestId('backends-runtime')).toContainText('This process started');
  await expect(card.getByTestId('backends-runtime')).toContainText('garbage collection');
});

test('the long tables fold behind More, and the log counts its levels before its table (1.0.3.129)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=log');
  const log = page.getByTestId('log-card');
  await expect(log.getByTestId('log-levels')).toContainText(/\d+ \w+/, { timeout: 30_000 });
  const fold = log.getByTestId('log-more');
  await expect(fold).not.toHaveAttribute('open');
  await fold.locator('summary').click();
  await expect(fold.locator('table').first()).toBeVisible();
  await openTheYard(page, '/?view=admin&card=machines');
  const machines = page.getByTestId('machines-card');
  await expect(machines.getByTestId('containersection-more')).toHaveCount(1, { timeout: 60_000 });
  await expect(machines.getByTestId('containersection-more')).toContainText('More: the newest 20');
  // A card still loading, failed or empty says so with one status line, whichever card it is.
  await openTheYard(page, '/?view=admin&card=errors');
  await expect(
    page
      .getByTestId('errors-card')
      .locator('[data-testid="card-empty"], [data-testid="errors-table"]')
  ).toHaveCount(1, { timeout: 30_000 });
});

test('the tests card carries CODE HEALTH: warnings, the gate against five minutes, the build and the packages (1.0.3.131)', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=tests');
  const health = page.getByTestId('tests-card').getByTestId('code-health');
  await expect(health).toBeVisible({ timeout: 30_000 });
  for (const row of ['warnings', 'gate', 'bundle', 'outdated']) {
    await expect(health.getByTestId(`code-${row}`)).toHaveCount(1);
  }
  // A results file an older gate wrote has no code numbers, and the row says so instead of a zero.
  await expect(health.getByTestId('code-gate')).toContainText(/\d+ s/);
});

test('the Azure card says the certificate and the storage, or why neither is read here (1.0.3.132)', async ({
  page,
  request,
}) => {
  const azure = (await (await request.get('http://localhost:5210/api/admin/azure')).json()) as {
    hourly?: unknown;
  };
  // The hourly readings ride on the Azure answer, null before the first pass.
  expect('hourly' in azure).toBe(true);
  await openTheYard(page, '/?view=admin&card=azure');
  await expect(page.getByTestId('azure-card').getByTestId('azure-hourly')).toBeVisible({
    timeout: 30_000,
  });
});

// #region review-card
// The review route's card (ADR: Ten minutes, seven stops, the addendum on the reach rows), drawn from a
// made-up funnel the test answers so the layout is checked whatever the local store holds, then against
// the real route for its shape.
const FUNNEL = {
  available: true,
  window: '30d',
  opened: 41,
  reached_by_stop: [41, 33, 27, 19, 14, 11, 9, 8],
  by_code: [
    { code: 'zzrev1', stop: 7, minutes: 11, last_day: '2026-11-04' },
    { code: 'zzrev2', stop: 0, minutes: 0, last_day: '2026-11-03' },
  ],
  counted_from: '2026-11-04',
  source: 'kept in this process’s memory until it restarts',
};

test('the review route card draws eight bars, four windows, the codes and the day it started counting, with nothing red', async ({
  page,
}) => {
  const asked: string[] = [];
  await page.route('**/api/admin/review?**', async (route) => {
    asked.push(new URL(route.request().url()).searchParams.get('window') ?? '');
    await route.fulfill({ json: FUNNEL });
  });
  await openTheYard(page, '/?view=admin&card=review');
  const card = page.getByTestId('review-card');
  await expect(card.getByRole('heading', { name: 'Review route, how far they got' })).toBeVisible();
  for (let place = 0; place < 8; place += 1) {
    await expect(card.getByTestId(`review-bar-${place}`)).toHaveCount(1);
  }
  await expect(card.getByTestId('review-bar-0')).toContainText('Opened /review');
  await expect(card.getByTestId('review-bar-7')).toContainText('7 The resume');
  await expect(
    card.getByRole('group', { name: 'Window for the review route card' }).getByRole('button')
  ).toHaveText(['24 h', '7 d', '30 d', '90 d']);
  const table = card.getByTestId('review-codes');
  await expect(table).toContainText('r=zzrev1');
  await expect(table).toContainText('Stop 7, The resume');
  await expect(table).toContainText('Opened, left');
  await expect(card.getByTestId('review-counted')).toHaveText(
    'Counting from 2026-11-04, the day version B shipped.'
  );
  await expect(card).toContainText('A code says which link was sent, never who received it.');
  await card.getByTestId('review-window-90d').click();
  await expect.poll(() => asked.at(-1)).toBe('90d');
  // Nothing on the card is in the danger colour.
  const red = await card.evaluate((root) => {
    const probe = document.createElement('span');
    probe.style.color = 'var(--color-danger)';
    document.body.append(probe);
    const danger = getComputedStyle(probe).color;
    probe.remove();
    return Array.from(root.querySelectorAll<HTMLElement | SVGElement>('*')).filter((element) => {
      const style = getComputedStyle(element);
      return [style.color, style.backgroundColor, style.fill, style.borderTopColor].includes(
        danger
      );
    }).length;
  });
  expect(red).toBe(0);
});

test('the review route card reads the real route: eight places and a window it names', async ({
  request,
}) => {
  const answer = await request.get('http://localhost:5210/api/admin/review?window=24h');
  expect(answer.status()).toBe(200);
  const funnel = (await answer.json()) as typeof FUNNEL;
  expect(funnel.window).toBe('24h');
  expect(funnel.reached_by_stop).toHaveLength(8);
  const refused = await request.post('http://localhost:5210/api/review/reached', {
    data: { stop: 8, r: 'zzrev1' },
  });
  expect(refused.status()).toBe(400);
});
// #endregion review-card

// #region funnel-card
/**
 * The job hunt funnel (ADR: The Nightly Function on the Admin tab, the addendum on the funnel): a local run has no
 * workspace, so the real route answers unread and says why; the drawn card is held to a report in the route's own
 * shape, with every number read from it.
 */
test('the job hunt funnel card draws the six steps and the week against two to three, from the route', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=funnel');
  const card = page.getByTestId('funnel-card');
  await expect(card.getByTestId('funnel-absent')).toContainText('not read here', {
    timeout: 60_000,
  });
  await page.route('**/api/admin/funnel?*', (route) =>
    route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({
        window: '7d',
        available: true,
        note: null,
        counts: [212, 14, 9, 18, 2, 1],
        days: 6,
        week_booked: 1,
        week_target: 2,
        newest_ms: 1_794_200_000_000,
        tone: 'amber',
        source: "the Function's daily funnel line (process:Funnel), from Application Insights",
      }),
    })
  );
  await card.getByTestId('funnel-window-30d').click();
  await expect(card.getByTestId('funnel-week')).toContainText(
    '1 call booked in the last 7 days, against 2 to 3 a week'
  );
  await expect(card.getByTestId('funnel-week')).toContainText('worth a look');
  const steps = card.getByTestId('funnel-steps');
  await expect(steps).toContainText('Postings scanned');
  await expect(steps).toContainText('212');
  await expect(steps).toContainText('Calls booked');
  await expect(card.getByTestId('funnel-days')).toContainText('from 6 days of lines');
});
// #endregion funnel-card

// #region pounce-card
/**
 * Time to first touch (ADR: The Nightly Function on the Admin tab, the addendum on time to first touch): a local run
 * has no workspace, so the real route answers seven unread days and says why; the drawn card is held to an empty week
 * and to a week in the route's own shape, with every number read from it and minutes over 120 printed as hours.
 */
test('the time to first touch card draws one row a day against 60 minutes, from the route', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=pounce');
  const card = page.getByTestId('pounce-card');
  await expect(card.getByTestId('pounce-absent')).toContainText('not read here', {
    timeout: 60_000,
  });
  await expect(card.getByTestId('pounce-measure')).toContainText('a median of 60 min or less');
  const day = (on: string, read: boolean, counts: number[], judgement: string) => ({
    day: on,
    read,
    caught: counts[0],
    touched: counts[1],
    median_min: counts[2],
    worst_min: counts[3],
    waiting: counts[4],
    oldest_wait_min: counts[5],
    judgement,
  });
  const week = (days: ReturnType<typeof day>[]) =>
    JSON.stringify({
      available: true,
      note: null,
      days,
      target_min: 60,
      newest_ms: 1_794_388_000_000,
      read_ms: 1_794_388_100_000,
      source: "the Function's day lines (process:PounceDay), from Application Insights",
    });
  const empty = [
    '2026-11-11',
    '2026-11-10',
    '2026-11-09',
    '2026-11-08',
    '2026-11-07',
    '2026-11-06',
    '2026-11-05',
  ];
  let body = week(empty.map((on) => day(on, false, [0, 0, 0, 0, 0, 0], 'unread')));
  await page.route('**/api/admin/pounce', (route) =>
    route.fulfill({ contentType: 'application/json', body })
  );
  await page.reload();
  await expect(card.getByTestId('pounce-empty')).toHaveText('No role has been clocked yet.', {
    timeout: 60_000,
  });
  body = week([
    day('2026-11-11', true, [3, 2, 41, 75, 1, 185], 'on_target'),
    day('2026-11-10', true, [1, 1, 3_060, 3_060, 0, 0], 'late'),
    ...empty.slice(2).map((on) => day(on, false, [0, 0, 0, 0, 0, 0], 'unread')),
  ]);
  await page.reload();
  const days = card.getByTestId('pounce-days');
  await expect(days).toContainText('2026-11-11', { timeout: 60_000 });
  await expect(days).toContainText('41 min');
  await expect(days).toContainText('3 h 5 min');
  await expect(days).toContainText('2 d 3 h');
  await expect(days).toContainText('on target');
  await expect(days).toContainText('late');
  await expect(days.locator('tbody tr')).toHaveCount(7);
});
// #endregion pounce-card

// #region channels-card
/**
 * The funnel by channel (ADR: The Nightly Function on the Admin tab, the addendum on the funnel by channel): a local run
 * has no job hunt database, so the real route answers unread and says why; the drawn card is held to two weeks in the
 * route's own shape, newest first, with only the channels that moved, each reply rate read from its counts, and a read
 * with no week says so across the table.
 */
test('the funnel by channel card draws the channels of each week from the route', async ({
  page,
}) => {
  await openTheYard(page, '/?view=admin&card=channels');
  const card = page.getByTestId('channels-card');
  await expect(card.getByTestId('channels-absent')).toContainText('only Azure holds', {
    timeout: 60_000,
  });
  await expect(card.getByTestId('channels-measure')).toContainText(
    'pounce, hotmgr, the email campaign'
  );
  const cell = (channel: string, touches = 0, replies = 0, rooms = 0) => ({
    channel,
    touches,
    replies,
    rooms,
  });
  const channels = [
    'pounce',
    'hotmgr',
    'email campaign',
    'old contacts',
    'applications',
    'recruiters',
  ];
  const body = JSON.stringify({
    available: true,
    note: 'opens and the highest rung are not counted here yet',
    channels,
    weeks: [
      {
        week: '2026-11-09',
        channels: [
          cell('pounce', 1),
          cell('hotmgr', 40, 2),
          cell('email campaign'),
          cell('old contacts'),
          cell('applications', 5, 0, 1),
          cell('recruiters', 3, 1),
        ],
      },
      { week: '2026-11-02', channels: channels.map((name) => cell(name)) },
    ],
    source: "the card schema's Channels view, from the tracker's rows",
  });
  await page.route('**/api/admin/channels', (route) =>
    route.fulfill({ contentType: 'application/json', body })
  );
  await page.reload();
  const weeks = card.getByTestId('channels-weeks');
  await expect(weeks).toContainText('2026-11-09', { timeout: 60_000 });
  await expect(weeks.locator('tbody tr')).toHaveCount(5);
  await expect(weeks).toContainText('hotmgr');
  await expect(weeks).toContainText('5 %');
  await expect(weeks).toContainText('33 %');
  await expect(card.getByTestId('channels-source')).toContainText(
    'Not here yet: opens and the highest rung'
  );

  // A read with no week at all says so across the table, as the other Admin tables do.
  const none = JSON.stringify({ ...JSON.parse(body), weeks: [] });
  await page.unroute('**/api/admin/channels');
  await page.route('**/api/admin/channels', (route) =>
    route.fulfill({ contentType: 'application/json', body: none })
  );
  await page.reload();
  await expect(card.getByTestId('channels-weeks')).toContainText(
    'no touch, reply or room in these weeks',
    { timeout: 60_000 }
  );
});
// #endregion channels-card
