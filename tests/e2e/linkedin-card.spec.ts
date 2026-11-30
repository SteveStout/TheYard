import { expect, test } from '@playwright/test';
import { openTheYard } from './app';
import { answerLinkedIn, NOT_CONNECTED, STATES } from './linkedinFake';

// #region linkedin-card
/**
 * The Admin tab's LinkedIn posting card (ADR: LinkedIn posting through the self-serve API) in each of the ten states
 * the mockups draw, at a phone's width and a desk's, against a made-up status and a made-up operator key. Without the
 * key it is the state, the ten readings and one line saying whose connecting is; with it, the state's buttons and
 * the note; back from LinkedIn, the result strip in the page's own words.
 */
const card = '[data-mock=linkedin-card]';

for (const width of [390, 1440]) {
  for (const [name, state] of Object.entries(STATES)) {
    test(`${name} at ${width}: the card as the mockup draws it`, async ({ page }) => {
      await page.setViewportSize({ width, height: 900 });
      await answerLinkedIn(page, state.status);
      const key = state.key ? '&key=made-up-key' : '';
      await openTheYard(page, `/?view=admin&card=linkedin${state.query}${key}`);
      await expect(page.locator(card)).toHaveCount(1);
      await expect(page.locator(`${card} h2`)).toHaveText('LinkedIn posting');
      await expect(page.locator('[data-mock=linkedin-line]')).toHaveText(state.status.line);
      await expect(page.locator('[data-mock=linkedin-facts-row]')).toHaveCount(10);
      await expect(page.locator('[data-mock=linkedin-facts]')).toContainText(
        state.status.facts[0].now
      );
      await expect(page.locator(card)).not.toContainText('\u2014');

      const operator = state.key;
      await expect(page.locator('[data-mock=linkedin-locked]')).toHaveCount(operator ? 0 : 1);
      await expect(page.locator('[data-mock=linkedin-note]')).toHaveCount(operator ? 1 : 0);
      const connect = operator && state.status.state === 'not_connected' ? 1 : 0;
      const reconnect =
        operator && ['connected', 'expiring', 'lapsed'].includes(state.status.state) ? 1 : 0;
      await expect(page.locator('[data-mock=linkedin-connect]')).toHaveCount(connect);
      await expect(page.locator('[data-mock=linkedin-reconnect]')).toHaveCount(reconnect);
      if (operator)
        await expect(page.locator('[data-mock=linkedin-note]')).toHaveText(
          state.status.operator_note
        );

      const strip = page.locator('[data-mock=linkedin-return]');
      await expect(strip).toHaveCount(state.query === '' ? 0 : 1);
      if (name === 'callback-ok') {
        await expect(page.locator('[data-mock=linkedin-return-pill]')).toHaveText('done');
        await expect(page.locator('[data-mock=linkedin-return-line]')).toHaveText(
          'Connected as Steven W. Stout. Good until Thu, Mar 25, 2027.'
        );
        await expect(
          page.locator('[data-mock=linkedin-return-actions] [data-mock=linkedin-ics]')
        ).toHaveCount(1);
      }
      if (name === 'callback-wrongaccount') {
        await expect(page.locator('[data-mock=linkedin-return-pill]')).toHaveText(
          'needs attention'
        );
      }
      if (name === 'callback-error') {
        await expect(page.locator('[data-mock=linkedin-return-line]')).toHaveText(
          'That link was more than 10 minutes old or already used, so nothing changed. Open your reconnect link again.'
        );
      }
      // The table sits under the state line, both on the card's left edge.
      const line = await page.locator('[data-mock=linkedin-state]').boundingBox();
      const table = await page.locator('[data-mock=linkedin-facts]').boundingBox();
      expect(Math.abs(line!.x - table!.x)).toBeLessThanOrEqual(2);
      expect(table!.y).toBeGreaterThan(line!.y);
    });
  }
}

test('Connect LinkedIn sends the made-up key in the header and follows the address it gets', async ({
  page,
}) => {
  const keys = await answerLinkedIn(page, NOT_CONNECTED);
  await openTheYard(page, '/?view=admin&card=linkedin&key=made-up-key');
  await page.locator('[data-mock=linkedin-connect]').click();
  await expect.poll(() => keys).toEqual(['made-up-key']);
  await expect(page).toHaveURL(/linkedin=ok/);
});

test("a refused connect shows the route's own sentence under the buttons", async ({ page }) => {
  await answerLinkedIn(page, NOT_CONNECTED, {
    detail: 'Connect from https://theyard.stevenstout.biz.',
  });
  await openTheYard(page, '/?view=admin&card=linkedin&key=made-up-key');
  await page.locator('[data-mock=linkedin-connect]').click();
  await expect(page.getByTestId('linkedin-refused')).toHaveText(
    'Connect from https://theyard.stevenstout.biz.'
  );
});

test('a made-up ok in the address draws no success while nobody is connected', async ({ page }) => {
  await answerLinkedIn(page, NOT_CONNECTED);
  await openTheYard(page, '/?view=admin&card=linkedin&linkedin=ok');
  await expect(page.locator('[data-mock=linkedin-line]')).toHaveText(NOT_CONNECTED.line);
  await expect(page.locator('[data-mock=linkedin-return]')).toHaveCount(0);
});
// #endregion linkedin-card
