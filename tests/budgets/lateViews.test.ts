import { describe, expect, it } from 'vitest';

// It lives outside src for byteBudgets.test.ts's reason: it reads the build's output, which a file under src may not.

// The blog route's scripts are held to 150 KB in brotli by tests/e2e/blog-budgets.spec.ts, and the code every route
// runs grows with each version (gate run 52451852900 went red at 153622 bytes). Six views the blog never draws are
// fetched apart (src/app/lateViews.tsx), and this holds where the line falls on the built site: the blog route's
// first load is one script, at least 5 KB inside the budget; each late view is a chunk of its own that the first load
// does not import; and their rules stay in the one entry stylesheet a drawn page paints from. Like byteBudgets.test.ts,
// a machine that has not built says so and is not judged; the gate's node job builds before Vitest.
const files = import.meta.glob(['../../dist/index.html', '../../dist/assets/*.{js,css}'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;
const html = files['../../dist/index.html'];
const KB = 1024;
const LATE = [
  'ReviewPage',
  'RecommendationsPage',
  'StackPage',
  'AboutPage',
  'AccountPanel',
  'VehicleDetail',
];

/** The scripts the page asks for up front: what index.html names, and every chunk those import by name, followed. */
function firstScripts(page: string): string[] {
  const seen = new Set<string>();
  const queue = [...page.matchAll(/(?:src|href)="\/assets\/([^"]+\.js)"/g)].map((m) => m[1]);
  for (let name = queue.shift(); name !== undefined; name = queue.shift()) {
    if (seen.has(name)) continue;
    seen.add(name);
    const code = files[`../../dist/assets/${name}`] ?? '';
    for (const m of code.matchAll(/(?:from|import)\s*"\.\/([^"]+\.js)"/g)) queue.push(m[1]);
  }
  return [...seen];
}

/** The bytes brotli sends for a text at quality 11, as the spec counts them; zlib is read by a name in a variable, since
 *  this project carries no @types/node (vite.config.ts does the same for node:fs). */
async function brotli(text: string): Promise<number> {
  const name = 'node:zlib';
  const zlib = (await import(/* @vite-ignore */ name)) as {
    brotliCompressSync(body: Uint8Array, options: object): { length: number };
    constants: { BROTLI_PARAM_QUALITY: number };
  };
  return zlib.brotliCompressSync(new TextEncoder().encode(text), {
    params: { [zlib.constants.BROTLI_PARAM_QUALITY]: 11 },
  }).length;
}

describe('the views the blog never draws are fetched apart, and the blog route keeps 5 KB of room', () => {
  it('follows a first load through the chunks it imports by name', () => {
    const page = '<script type="module" src="/assets/index-a.js"></script>';
    expect(firstScripts(page)).toEqual(['index-a.js']);
  });

  it.skipIf(html === undefined)(
    'asks for one script up front, at least 5 KB inside the 150 KB budget',
    async () => {
      const scripts = firstScripts(html);
      expect(scripts, 'the first load is one script').toHaveLength(1);
      let total = 0;
      for (const name of scripts) total += await brotli(files[`../../dist/assets/${name}`]);
      expect(total, `the blog route's scripts are ${total} bytes in brotli`).toBeLessThanOrEqual(
        145 * KB
      );
    }
  );

  it.skipIf(html === undefined)(
    'builds each late view as a chunk of its own, outside the first load',
    () => {
      const first = firstScripts(html);
      for (const view of LATE) {
        const chunk = Object.keys(files).find((path) =>
          new RegExp(`/assets/${view}-[^/]+\\.js$`).test(path)
        );
        expect(chunk, `${view} has a chunk of its own`).toBeDefined();
        expect(first, `${view} is not in the first load`).not.toContain(chunk!.split('/').pop());
      }
    }
  );

  it.skipIf(html === undefined)(
    "keeps every late view's rules in the one stylesheet a drawn page paints from",
    () => {
      expect([...html.matchAll(/rel="stylesheet"[^>]*href="\/assets\/[^"]+\.css"/g)]).toHaveLength(
        1
      );
      const apart = Object.keys(files).filter((path) =>
        LATE.some((view) => new RegExp(`/assets/${view}-[^/]+\\.css$`).test(path))
      );
      expect(apart, 'a late view with a stylesheet of its own').toEqual([]);
    }
  );
});
