import { expect, test, type Page } from '@playwright/test';
import { LINKEDIN_ADDRESS } from '../../src/lib/reviewVerdict';
import { openTheYard } from './app';

/**
 * 01 Verified on both sales pages (ADR-142, the addendum on Verified): drawn once, right after the first screen, as
 * the first numbered section; the version the API reports, or the build's own before it answers; no Code row and no
 * Checkr door while their switches are off; the doors' arrows tell the truth; the way on scrolls to the next block.
 * And a tagged address that names a section lands on it after a cold load, on both pages, and a plain one stays at
 * the top.
 */

const PAGES = [
  {
    name: 'home',
    address: '/',
    testId: 'landing-verified',
    before: '[data-mock="page-head"]',
    next: 'strengths-title',
  },
  {
    name: 'review',
    address: '/?view=review',
    testId: 'review-verified',
    before: '[data-mock="hero-moves"]',
    next: 'strengths-title',
  },
  {
    name: 'for=ai',
    address: '/?view=review&for=ai',
    testId: 'review-verified',
    before: '[data-testid="review-mirror"]',
    next: 'strengths-title',
  },
] as const;

/** The window's top to the element's top, once the page has stopped moving it. */
async function topOf(page: Page, selector: string): Promise<number> {
  return page
    .locator(selector)
    .first()
    .evaluate((element) => element.getBoundingClientRect().top);
}

/** Asserts the element's top settles inside the first 160 px of the window. */
async function landsOn(page: Page, selector: string) {
  await expect.poll(() => topOf(page, selector), { timeout: 15_000 }).toBeGreaterThanOrEqual(-1);
  await expect.poll(() => topOf(page, selector), { timeout: 15_000 }).toBeLessThanOrEqual(160);
}

for (const width of [390, 1440]) {
  for (const each of PAGES) {
    test(`${each.name} draws 01 Verified once, right after the first screen, at ${width}`, async ({
      page,
    }) => {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
      // The API answers a version this test chose, so the row is shown to print the API's and not the build's.
      await page.route('**/api/version', (route) =>
        route.fulfill({ json: { version: '1.0.5.250', commit: 'abc1234' } })
      );
      await openTheYard(page, each.address);
      const section = page.locator('#verified');
      await expect(section).toHaveCount(1);
      await expect(section).toHaveAttribute('data-testid', each.testId);
      await expect(page.locator('[data-mock="section-num"]').first()).toHaveText('01');
      await expect(section.locator('h2')).toHaveText(/^01\s*Verified$/);
      const first = (await page.locator(each.before).boundingBox())!;
      const own = (await section.boundingBox())!;
      expect(own.y, 'under the first screen').toBeGreaterThan(first.y);
      const numbered = await page
        .locator('[data-mock="section-num"]')
        .evaluateAll((all) => all.map((badge) => badge.closest('section')?.id ?? ''));
      expect(numbered[0]).toBe('verified');
      // The version is the API's, a real one.
      await expect(section.locator('[data-mock="verified-version"]')).toHaveText('1.0.5.250');
      // Three rows with both switches off, Who I am last, and nothing of the switched-off parts, in the page or its source.
      await expect(section.locator('[data-mock="verified-row"]')).toHaveCount(3);
      await expect(section.locator('[data-mock="verified-row"]').last()).toHaveAttribute(
        'data-row',
        'about'
      );
      await expect(section.locator('[data-row="code"], [data-door="checkr"]')).toHaveCount(0);
      const html = await page.content();
      expect(html).not.toContain('two companies');
      expect(html).not.toContain('data-door="checkr"');
      expect(html).not.toContain('data-row="code"');
      // The seal is one link to his LinkedIn profile, named for a screen reader, with his photo in it.
      const seal = section.locator('[data-mock="verified-seal"]');
      await expect(seal).toHaveAttribute('href', LINKEDIN_ADDRESS);
      // verified.ts reads data/verified.json, which this runner cannot import; the name is held word for word there too.
      await expect(seal).toHaveAccessibleName('Identity verified, see it on LinkedIn');
      await expect(seal.locator('img')).toHaveAttribute('alt', 'Steven Stout');
      // A door that leaves the site opens a new tab and says so; the gates stay on the site.
      const linkedin = section.locator('[data-door="linkedin"]');
      await expect(linkedin).toHaveAttribute('target', '_blank');
      await expect(linkedin.locator('i')).toHaveText('↗');
      const gates = section.locator('[data-door="gates"]');
      await expect(gates).toHaveAttribute('href', '/?view=admin&card=tests');
      expect(await gates.getAttribute('target')).toBeNull();
      await expect(gates.locator('i')).toHaveText('→');
      const about = section.locator('[data-door="about"]');
      await expect(about).toHaveAttribute('href', '/?view=about');
      expect(await about.getAttribute('target')).toBeNull();
      await expect(about.locator('i')).toHaveText('→');
      const prefix = each.name === 'home' ? 'landing' : 'review';
      await expect(section.locator('[data-action]')).toHaveCount(5);
      for (const action of ['seal', 'linkedin', 'gates', 'about', 'next'])
        await expect(section.locator(`[data-action="${prefix}.verified.${action}"]`)).toHaveCount(
          1
        );
      // No button anywhere in it; under 640 every door and the way on is a full touch target.
      await expect(section.locator('button')).toHaveCount(0);
      if (width === 390)
        for (const target of await section
          .locator('[data-mock="verified-door"], [data-mock="verified-next"]')
          .all())
          expect((await target.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    });

    test(`${each.name}'s way on scrolls to the next block at ${width}`, async ({ page }) => {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
      await page.emulateMedia({ reducedMotion: 'reduce' });
      await openTheYard(page, each.address);
      await page.locator('[data-mock="verified-next"]').click();
      await landsOn(page, `[id="${each.next}"]`);
      // The address keeps its view: the click never navigates.
      expect(new URL(page.url()).hash).toBe('');
    });
  }
}

test('before the API answers, the Running system row prints the build’s own version, never a blank', async ({
  page,
}) => {
  await page.route('**/api/version', (route) => route.abort());
  await openTheYard(page, '/?view=review');
  await expect(page.locator('#verified [data-mock="verified-version"]')).toHaveText(
    /^\d+\.\d+\.\d+\.\d+$/
  );
});

for (const width of [390, 1440]) {
  test.describe(`a tagged address lands on the section it names, at ${width}`, () => {
    test.beforeEach(async ({ page }) => {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    });

    test('a cold open of the review route with a code and #verified lands on Verified, and still reports the code', async ({
      page,
    }) => {
      const carried: string[] = [];
      page.on('request', (request) => {
        if (`${request.url()} ${request.postData() ?? ''}`.includes('abc123'))
          carried.push(request.url());
      });
      await openTheYard(page, '/?view=review&r=abc123#verified');
      await landsOn(page, '#verified');
      await expect
        .poll(() => carried.filter((url) => url.includes('/api/')).length)
        .toBeGreaterThan(0);
    });

    test('a cold open of the review route at #case-storee lands on that case', async ({ page }) => {
      await openTheYard(page, '/?view=review#case-storee');
      await landsOn(page, '#case-storee');
    });

    test('the home page’s Storee "See how" door lands on that case on the review route', async ({
      page,
    }) => {
      await openTheYard(page, '/');
      await page.getByTestId('review-proof-cycle').locator('[data-mock="tile-door"]').click();
      await expect(page).toHaveURL(/view=review/);
      await landsOn(page, '#case-storee');
    });

    test('a cold open of home at #verified lands on Verified', async ({ page }) => {
      await openTheYard(page, '/#verified');
      await landsOn(page, '#verified');
    });

    test('the review route with no hash stays at the top', async ({ page }) => {
      await openTheYard(page, '/?view=review');
      await expect(page.locator('#verified')).toHaveCount(1);
      await page.waitForTimeout(500);
      expect(await page.evaluate(() => window.scrollY)).toBe(0);
    });
  });
}
