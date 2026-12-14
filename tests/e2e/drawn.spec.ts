import { expect, test, type Page } from '@playwright/test';
import { openTheYard } from './app';

/**
 * The landing page drawn at build time (ADR: The landing page rendered at build
 * time, server rendering as the goal). The build writes the landing page into
 * #root, the browser paints it before any script runs, and src/app/mount.tsx
 * takes it over with hydrateRoot. These hold the three things that can go wrong:
 * the page arrives empty, React finds markup it did not expect and throws it
 * away (a hydration error), or another address flashes the landing page before
 * its own view.
 */

/** What React says when the markup it finds is not the markup it draws, in development or in production. */
const HYDRATION =
  /hydrat|did not match|server rendered|Minified React error #(418|419|421|422|423|425)/i;

/** Every error the page reports, from the console and from uncaught throws. */
function watchErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push(message.text());
  });
  page.on('pageerror', (error) => errors.push(error.message));
  return errors;
}

/**
 * Before any script runs (the document has been parsed, and the site's module
 * runs after this), keep the node the build drew and whether it is showing.
 */
async function keepTheDrawnNode(page: Page): Promise<void> {
  await page.addInitScript(() => {
    document.addEventListener('readystatechange', () => {
      if (document.readyState !== 'interactive') return;
      const root = document.getElementById('root');
      const keep = window as unknown as { __drawn?: Element | null; __drawnShown?: string };
      keep.__drawn = root?.firstElementChild ?? null;
      keep.__drawnShown = root ? getComputedStyle(root).display : '';
    });
  });
}

/** The dev server draws everything in the browser; the built page, which the gate opens, carries the drawing. */
const builtPage = (page: Page) =>
  page.evaluate(() => document.querySelector('script[src="/src/main.tsx"]') === null);

test('the bare address arrives with the landing page already drawn in its HTML', async ({
  page,
}) => {
  const html = await (await page.request.get('/')).text();
  const root = html.slice(html.indexOf('<div id="root"'), html.indexOf('<noscript>'));
  if (html.includes('/src/main.tsx')) {
    // The development server has no build step, so it draws everything in the browser.
    expect(root).toContain('<div id="root"></div>');
    return;
  }
  expect(root).toContain('data-drawn="landing"');
  expect(root).toContain('Built with AI. Gated so quality never slides.');
  expect(root).toContain('data-testid="landing-tile-inventory"');
  // Drawn with nothing fetched: the API is asked nothing while the site is built, so the gate's figures wait.
  expect(root).toContain('data-testid="landing-proof" data-state="loading"');
});

for (const viewport of [
  { width: 390, height: 844 },
  { width: 1280, height: 900 },
]) {
  test(`at ${viewport.width}, React takes the drawn landing page over with no hydration error`, async ({
    page,
  }) => {
    await page.setViewportSize(viewport);
    const errors = watchErrors(page);
    await keepTheDrawnNode(page);
    await openTheYard(page, '/');
    await expect(page.getByTestId('landing-proof-ring-stores')).toHaveAttribute(
      'aria-label',
      /^\d of \d stores up$/
    );

    expect(errors.filter((error) => HYDRATION.test(error))).toEqual([]);
    if (await builtPage(page)) {
      // Taken over, not replaced: the node the build drew is the node on the page now.
      const kept = await page.evaluate(() => {
        const keep = window as unknown as { __drawn?: Element | null };
        return (
          keep.__drawn != null &&
          document.getElementById('root')?.firstElementChild === keep.__drawn
        );
      });
      expect(kept, 'the drawn landing page is the one on the page').toBe(true);
    }

    // The frame the window wants: the docked rail on a desk, the header and its menu on a phone.
    if (viewport.width >= 1024) {
      await expect(page.getByTestId('side-rail')).toBeVisible();
      await expect(page.locator('[data-frame="header"]')).toHaveCount(0);
    } else {
      await expect(page.locator('[data-frame="header"]')).toBeVisible();
      await expect(page.getByTestId('side-rail')).toHaveCount(0);
    }

    // And it works: a tile opens the inventory.
    await page.getByTestId('landing-tile-inventory').click();
    await expect(page.getByTestId('view-announcement')).not.toHaveText('The Yard, home');
    expect(errors.filter((error) => HYDRATION.test(error))).toEqual([]);
  });
}

test('an address that opens another view never shows the drawn landing page', async ({ page }) => {
  const errors = watchErrors(page);
  await keepTheDrawnNode(page);
  await openTheYard(page, '/?view=inventory');

  if (await builtPage(page)) {
    const shown = await page.evaluate(
      () => (window as unknown as { __drawnShown?: string }).__drawnShown
    );
    expect(shown, 'the drawn landing page is kept off the screen').toBe('none');
  }
  await expect(page.getByTestId('landing')).toHaveCount(0);
  expect(errors.filter((error) => HYDRATION.test(error))).toEqual([]);
});

// #region drawn-by-the-service
/**
 * Every view the rendering service draws (ADR: A rendering service beside the
 * API), opened through it: the page arrives with the view in its HTML and the
 * first load beside it, React takes it over with no hydration error at a phone's
 * width and a desk's, and the node the service drew is the node on the page
 * after. The service runs in the browser suite only when its build was made and
 * asked for (YARD_RENDER, the gate); elsewhere these end at their first line.
 */
const RENDERED = 'http://localhost:5220';

/** The addresses the service draws, with what each must arrive carrying in its HTML. */
async function drawnAddresses(page: Page): Promise<Array<{ path: string; carries: string }>> {
  const list = await (await page.request.get('/api/vehicles?view=inventory')).json();
  const vehicle = list.vehicles[0] as { id: string; vin: string };
  const posts = await (await page.request.get('/api/blog/posts')).json();
  // The suite's store may hold no post; render.test.ts draws one at its path against a fake API either way.
  const post = (posts.cards ?? [])[0] as { slug: string } | undefined;
  return [
    {
      path: '/',
      carries: 'Built with AI. Gated so quality never slides.',
    },
    { path: '/?view=inventory', carries: 'data-testid="result-count"' },
    { path: `/?vehicle=${vehicle.id}`, carries: vehicle.vin },
    { path: '/?doc=readme', carries: 'In plain words' },
    { path: '/?view=blog', carries: 'data-testid="blog-filters"' },
    { path: '/?view=about', carries: 'data-mock="about-page"' },
    // The blog and a post at their paths draw what their query twins draw (src/lib/viewAddress.ts).
    { path: '/blog', carries: 'data-testid="blog-filters"' },
    ...(post ? [{ path: `/blog/${post.slug}`, carries: 'data-testid="blog-post"' }] : []),
  ];
}

for (const viewport of [
  { width: 390, height: 844 },
  { width: 1280, height: 900 },
]) {
  test(`at ${viewport.width}, every page the rendering service draws is taken over with no hydration error`, async ({
    page,
  }) => {
    // The service runs in the gate, beside the built site; elsewhere nothing answers on 5220.
    if (!process.env.YARD_RENDER) return;
    test.setTimeout(120_000);
    await page.setViewportSize(viewport);
    for (const { path, carries } of await drawnAddresses(page)) {
      const html = await (await page.request.get(RENDERED + path)).text();
      const root = html.slice(
        html.indexOf('<div id="root"'),
        html.indexOf('<!-- #endregion root -->')
      );
      expect(root, `${path} arrives drawn`).toContain('data-drawn="server"');
      expect(root, `${path} arrives with its view`).toContain(carries);
      expect(html, `${path} carries its first load`).toContain('id="yard-first-load"');
      // One main on every page: the summary for a reader without JavaScript is a div.
      expect(html.match(/<main\b/g), `${path} has one main`).toHaveLength(1);
      if (path.includes('doc=')) {
        // A document's HTML is the document: home's landing draws behind its window only in the browser.
        expect(root, `${path} carries no landing`).not.toContain('data-testid="landing"');
      }

      const errors = watchErrors(page);
      await keepTheDrawnNode(page);
      // Where a drawn document window stands once the stylesheet is in and before the site's
      // script runs (a module script waits for the stylesheet, so it runs after this), to hold
      // it to where the modal stands after.
      await page.addInitScript(() => {
        document.addEventListener('readystatechange', () => {
          if (document.readyState !== 'interactive') return;
          const sheets = Array.from(document.querySelectorAll('link[rel="stylesheet"]'));
          void Promise.all(
            sheets.map((link) =>
              (link as HTMLLinkElement).sheet
                ? null
                : new Promise((loaded) => link.addEventListener('load', loaded, { once: true }))
            )
          ).then(() => {
            const box = document.querySelector('dialog[open]')?.getBoundingClientRect();
            (window as unknown as { __dialogBox?: number[] }).__dialogBox = box
              ? [box.left, box.top, box.width]
              : [];
          });
        });
      });
      await openTheYard(page, RENDERED + path);
      // The drawn page already carries its announcement, so the page is open before React has
      // taken it over. The frame says when it has: the rail is "auto" only while it is taken over.
      await expect(page.locator('[data-rail="auto"]')).toHaveCount(0);
      expect(
        errors.filter((error) => HYDRATION.test(error)),
        path
      ).toEqual([]);
      const kept = await page.evaluate(() => {
        const keep = window as unknown as { __drawn?: Element | null };
        return (
          keep.__drawn != null &&
          document.getElementById('root')?.firstElementChild === keep.__drawn
        );
      });
      expect(kept, `${path}: the node the service drew is the node on the page`).toBe(true);
      if (path.includes('doc=')) {
        // Drawn open, then opened again as a modal: the backdrop and Escape work as they always did.
        await expect(page.locator('dialog[open]')).toHaveCount(1);
        // Once the browser has the page, the landing is behind the window as it always was.
        await expect(page.getByTestId('landing')).toHaveCount(1);
        await expect(page.getByTestId('landing-hold')).toHaveCount(0);
        await expect
          .poll(() =>
            page.evaluate(() => document.querySelector('dialog[open]')?.matches(':modal'))
          )
          .toBe(true);
        // Opened again as a modal where it was drawn: the window does not move when the page is taken over.
        const moved = await page.evaluate(() => {
          const before = (window as unknown as { __dialogBox?: number[] }).__dialogBox ?? [];
          const box = document.querySelector('dialog[open]')?.getBoundingClientRect();
          if (!box || before.length !== 3) return ['no box'];
          return [box.left, box.top, box.width]
            .map((now, i) => Math.abs(now - before[i]))
            .filter((delta) => delta > 2);
        });
        expect(moved, `${path}: the drawn window stands where the modal stands`).toEqual([]);
        await page.keyboard.press('Escape');
        await expect(page.locator('dialog[open]')).toHaveCount(0);
      }
      page.removeAllListeners('console');
      page.removeAllListeners('pageerror');
    }
  });
}

test('a page the service could not read the list for still opens, and the browser reads it', async ({
  page,
}) => {
  if (!process.env.YARD_RENDER) return;
  const errors = watchErrors(page);
  // A filter no vehicle matches still answers; the list is drawn empty, not broken.
  await openTheYard(page, `${RENDERED}/?view=inventory&make=NoSuchMake`);
  await expect(page.getByTestId('view-announcement')).not.toHaveText('Loading inventory');
  expect(errors.filter((error) => HYDRATION.test(error))).toEqual([]);
});
// #endregion drawn-by-the-service
