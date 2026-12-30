import { expect, test } from '@playwright/test';
import { openTheYard } from './app';

// #region box-live
/**
 * The box's card (ADR: The box reports itself, the addendum on the live panels): it opens from its address in
 * the one frame with its four live panels above the chart; where no agent posts, as on the gate's runner, the
 * panels say so in blue; the panels ask for the ring every two seconds while the card is open, and not at all
 * while the tab is hidden.
 */
test('the box card draws its four live panels and polls the ring only while the tab is in view', async ({
  page,
}) => {
  const asked: number[] = [];
  page.on('request', (request) => {
    if (request.url().includes('/api/admin/cloud/box/live')) asked.push(Date.now());
  });
  await openTheYard(page, '/?view=admin&card=box');
  await expect(page.getByTestId('bench-open')).toHaveAttribute('data-card', 'box');
  const card = page.getByTestId('box-card');
  await expect(card.getByTestId('cloud-dial-left')).toBeVisible({ timeout: 30_000 });
  for (const key of ['cores', 'memory', 'network', 'gpus']) {
    await expect(card.getByTestId(`box-live-${key}`)).toBeVisible();
    await expect(card.getByTestId(`box-live-${key}`).getByRole('img')).toHaveAttribute(
      'aria-label',
      /the last 60 seconds/
    );
  }
  await expect(card.getByTestId('box-live-stale')).toContainText('no live sample');
  // The disks at the front (the addendum on the disks at the front): a dial a drive above the processor, and their day
  // among the live panels after the memory; with no agent posting, both wait in blue and never read fine.
  const disks = card.locator('[data-mock="disk-dials"]');
  await expect(disks.getByTestId('cloud-dial-disk-root')).toHaveAttribute('data-tone', 'info');
  await expect(disks.getByTestId('cloud-dial-disk-media')).toHaveAttribute('data-tone', 'info');
  await expect(card.getByTestId('box-live').locator('figure').nth(2)).toHaveAttribute(
    'data-testid',
    'box-live-disks'
  );
  await expect(card.getByTestId('cloud-rows').locator('[data-tone]')).toHaveCount(8);
  // The temperatures (the addendum on the temperatures on dials and in the chart): three dials in degrees after the
  // processor and memory, each waiting in gray with no agent posting, and three panels after the GPU loads, each saying
  // when its history starts; nine panels in all.
  const temps = card.locator('[data-mock="temp-dials"]');
  await expect(temps.locator('h3')).toHaveText([
    'CPU temperature',
    'Hot GPU (bottom)',
    'Steady GPU (top)',
  ]);
  for (const key of ['cpu', 'gpu-hot', 'gpu-steady']) {
    const dial = temps.getByTestId(`cloud-dial-temp-${key}`);
    await expect(dial).toHaveAttribute('data-tone', 'info');
    await expect(dial.getByTestId('dial-big')).toHaveText('not read');
    await expect(dial.getByTestId('dial-evidence')).toContainText('Not read: waiting for the box');
  }
  const chart = card.getByTestId('cloud-chart');
  await expect(chart.getByTestId('cloud-panel')).toHaveCount(9);
  await expect(chart.locator('[data-mock="temp-chart-cpu"]')).toContainText(
    "history starts with the box's first snapshot"
  );
  for (const key of ['gpu-hot', 'gpu-steady']) {
    await expect(chart.locator(`[data-mock="temp-chart-${key}"]`)).toContainText(
      'history starts with the next kept minute'
    );
  }
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(temps.getByTestId('cloud-dial-temp-cpu')).toBeVisible();
  expect(
    await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth),
    'sideways scroll at 390'
  ).toBeLessThanOrEqual(0);
  // Five live tiles, no size tile (the addendum on the size tile folded into the labels): the network right after the
  // percent tile, whose key names each drive, and every tile's key is the one series key, a chip a series.
  await expect(card.getByTestId('box-live').locator(':scope > div > figure')).toHaveCount(5);
  await expect(card.getByTestId('box-live').locator('figure').nth(3)).toHaveAttribute(
    'data-testid',
    'box-live-network'
  );
  await expect(card.locator('[data-mock="disk-size-tile"]')).toHaveCount(0);
  await expect(
    card.getByTestId('box-live-disks').locator('[data-mock="series-key"] li')
  ).toHaveCount(2);
  await expect(
    card
      .getByTestId('box-live-memory')
      .locator('[data-mock="series-key"] [data-mock="series-swatch"]')
  ).toHaveCount(2);

  // Visible: about three reads in six seconds, at one every two.
  const from = asked.length;
  await page.waitForTimeout(6_000);
  const visible = asked.length - from;
  expect(visible, 'reads in six seconds with the tab in view').toBeGreaterThanOrEqual(2);
  expect(visible, 'reads in six seconds with the tab in view').toBeLessThanOrEqual(4);

  // Hidden: none.
  await page.evaluate(() => {
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'hidden' });
    document.dispatchEvent(new Event('visibilitychange'));
  });
  const hiddenFrom = asked.length;
  await page.waitForTimeout(5_000);
  expect(asked.length - hiddenFrom, 'reads while the tab is hidden').toBe(0);
});
// #endregion box-live
