import { createElement } from 'react';
import { renderToString } from 'react-dom/server.edge';
import { describe, expect, it } from 'vitest';
import { late, loadLateViews, loadLateViewsFor, StackPage } from './lateViews';

/** The late views' code is transformed cold on the first fetch, which takes seconds on a busy machine. */
const COLD = 60_000;

describe('the views fetched apart', () => {
  it('fetch nothing ahead for home, the blog, the list or Admin, so those draw at once', () => {
    for (const search of [
      '',
      '?view=blog',
      '?view=blog&post=solid-in-five-real-files',
      '?make=Ford',
      '?view=admin',
    ])
      expect(loadLateViewsFor(search), search).toBeNull();
  });

  // Before the test below fetches them all: a mount that starts before its code holds the screen and starts the fetch.
  it(
    'hold a screen high while on their way, and the next mount draws the view itself',
    async () => {
      const before = renderToString(createElement(StackPage));
      expect(before).toContain('data-testid="view-hold"');
      expect(before).not.toContain('data-testid="stack-page"');
      await StackPage.load();
      const after = renderToString(createElement(StackPage));
      expect(after).toContain('data-testid="stack-page"');
      expect(after).not.toContain('view-hold');
    },
    COLD
  );

  it('fetch a view once however many ask for it', async () => {
    let fetches = 0;
    const View = late(async () => {
      fetches += 1;
      return () => createElement('p', null, 'arrived');
    });
    await Promise.all([View.load(), View.load(), View.load()]);
    expect(fetches).toBe(1);
    expect(renderToString(createElement(View))).toBe('<p>arrived</p>');
  });

  it('fetch again after a fetch that failed, as the next open would', async () => {
    let fetches = 0;
    const View = late(async () => {
      fetches += 1;
      if (fetches === 1) throw new Error('the connection dropped');
      return () => createElement('p', null, 'arrived');
    });
    await expect(View.load()).rejects.toThrow('the connection dropped');
    expect(renderToString(createElement(View))).toContain('view-hold');
    await expect(View.load()).resolves.toBeUndefined();
    expect(fetches).toBe(2);
    expect(renderToString(createElement(View))).toBe('<p>arrived</p>');
  });

  it(
    'fetch ahead the view an address opens on, before the browser draws it',
    async () => {
      for (const search of [
        '?view=review',
        '?view=recommendations',
        '?view=stack',
        '?view=about',
        '?doc=author',
        '?view=account',
        '?vehicle=4e3cd74f-bb88-4efe-b234-bcb2f7474b40',
      ]) {
        const waiting = loadLateViewsFor(search);
        expect(waiting, search).not.toBeNull();
        await expect(waiting).resolves.toBeUndefined();
      }
    },
    COLD
  );

  it(
    'draw in place once fetched, so a page drawn on the server is the page the browser takes over',
    async () => {
      await loadLateViews();
      const drawn = renderToString(createElement(StackPage));
      expect(drawn).toContain('data-testid="stack-page"');
      expect(drawn).not.toContain('view-hold');
    },
    COLD
  );
});
