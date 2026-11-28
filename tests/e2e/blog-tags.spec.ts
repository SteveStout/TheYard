import { expect, test, type Page, type Route } from '@playwright/test';
import { openTheYard } from './app';

// #region blog-tags
/**
 * The Admin tab's Blog tags card (ADR: Tags and synonyms are data), in both states, against a made-up answer for its
 * routes and a made-up operator key: the real routes and the real key are never touched. Without the key the card is
 * the two tables and one line saying whose the changes are; with it, the two forms. Typing a label that exists loads
 * its row, a save sends the route and the card reads again, and a refusal shows the route's own sentence.
 */
type Tag = {
  key: string;
  label: string;
  kind: 'topic' | 'keyword';
  kind_label: string;
  posts: number;
  found_by: string;
  from: string;
  aliases: string[];
  minimum: number | null;
  case_matters: boolean;
};

const topic = (key: string, label: string, posts: number): Tag => ({
  key,
  label,
  kind: 'topic',
  kind_label: 'Topic',
  posts,
  found_by: 'Saved on a post',
  from: 'Starter list',
  aliases: [],
  minimum: null,
  case_matters: false,
});

const keyword = (key: string, label: string, posts: number, aliases: string[]): Tag => ({
  key,
  label,
  kind: 'keyword',
  kind_label: 'Keyword',
  posts,
  found_by: `${aliases.join(', ')} · 3 or more mentions`,
  from: 'Starter list',
  aliases,
  minimum: null,
  case_matters: false,
});

/** A made-up blog.Tag and blog.SearchSynonym, answered and changed in the test's memory. */
function fakeTags() {
  const tags: Tag[] = [
    topic('ai', 'AI', 5),
    topic('security', 'Security', 3),
    keyword('microsoft', 'Microsoft', 9, ['microsoft', 'msft']),
    keyword('claude', 'Claude', 7, ['claude']),
  ];
  const synonyms = [
    {
      word: 'microsoft',
      terms: ['msft'],
      also_finds: 'msft',
      stand_in_only: false,
      from: 'Starter list',
    },
    {
      word: 'ms',
      terms: ['microsoft'],
      also_finds: 'microsoft (stand-in only)',
      stand_in_only: true,
      from: 'Starter list',
    },
  ];
  const sent: { method: string; url: string; body: unknown; key: string | null }[] = [];
  const report = () => ({
    available: true,
    kept: '',
    count_line: `${tags.length} tags on 22 posts: ${tags.filter((t) => t.kind === 'topic').length} topics, ${tags.filter((t) => t.kind === 'keyword').length} keywords. ${tags.filter((t) => t.from === 'Added as data').length} added as data, ${tags.filter((t) => t.from === 'Starter list').length} from the starter list.`,
    synonyms_line: `${synonyms.length} words widen a search.`,
    tags,
    synonyms,
  });
  const answer = async (page: Page) => {
    await page.route(/\/api\/admin\/blog\/tags(\?.*)?$/, async (route: Route) => {
      const request = route.request();
      if (request.method() === 'GET') return route.fulfill({ json: report() });
      const body = request.postDataJSON() as {
        label: string;
        kind: 'topic' | 'keyword';
        aliases: string[];
      };
      sent.push({
        method: 'POST',
        url: request.url(),
        body,
        key: request.headers()['x-admin-key'] ?? null,
      });
      if (body.label.trim() === '!!') {
        return route.fulfill({
          status: 400,
          json: {
            title: 'The tag could not be kept',
            detail: 'the label is 1 to 60 characters with a letter or a digit in it',
          },
        });
      }
      const row: Tag = {
        ...keyword(
          body.label.toLowerCase().replace(/[^a-z0-9]+/g, '-'),
          body.label,
          1,
          body.aliases
        ),
        kind: body.kind,
        from: 'Added as data',
      };
      const at = tags.findIndex((t) => t.label.toLowerCase() === body.label.toLowerCase());
      if (at >= 0) tags[at] = row;
      else tags.push(row);
      return route.fulfill({ json: { key: row.key, derived: 22 } });
    });
    await page.route(/\/api\/admin\/blog\/synonyms(\/.*)?$/, async (route: Route) => {
      const request = route.request();
      sent.push({
        method: request.method(),
        url: request.url(),
        body: request.postDataJSON(),
        key: request.headers()['x-admin-key'] ?? null,
      });
      return route.fulfill({ json: { word: 'win11', derived: 22 } });
    });
  };
  return { answer, sent };
}

test('without the key the card is the two tables and says whose the changes are', async ({
  page,
}) => {
  const fake = fakeTags();
  await fake.answer(page);
  await openTheYard(page, '/?view=admin&card=blogtags');
  const card = page.locator('[data-mock=tags-card]');
  await expect(card.locator('h2')).toHaveText('Blog tags');
  await expect(page.locator('[data-mock=tags-count]')).toHaveText(
    '4 tags on 22 posts: 2 topics, 2 keywords. 0 added as data, 4 from the starter list.'
  );
  await expect(page.locator('[data-mock=tags-table-row]')).toHaveCount(4);
  await expect(page.locator('[data-mock=synonyms-table-row]')).toHaveCount(2);
  await expect(page.locator('[data-mock=tags-locked]')).toContainText("operator's key");
  await expect(page.locator('[data-mock=tag-form]')).toHaveCount(0);
  await expect(page.locator('[data-mock=synonym-form]')).toHaveCount(0);
  await expect(page.locator('[data-mock=rail-blogtags]')).toHaveAttribute('aria-current', 'page');
  expect(fake.sent).toEqual([]);
});

test('with the key, a label that exists loads its row, a save sends the route and the card reads again', async ({
  page,
}) => {
  const fake = fakeTags();
  await fake.answer(page);
  await openTheYard(page, '/?view=admin&card=blogtags&key=made-up-key');
  await expect(page.locator('[data-mock=tags-locked]')).toHaveCount(0);
  await page.locator('[data-mock=tag-label]').fill('claude');
  await expect(page.locator('[data-mock=tag-kind]')).toHaveValue('keyword');
  await expect(page.locator('[data-mock=tag-aliases]')).toHaveValue('claude');
  await expect(page.locator('[data-mock=tag-after]')).toHaveValue('microsoft');

  await page.locator('[data-mock=tag-label]').fill('Windows 11');
  await page.locator('[data-mock=tag-kind]').selectOption('keyword');
  await page.locator('[data-mock=tag-aliases]').fill('windows 11');
  await page.locator('[data-mock=tag-minimum]').fill('3');
  await page.locator('[data-mock=tag-after]').selectOption('microsoft');
  await page.locator('[data-mock=tag-save]').click();
  await expect(page.locator('[data-mock=tags-table]')).toContainText('Windows 11');
  await expect(page.locator('[data-mock=tags-table]')).toContainText('Added as data');
  expect(fake.sent[0]).toMatchObject({
    method: 'POST',
    key: 'made-up-key',
    body: {
      label: 'Windows 11',
      kind: 'keyword',
      aliases: ['windows 11'],
      minimum: 3,
      after: 'microsoft',
    },
  });

  await page.locator('[data-mock=synonym-word]').fill('ms');
  await expect(page.locator('[data-mock=synonym-terms]')).toHaveValue('microsoft');
  await expect(page.locator('[data-mock=synonym-standin]')).toBeChecked();
  await page.locator('[data-mock=synonym-word]').fill('win11');
  await page.locator('[data-mock=synonym-terms]').fill('windows 11');
  await page.locator('[data-mock=synonym-save]').click();
  await expect.poll(() => fake.sent.length).toBe(2);
  expect(fake.sent[1]).toMatchObject({
    body: { word: 'win11', terms: ['windows 11'], stand_in_only: true },
  });
});

test("a refused tag shows the route's own sentence under the form", async ({ page }) => {
  const fake = fakeTags();
  await fake.answer(page);
  await openTheYard(page, '/?view=admin&card=blogtags&key=made-up-key');
  await page.locator('[data-mock=tag-label]').fill('!!');
  await page.locator('[data-mock=tag-save]').click();
  await expect(page.getByTestId('tag-refused')).toHaveText(
    'the label is 1 to 60 characters with a letter or a digit in it'
  );
});
// #endregion blog-tags
