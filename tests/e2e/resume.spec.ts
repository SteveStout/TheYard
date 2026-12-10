import { expect, test } from '@playwright/test';
import { openTheYard } from './app';

// The resume at its own address (ADR: The resume has an address): what a link
// Steve hands out opens, through the page's own origin as a visitor reaches it.
test('/resume serves the locked resume inline, the same bytes as the document the rail links (ADR: The resume has an address)', async ({
  request,
}) => {
  const address = await request.get('/resume?src=linkedin');
  expect(address.status()).toBe(200);
  expect(address.headers()['content-type']).toContain('application/pdf');
  expect(address.headers()['content-disposition']).toContain('inline');
  expect(address.headers()['content-disposition']).toContain('StevenStoutResume_2026-12-11.pdf');
  const document = await request.get('/api/docs/resume');
  expect(Buffer.compare(await address.body(), await document.body())).toBe(0);
});

test('a resume opened through a door is counted on the activity card by its door (ADR: The resume has an address)', async ({
  page,
  request,
}) => {
  const activity = (await (
    await request.get('http://localhost:5210/api/admin/activity?window=7d')
  ).json()) as { doors?: { door: string }[] };
  expect(activity.doors?.map((door) => door.door)).toEqual([
    'application',
    'email',
    'linkedin',
    'post',
    'signature',
    'other',
    'site',
  ]);
  await openTheYard(page, '/?view=admin&card=activity');
  await expect(page.getByTestId('activity-card').getByTestId('activity-doors')).toContainText(
    'Resume opens, by door'
  );
});

// The door page is gone (ADR: The resume has an address, the addendum that ends the door page): a browser that opens /resume
// lands on the review route's first screen, a link code kept, and the PDF stays at /resume?pdf=1.
for (const width of [390, 1440]) {
  test(`at ${width} a browser that opens /resume lands on the review route's first screen (ADR: The resume has an address)`, async ({
    page,
  }) => {
    await page.setViewportSize({ width, height: width > 640 ? 900 : 844 });
    await page.goto('/resume');
    await expect(page).toHaveURL(/\/\?view=review$/);
    await expect(
      page.getByRole('heading', {
        level: 1,
        name: 'Production .NET that stays up. Built with AI, measured on every version.',
      })
    ).toBeVisible();
    const primary = await page.getByTestId('review-proof').boundingBox();
    expect(primary).not.toBeNull();
    expect(primary!.y + primary!.height).toBeLessThanOrEqual(width > 640 ? 900 : 844);
  });
}

test('a tagged link to /resume keeps its code on the review route, and a value that is not a code is dropped (ADR: The resume has an address)', async ({
  page,
}) => {
  // The route holds the code and takes it off the address bar (links.ts), so the landing's own answer is read.
  const kept = await page.goto('/resume?src=linkedin&r=k7f2qa');
  expect(kept!.request().redirectedFrom()?.url()).toMatch(/\/resume\?src=linkedin&r=k7f2qa$/);
  expect(kept!.url()).toMatch(/\/\?view=review&r=k7f2qa$/);
  const dropped = await page.goto('/resume?src=linkedin&r=junk');
  expect(dropped!.url()).toMatch(/\/\?view=review$/);
  await expect(page.getByTestId('review-page')).toBeVisible();
});

test('a browser that opens /resume?pdf=1 gets the PDF (ADR: The resume has an address)', async ({
  page,
}) => {
  const answer = await page.request.get('/resume?pdf=1', {
    headers: { Accept: 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8' },
  });
  expect(answer.status()).toBe(200);
  expect(answer.headers()['content-type']).toContain('application/pdf');
  expect((await answer.body()).subarray(0, 5).toString()).toBe('%PDF-');
});
