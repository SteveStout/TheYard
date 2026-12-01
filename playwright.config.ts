import { defineConfig } from '@playwright/test';

/**
 * End-to-end smokes against the real stack. Playwright launches both servers
 * itself (and reuses ones already running, so `npm run test:e2e` works while
 * you're developing). Uses the locally installed Chrome; in CI, install the
 * chrome channel first: npx playwright install --with-deps chrome
 */
export default defineConfig({
  testDir: 'tests/e2e',
  // #region forbid-only
  // A committed `test.only` runs one spec and reports a green suite, which
  // is the most expensive kind of broken window: the check still passes,
  // louder than before, while checking almost nothing. Locally it stays
  // allowed, because focusing one test is how you debug one test.
  forbidOnly: !!process.env.CI,
  // #endregion forbid-only
  // #region timeout
  // Sixty, not Playwright's thirty. A spec here is a walk through a real
  // application against a real API, and the first thing every one of them does
  // is wait for a cold start through openTheYard. Thirty seconds left that
  // helper unable to spend the budget it was written to give, which is how a
  // load failure kept arriving under the name of whatever test went first. The
  // accessibility scans had already been raised to sixty for the same reason.
  timeout: 60_000,
  // Fifteen seconds for an expect rather than the default five. A green run is
  // no slower, an assertion returns the moment its element appears; only a
  // failing one waits longer, under the sixty-second test budget above. Set
  // 2026-09-14 after three takes went red on six different five-second waits
  // over hashing round trips on a busy machine (ADR: The five-minute gate).
  expect: { timeout: 15_000 },
  // #endregion timeout
  fullyParallel: false,
  // #region reporters
  // A list on the console and an HTML report on disk.
  //
  // The HTML report is the reason this line exists. CI has an upload-artifact
  // step for `playwright-report/` and it has never uploaded anything, because
  // without an html reporter that directory is never written: every failing run
  // said "No files were found with the provided path". A failure on a runner
  // nobody can log into is only useful if it leaves evidence behind, and this
  // is the evidence.
  reporter: [['list'], ['html', { open: 'never' }]],
  // #endregion reporters
  // #region warm-up
  // The first navigation of a run pays for Vite compiling the module graph,
  // which is bounded by the navigation timeout and cannot be widened by an
  // assertion budget. Paid once here, with retries, where being slow is
  // expected. Waiting for the first inventory query is a separate job and
  // belongs to openTheYard in tests/e2e/app.ts, which every spec navigates
  // through.
  globalSetup: './tests/e2e/warm-up.ts',
  // #endregion warm-up
  use: {
    baseURL: 'http://localhost:5173',
    channel: 'chrome',
    // #region reduced-motion
    // Every page is opened as a reader who asked for less motion, so the
    // ribbon ground (ADR: The glass look, the addendum on the ribbon ground)
    // stands still. Measured 2026-09-21: headless Chrome draws the moving
    // ground in software, the approved drawing took a whole core per open
    // page, and with the ribbons moving the gate's browser pass went from
    // 4.4 to 13.9 minutes and timed out. Since 1.0.0.180 the
    // ribbons do not move for anybody, and glass.spec.ts checks that they
    // stand still for every reader.
    reducedMotion: 'reduce',
    // #endregion reduced-motion
  },
  // #region web-servers
  // Playwright starts both servers itself, so `npm run test:e2e` needs nothing
  // running first, and reuses ones already up, so it also works mid-development.
  // Each server is considered ready when a real URL answers, not after a sleep.
  webServer: [
    {
      // The ship gate has just built the API, so it says so and the server
      // starts without building it again, ten seconds twice per gate
      // (ADR: The five-minute gate). Everywhere else the build is wanted.
      command: process.env.YARD_API_PREBUILT
        ? 'dotnet run --no-build --project api/TheYard.Api'
        : 'npm run api',
      // The simulated room waits twenty seconds before answering a bid
      // (ADR-027). Zero here so the outbid test watches a lead change hands
      // instead of watching a clock. Nothing else sets this.
      // And a key for the visitor rows on the Admin tab, so the browser
      // suite can prove the table exists behind it and nowhere else
      // (ADR: Site activity, and the line an address does not cross).
      env: {
        Market__GraceSeconds: '0',
        Admin__Key: 'e2e-admin-key',
        Admin__VisitorRows: 'true',
        Logs__DrainSeconds: '2',
        // The Foreman's one golden night, with no network (ADR: The Foreman gets a model).
        Foreman__Mode: 'recorded',
      },
      url: 'http://localhost:5210/api/facets',
      reuseExistingServer: true,
      timeout: 120_000,
    },
    {
      // The ship gate has just run vite build, so it serves that bundle with
      // vite preview: one script and one sheet per page instead of Vite
      // compiling and serving the module graph file by file to every page the
      // suite opens (ADR: The five-minute gate). Everywhere else, the dev server.
      command: process.env.YARD_WEB_PREVIEW
        ? 'npx vite preview --port 5173 --strictPort'
        : 'npm run dev',
      url: 'http://localhost:5173',
      reuseExistingServer: true,
      timeout: 120_000,
    },
    // The rendering service (ADR: A rendering service beside the API), when its build is made
    // (npm run build:render) and asked for: in front of the built site above, which stands in for
    // the API it reads and for the edge, so a page it draws is taken over by the bundle that site
    // serves. drawn.spec.ts opens it on 5220 and skips those pages when it is not running.
    ...(process.env.YARD_RENDER
      ? [
          {
            command: 'node render/server.mjs',
            env: {
              PORT: '5220',
              YARD_SITES: 'sql=http://localhost:5173',
              YARD_PASS_ORIGIN: 'http://localhost:5173',
              // The suite's machine runs four browsers, the API and the site at once, and a list read
              // there can pass the live deadline; the pages here are drawn with every read in.
              YARD_DEADLINE_MS: '20000',
            },
            url: 'http://localhost:5220/readyz',
            reuseExistingServer: true,
            timeout: 120_000,
          },
        ]
      : []),
  ],
  // #endregion web-servers
});
