import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { openTheYard, openSection, openWithTheRail } from './app';
import { signIn } from './signIn';
import { answerBlog, made } from './blogFake';
import { CLOUD_RESOURCES } from '../../src/lib/workbench';
import { REACHED_KEY } from '../../src/lib/reviewProgress';

/**
 * The accessibility rules a machine can check (ADR: The accessibility check).
 *
 * This is not an audit. Automated tooling catches a minority of WCAG failures,
 * and the ones it cannot see are the ones about meaning: whether a label says
 * something useful, whether an order makes sense to somebody who cannot see the
 * layout. What it is good at is exactly what a person is bad at, which is
 * checking every element on every view on every run.
 *
 * It is here because it found two real contrast failures on its first run, on
 * the two most visible elements on the page, in a repository that already had a
 * passing contrast test.
 */
// #region axe
// Standard rules only. Best-practice rules outside WCAG are deliberately left
// out: a check that fails on advice rather than on a standard is a check people
// start ignoring, and an ignored check is worse than none.
const TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'];

async function violations(page: Page): Promise<string[]> {
  const results = await new AxeBuilder({ page }).withTags(TAGS).analyze();
  return results.violations.map(
    (v) =>
      `${v.id} (${v.impact}) on ${v.nodes.length} node(s), first: ${v.nodes[0]?.target.join(' ')} :: ` +
      `${v.nodes[0]?.failureSummary?.replace(/\n/g, ' | ')}`
  );
}

// The scans run on whichever workers are free rather than one after the
// other on one worker. Each scan is its own page and its own sign-in, so
// nothing here depends on the scan before it, and together they were the
// suite's longest single file by a factor of three, which made them the
// suite's whole length on four workers (ADR: The five-minute gate).
test.describe.configure({ mode: 'parallel' });

test.describe('WCAG 2.1 AA, on every view', () => {
  // Sixty seconds rather than the file-wide thirty, and only here.
  //
  // Every other test in this repository does one navigation and a handful of
  // assertions, which is what thirty seconds was chosen for. These scan a whole
  // rendered view with axe, and the inventory view is a hundred cards with
  // badges and live countdowns on them. That scan is the slowest single thing
  // in the browser suite, and at thirty seconds it was finishing just inside
  // the budget on a quiet machine and timing out on a busy one, twice in eight
  // full runs. Nothing is being asserted less: the assertion is still zero
  // violations. The scan is being given the time it measurably takes.
  //
  // The per-describe override that used to sit here is gone: the whole suite
  // runs at sixty now, for the same reason and one the load wait needs too.
  //
  // And since the gate runs its two sides at once (ADR: The five-minute gate),
  // sixty was not enough here either: on the morning of 2026-09-09 the phone
  // scan and the open records index each ran past it once, on an 8 GB machine
  // with a gigabyte free while four Chrome workers shared it with xUnit,
  // dotnet format and the SQL build, and every other suite was green each
  // time. Slow is the truth about these scans on that machine, so they are
  // declared slow, which triples their budget. Nothing asserted changes: a
  // scan that hangs still fails, later, and one that finishes still has to
  // find zero violations.
  test.slow();

  test('the inventory', async ({ page }) => {
    await openTheYard(page);
    // The heading is there before the fetch returns. Waiting for a tile is
    // waiting for the hundred cards, their badges and their countdowns, which
    // is where both of the contrast failures were: a scan that ran on the
    // heading alone could have found nothing and reported a clean page (the
    // staff review, 2026-09-03).
    await expect(page.locator('article h3 button').first()).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });
  // #endregion axe

  test('a vehicle', async ({ page }) => {
    await openTheYard(page);
    await page.locator('article h3 button').first().click();
    await expect(page.getByRole('button', { name: 'Back to inventory' })).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  // The workbench shows one card at a time (ADR: The Admin tab, as a product,
  // the addendum on the workbench), so the scan reads three of them: the first
  // card, a chart card with a table, and the card with the most controls.
  test('the admin tab, on the Overview, its first card', async ({ page }) => {
    await openTheYard(page, '/?view=admin');
    await expect(page.getByRole('heading', { name: 'Admin' })).toBeVisible();
    await expect(page.getByTestId('overview-card')).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  test('the admin tab, on the timing card', async ({ page }) => {
    await openTheYard(page, '/?view=admin&card=timing');
    await expect(page.getByTestId('timing-card')).toContainText('Path', { timeout: 30_000 });
    expect(await violations(page)).toEqual([]);
  });

  test('the admin tab, on the activity card', async ({ page }) => {
    await openTheYard(page, '/?view=admin&card=activity');
    await expect(page.getByTestId('activity-graph')).toBeVisible({ timeout: 30_000 });
    expect(await violations(page)).toEqual([]);
  });

  test('the admin tab, on the nightly card with a run history open', async ({ page }) => {
    await openTheYard(page, '/?view=admin&card=nightly');
    const card = page.getByTestId('nightly-card');
    await expect(card.getByTestId('cloud-processes')).toBeVisible({ timeout: 30_000 });
    await card.getByTestId('process-history-AtsSweep').locator('summary').click();
    await expect(card.getByTestId('process-totals-AtsSweep')).toBeVisible({ timeout: 30_000 });
    expect(await violations(page)).toEqual([]);
  });

  test('a document, open', async ({ page }) => {
    await openWithTheRail(page);
    const nav = page.getByRole('navigation', { name: 'Project documents' });
    await openSection(nav, 'About TheYard');
    await nav.getByRole('button', { name: 'Project README' }).click();
    await expect(page.getByRole('dialog')).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  test('the inventory on a phone', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await openTheYard(page);
    await expect(page.locator('article h3 button').first()).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  test('the records index, open', async ({ page }) => {
    await openWithTheRail(page);
    const nav = page.getByRole('navigation', { name: 'Project documents' });
    // Closed, the index's rows are not in the accessibility tree at all, so
    // every other test in this file was scanning a rail with a third of its
    // controls hidden.
    await openSection(nav, 'Decision Records');
    await expect(nav.getByRole('button', { name: 'ADR: Front Door origin' })).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  // The review route (ADR: Ten minutes, seven stops; ADR: The review route gives a reason before it asks): the
  // first screen, the three stops and the tour's cells, then the cells reached with their ticks, at the first screen's
  // two widths.
  for (const [width, height] of [
    [1568, 772],
    [390, 844],
  ]) {
    test(`the review route at ${width}`, async ({ page }) => {
      await page.setViewportSize({ width, height });
      await openTheYard(page, '/?view=review');
      await expect(
        page.getByRole('heading', {
          level: 1,
          name: 'Production .NET that stays up. Built with AI, measured on every version.',
        })
      ).toBeVisible();
      expect(await violations(page)).toEqual([]);
      await page.evaluate((key) => localStorage.setItem(key, '[0,1]'), REACHED_KEY);
      await page.reload();
      await expect(page.getByTestId('review-tour-seen')).toHaveText('2 of 7 seen.');
      expect(await violations(page)).toEqual([]);
    });
  }

  // The Strengths section (ADR-142, the addendum on Strengths): the same ten on home, the review route and About, each
  // scanned with the section drawn, so its gold numbers and its doors are gated on all three pages.
  for (const [name, address] of [
    ['home', '/'],
    ['the review route', '/?view=review'],
    ['About', '/?view=about'],
  ]) {
    test(`the Strengths section on ${name}`, async ({ page }) => {
      await page.setViewportSize({ width: 1440, height: 900 });
      await openTheYard(page, address);
      const section = page.locator('[data-mock="strengths"]');
      await section.scrollIntoViewIfNeeded();
      await expect(section.locator('[data-mock="strength"]')).toHaveCount(10);
      await expect(section).toBeVisible();
      expect(await violations(page)).toEqual([]);
    });
  }

  // The blog's Every post grid (ADR-155's addendum on the grid): its cards, their picture buttons, the progress lines
  // and the Pause slides button at a desk, and on a phone its rows, which hold still and draw no button, on the faked
  // posts so the scan sees nine cards whatever the local store holds.
  for (const width of [1440, 390]) {
    test(`the blog's Every post grid at ${width}`, async ({ page }) => {
      await page.setViewportSize({ width, height: 900 });
      // With the slides moving, so the scan sees the Pause slides button too where the cards are cards.
      await page.emulateMedia({ reducedMotion: 'no-preference' });
      // Not a data-saving browser either, which openTheYard stands in to keep the prefetch off.
      await page.addInitScript(() => {
        (window as unknown as { __yardPrefetch?: boolean }).__yardPrefetch = true;
      });
      await answerBlog(
        page,
        Array.from({ length: 12 }, (_, n) =>
          made(`an-axe-post-${n + 1}`, `A post for the scan ${n + 1}`, 1 + n)
        )
      );
      await openTheYard(page, '/?view=blog');
      const grid = page.locator('[data-mock="every-grid"]');
      await expect(grid.locator('[data-mock="card"]')).toHaveCount(9);
      await grid.scrollIntoViewIfNeeded();
      if (width === 390) await expect(page.locator('[data-mock="pause"]')).toHaveCount(0);
      else await expect(page.locator('[data-mock="pause"]')).toBeVisible();
      expect(await violations(page)).toEqual([]);
    });
  }

  // The Tech stack page (ADR: The stack has a page of its own): the whole table, with the On AWS column's gold pill
  // and its muted twins, so their contrast is gated rather than hoped for.
  test('the tech stack page', async ({ page }) => {
    await openTheYard(page, '/?view=stack');
    await expect(page.locator('[data-mock=stack-aws-pill]').first()).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  test('the account view, signed out', async ({ page }) => {
    await openTheYard(page, '/?view=account');
    await expect(page.getByRole('heading', { name: 'Sign in to bid' })).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  test('the account view, signed in', async ({ page }) => {
    // A different page: an identity block, a sign-out, and a bid list rather
    // than a form. Scanning only the signed-out half would leave the half with
    // the coloured winning and outbid states unchecked.
    const email = await signIn(page);
    await openTheYard(page, '/?view=account');
    await expect(page.getByRole('heading', { name: email })).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });

  test('the phone drawer, open', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await openTheYard(page);
    await page.getByRole('button', { name: 'Menu' }).click();
    await expect(page.getByRole('dialog', { name: 'Menu' })).toBeVisible();
    expect(await violations(page)).toEqual([]);
  });
});

// #region axe-cloud
// Every card under Cloud infrastructure, the plan first, at a desk's width and a phone's, against the same tags and
// the same bar: zero violations. One test a width walks the cards, so a card added to the rail is scanned without a
// line here. The site draws one colour scheme, so there is no dark pass to add.
test.describe('WCAG 2.1 AA, on every Cloud infrastructure card', () => {
  test.slow();
  for (const width of [1280, 375]) {
    test(`every Cloud card at ${width} wide`, async ({ page }) => {
      test.setTimeout(30_000 * (CLOUD_RESOURCES.length + 1));
      await page.setViewportSize({ width, height: width === 375 ? 812 : 900 });
      for (const slug of ['plan', ...CLOUD_RESOURCES]) {
        await openTheYard(page, `/?view=admin&card=${slug}`);
        await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', slug);
        await expect(page.getByTestId('cloud-lead').first()).toBeVisible({ timeout: 30_000 });
        expect([slug, await violations(page)]).toEqual([slug, []]);
      }
    });
  }
});
// #endregion axe-cloud
