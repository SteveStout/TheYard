import { expect, test } from '@playwright/test';
import { openTheYard, openSection, openWithTheRail } from './app';

/**
 * The sidebar's docked shape (ADR-013): at 1024px and up the panel is a
 * persistent left rail, the header is gone, and every doc and action is one
 * click away. The drawer shape is proven by mobile.spec at 375px. Every view
 * starts with the rail closed (ADR: One layout on every page), so the docked
 * rail's tests open it with its own button first, as a visitor does.
 */
test.describe('the docked rail', () => {
  test.use({ viewport: { width: 1280, height: 800 } });

  /**
   * Nothing in the rail is cut off by its own width.
   *
   * A screenshot of the records list showed a third of it arriving as "008
   * ADR: Linux over Wind..." and "010 ADR: Observability (A...", which no test
   * could see because every one of them asks for a row by its full accessible
   * name and gets it: the name is complete, the pixels are not. So this asks
   * the browser instead, for every span in the rail, whether the text is wider
   * than the box it was given.
   */
  test('no row in the rail is cut off by its own width', async ({ page }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    await openSection(rail, 'Decision Records');
    await expect(rail.getByRole('button', { name: 'ADR: Front Door origin' })).toBeVisible();

    const clipped = await rail.evaluate((root) =>
      Array.from(root.querySelectorAll<HTMLElement>('span'))
        .filter(
          (element) =>
            element.scrollWidth > element.clientWidth + 1 &&
            getComputedStyle(element).overflow !== 'visible'
        )
        .map((element) => element.textContent?.trim() ?? '')
    );

    expect(clipped).toEqual([]);
  });

  test('a laptop gets the rail, no hamburger, and no dropdowns', async ({ page }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    await expect(rail).toBeVisible();
    await expect(page.getByRole('button', { name: 'Menu' })).toBeHidden();
    await expect(page.getByRole('button', { name: 'Hosting', exact: true })).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'About TheYard', exact: true })).toHaveCount(0);
    for (const section of [
      'App Architecture',
      'API Reference',
      'SQL vs Cosmos DB',
      'Performance',
      'Diagrams',
      'Style',
      'Hosting',
      'Built with AI',
      'The Shed',
      'CI/CD',
      'Best Practices',
      'Changelog',
      'About TheYard',
      'About Steven',
    ]) {
      await expect(rail.getByRole('heading', { name: section, exact: true })).toBeVisible();
    }
    // The Shed is a second app with its own site: its section holds two links out, the app and its code.
    await openSection(rail, 'The Shed');
    await expect(rail.getByRole('link', { name: 'Open The Shed' })).toHaveAttribute(
      'href',
      'https://theshed.stevenstout.biz'
    );
    await expect(rail.getByRole('link', { name: "The Shed's code" })).toHaveAttribute(
      'href',
      'https://github.com/SteveStout/TheYard/tree/main/samples/theshed'
    );
    // Every drawing has a row of its own that opens its page in a new tab
    // (ADR: Every diagram opens on its own page, the addendum on the section).
    // The section is closed on arrival like every other one since 1.0.0.135.
    await openSection(rail, 'Diagrams');
    for (const [name, label] of [
      ['infrastructure', 'Infrastructure'],
      ['dataflow', 'Data flow'],
      ['erd', 'The database'],
      ['two-sites', 'The two sites'],
      ['sql-vs-cosmos', 'SQL Server vs Cosmos DB'],
    ]) {
      const row = rail.getByRole('link', { name: label, exact: true });
      await expect(row).toHaveAttribute('href', `/api/docs/diagrams/${name}`);
      await expect(row).toHaveAttribute('target', '_blank');
    }
    const box = await rail.boundingBox();
    expect(box?.x).toBe(0);
    expect(box?.width).toBeGreaterThanOrEqual(240);
    await expect(rail.getByRole('link', { name: 'GitHub repository' })).toHaveAttribute(
      'href',
      'https://github.com/SteveStout/TheYard'
    );
    await expect(page.getByTestId('build-version')).toBeVisible();
  });

  test('the API Reference section links to the page and the document, and both answer', async ({
    page,
  }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    // Its own heading, right under the architecture, so a reader who came to
    // see the API finds it without opening anything (ADR: The API describes itself).
    await openSection(rail, 'API Reference');
    const reference = rail.getByRole('link', { name: 'Browse the API reference', exact: true });
    await expect(reference).toHaveAttribute('href', '/api/reference');
    await expect(reference).toHaveAttribute('target', '_blank');
    const documentRow = rail.getByRole('link', {
      name: 'The OpenAPI document (JSON)',
      exact: true,
    });
    await expect(documentRow).toHaveAttribute('href', '/api/openapi/v1.json');
    await expect(documentRow).toHaveAttribute('target', '_blank');

    // Both rows lead somewhere real, served by the same host as the page.
    const referencePage = await page.request.get('/api/reference');
    expect(referencePage.ok()).toBe(true);
    expect(await referencePage.text()).toContain('<title>TheYard API</title>');
    const json = await page.request.get('/api/openapi/v1.json');
    expect(json.ok()).toBe(true);
    const spec = (await json.json()) as { info: { title: string }; paths: Record<string, unknown> };
    expect(spec.info.title).toBe('TheYard API');
    expect(Object.keys(spec.paths).some((path) => path.startsWith('/api/admin'))).toBe(false);

    // The page is the site's, not a product's: no AI chat, no developer toolbar, no dark mode
    // the site's stylesheet for it is not written in, and nothing fetched from anywhere but
    // this host and the one font (ADR: The API describes itself).
    const hosts = new Set<string>();
    page.on('request', (request) => hosts.add(new URL(request.url()).host));
    await page.goto('/api/reference');
    await expect(page.locator('.scalar-api-reference').first()).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('.scalar-card').first()).toBeVisible({ timeout: 30_000 });
    await expect(page.getByRole('button', { name: /ask ai/i })).toHaveCount(0);
    await expect(page.getByRole('button', { name: /developer tools/i })).toHaveCount(0);
    await expect(page.getByRole('button', { name: /dark mode/i })).toHaveCount(0);
    const own = new URL(page.url()).host;
    const elsewhere = [...hosts].filter(
      (host) => host !== own && host !== 'fonts.googleapis.com' && host !== 'fonts.gstatic.com'
    );
    expect(elsewhere).toEqual([]);
  });

  test('the page about him is one row, About Steven, and /about still answers for search', async ({
    page,
  }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    await openSection(rail, 'About TheYard');
    // The About section is the project; the person is About Steven in the Author section, one page.
    await expect(rail.getByRole('link', { name: 'About Steven Stout', exact: true })).toHaveCount(
      0
    );
    await expect(rail.locator('a[href="/about"]')).toHaveCount(0);
    await openSection(rail, 'About Steven');
    await expect(rail.getByRole('link', { name: 'About Steven', exact: true })).toHaveAttribute(
      'href',
      '/?view=about'
    );

    // The served page stays, for a search engine or a tool that does not run the app.
    const served = await page.request.get('/about');
    expect(served.ok()).toBe(true);
    const html = await served.text();
    expect(html).toContain('<h1>Steven Stout</h1>');
    expect(html).toContain('"@type":"Person"');
    // And it lists what colleagues said, the count read from the API, never typed (ADR: The recommendations have a page).
    const said = (await (await page.request.get('/api/recommendations')).json()) as {
      count: number;
    };
    expect(html).toContain(`${said.count} people who worked with me`);
    // The link now stands in the page's Where next, which marks its links for the picture check.
    expect(html).toMatch(/<a href="\/\?view=recommendations"[^>]*>Recommendations<\/a>/);
  });

  test('the rail collapses to icons, keeps its names, and remembers the choice', async ({
    page,
  }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    // The icons rail keeps its rows: there are no headings to collapse there.
    await rail.getByRole('button', { name: 'Collapse the sidebar' }).click();
    await expect(rail).toHaveAttribute('data-collapsed', 'true');
    await expect.poll(async () => (await rail.boundingBox())?.width ?? 0).toBeLessThanOrEqual(80);
    // Labels leave the screen but not the accessibility tree.
    const hosting = rail.getByRole('button', { name: 'Hosting overview' });
    await expect(hosting).toBeVisible();
    await expect(hosting).toHaveAttribute('title', 'Hosting overview');

    await page.reload();
    await expect(page.getByTestId('side-rail')).toHaveAttribute('data-collapsed', 'true');
    await page.getByTestId('side-rail').getByRole('button', { name: 'Expand the sidebar' }).click();
    await expect(page.getByTestId('side-rail')).toHaveAttribute('data-collapsed', 'false');
    await expect
      .poll(async () => (await page.getByTestId('side-rail').boundingBox())?.width ?? 0)
      .toBeGreaterThanOrEqual(240);
  });

  test('every section starts closed, and opening one leaves the others closed', async ({
    page,
  }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    const sections = rail.locator('details');

    // Twenty headings and nothing else: the rail arrives as a table of contents
    // rather than as a hundred rows (ADR: The sidebar, the addendum on
    // collapsing every section; the twelfth is the API reference, 1.0.0.137,
    // the thirteenth is Style, 1.0.0.170, the fourteenth is Author, 1.0.0.171,
    // the fifteenth is Site traffic, 1.0.3.48, the sixteenth is The Shed, 1.0.3.140,
    // the seventeenth is Incidents, 1.0.4.78, the eighteenth is Recommendations, the nineteenth is Quality,
    // 1.0.5.0, and the twentieth is Tech stack, the stack's own page).
    await expect(sections).toHaveCount(20);
    await expect(rail.locator('details[open]')).toHaveCount(0);
    await expect(rail.getByRole('button', { name: 'Hosting overview' })).toHaveCount(0);

    await openSection(rail, 'Hosting');
    await expect(rail.locator('details[open]')).toHaveCount(1);
    await expect(rail.getByRole('button', { name: 'Hosting overview' })).toBeVisible();

    // A reload starts closed again: the state is deliberately not remembered,
    // because the reason to collapse is the arrival, not the visit.
    await page.reload();
    await expect(page.getByTestId('side-rail').locator('details[open]')).toHaveCount(0);
  });

  test('a doc opens from the rail and its row reads as current while it is open', async ({
    page,
  }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    await openSection(rail, 'Hosting');
    await rail.getByRole('button', { name: 'Hosting overview' }).click();
    const doc = page.getByRole('dialog', { name: 'Hosting' });
    await expect(doc.getByRole('heading', { level: 1, name: 'Hosting' })).toBeVisible();
    // "page" rather than "true" since ADR-026: aria-current takes a token
    // saying what kind of current thing this is, and a document row is a page.
    await expect(page.locator('[data-testid="side-rail"] [aria-current="page"]')).toHaveText(
      'Hosting overview'
    );
    await page.keyboard.press('Escape');
    await expect(doc).toBeHidden();
    // Back on the inventory, its own row is the one current row (ADR: The landing page and the site map).
    await expect(page.locator('[data-testid="side-rail"] [aria-current]')).toHaveText('Inventory');
  });

  test('Admin opens from the rail, reads as the current page, and the brand goes home', async ({
    page,
  }) => {
    await openWithTheRail(page);
    const rail = page.getByTestId('side-rail');
    await rail.getByRole('button', { name: 'Admin', exact: true }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Admin' })).toBeVisible();
    await expect(page).toHaveURL(/view=admin/);
    await expect(page.locator('[data-testid="side-rail"] [aria-current="page"]')).toHaveText(
      'Admin'
    );
    await rail.getByRole('button', { name: 'The Yard' }).click();
    // Home is the landing page since 1.0.1.0.
    await expect(
      page.getByRole('heading', {
        level: 1,
        name: 'Production .NET that stays up. Built with AI, measured on every version.',
      })
    ).toBeVisible();
    await expect(page).not.toHaveURL(/view=admin/);
  });
});

// A document on a docked desk opens in the page's own column (1.0.3.31): on 1.0.3.29
// the dialog was centred on the whole screen, sat over half the rail at 1024 and 1280
// and cut its words mid-word, and its top edge sliced through the store bar.
for (const width of [1024, 1280]) {
  test(`a document at ${width} opens right of the rail and under the store bar`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: 800 });
    await openTheYard(page, '/?doc=readme');
    const dialog = page.locator('dialog[open]');
    await expect(dialog).toBeVisible({ timeout: 30_000 });
    const rail = await page.getByTestId('side-rail').boundingBox();
    const bar = await page.getByTestId('store-bar').boundingBox();
    const box = await dialog.boundingBox();
    expect(rail).not.toBeNull();
    expect(bar).not.toBeNull();
    expect(box).not.toBeNull();
    expect(box!.x).toBeGreaterThanOrEqual(rail!.x + rail!.width - 1);
    expect(box!.y).toBeGreaterThanOrEqual(bar!.y + bar!.height - 1);
    expect(box!.x + box!.width).toBeLessThanOrEqual(width + 1);
  });
}

test.describe('just under the docking line', () => {
  test.use({ viewport: { width: 1023, height: 800 } });

  test('1023px gets the header and the hamburger, not the rail', async ({ page }) => {
    await openTheYard(page);
    await expect(page.getByTestId('side-rail')).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Menu' })).toBeVisible();
    await page.getByRole('button', { name: 'Menu' }).click();
    await expect(page.getByRole('dialog', { name: 'Menu' })).toBeVisible();
  });
});
