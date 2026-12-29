/// <reference types="vitest/config" />
import { build, defineConfig, type Plugin } from 'vite';
import react from '@vitejs/plugin-react';
import { releaseFacts } from './src/lib/releaseFacts.ts';

// #region font-preload
// The type file (IBM Plex Sans since 1.0.3.19, one variable file for its four
// weights; the four Poppins files before it) is named in src/styles/fonts.css,
// which the browser only reads after it has fetched the stylesheet, so on a
// cold visit the type is discovered one round trip late: measured on the live
// sites on 2026-09-22, the Poppins files started about 150 ms after the CSS and
// each took another 140 to 165 ms. A preload link in the head starts it with
// the stylesheet instead. It is 29 KB and every weight in it paints on the
// first screen (body, medium, semibold and bold), so none of this is
// speculative.
//
// The name is read from the build's own output rather than written here,
// because Vite hashes it. The dev server has no bundle, so there the source
// path is what the page asks for; it is written out rather than read off the
// disk because this project carries no @types/node and is not adding it for
// one string. A drift between this and the file is caught by fonts.spec.ts,
// which counts the links and reads the face the page actually painted with.
const FACES = ['ibm-plex-sans-latin'];

function preloadTheFonts(): Plugin {
  return {
    name: 'theyard-preload-fonts',
    transformIndexHtml: {
      order: 'post',
      handler(html, context) {
        const built = Object.keys(context.bundle ?? {}).filter((file: string) =>
          file.endsWith('.woff2')
        );
        const hrefs: string[] =
          built.length > 0
            ? built.map((file: string) => `/${file}`)
            : FACES.map((face) => `/src/assets/fonts/${face}.woff2`);
        return {
          html,
          tags: hrefs.sort().map((href) => ({
            tag: 'link',
            attrs: { rel: 'preload', as: 'font', type: 'font/woff2', href, crossorigin: '' },
            injectTo: 'head-prepend' as const,
          })),
        };
      },
    },
  };
}
// #endregion font-preload

// #region draw-the-landing-page
// The landing page drawn to HTML when the site is built (ADR: The landing page
// rendered at build time, server rendering as the goal). Until this, the HTML a
// browser received was an empty frame, and a phone showed nothing until the
// script had arrived and run. Now the bare address arrives with the landing page
// already in #root, so the browser paints it as soon as the stylesheet is in,
// and src/app/mount.tsx takes it over with hydrateRoot rather than drawing it
// again from nothing.
//
// How: before the bundler starts on the site, a server-side build of
// src/app/drawLanding.tsx is made in memory from the same sources and the same
// stylesheet rules, so every class name it writes is the class name the
// browser's bundle uses. Everything it needs is bundled into one module (React's
// edge renderer included, so it reads no file and no Node API), that module
// is run once, and the markup it returns is written into the page when the page
// is written. It runs first, and not from inside the bundler's own hooks,
// because a second build started from inside the first one never finished. A
// draw that takes longer than a minute fails the build rather than holding it.
// Nothing is written to disk but index.html, and the API serves that file as it
// serves every other: it knows nothing about how it was made.
//
// The development server has no bundle, so there the page stays empty and the
// browser draws everything, as before.
const DRAW_TIMEOUT_MS = 60_000;
// The timer functions, as Node gives them; this config is typed without Node's types (see font-preload above).
const timers = globalThis as unknown as {
  setTimeout: (run: () => void, ms: number) => unknown;
  clearTimeout: (id: unknown) => void;
};

async function drawLandingMarkup(root: string): Promise<string> {
  const built = await build({
    configFile: false,
    root,
    logLevel: 'warn',
    plugins: [react(), carryTheReleaseFacts(), carryTheLateViewStyles()],
    ssr: { noExternal: true },
    build: {
      ssr: 'src/app/drawLanding.tsx',
      write: false,
      minify: false,
      rolldownOptions: { output: { codeSplitting: false } },
    },
  });
  const outputs = Array.isArray(built) ? built : 'output' in built ? [built] : [];
  const entry = outputs
    .flatMap((output) => output.output)
    .find((chunk) => chunk.type === 'chunk' && chunk.isEntry);
  if (!entry || entry.type !== 'chunk') {
    throw new Error('The landing page was not built for drawing');
  }
  const drawing: { drawLanding: () => string } = await import(
    /* @vite-ignore */ `data:text/javascript;charset=utf-8,${encodeURIComponent(entry.code)}`
  );
  return drawing.drawLanding();
}

function drawTheLandingPage(): Plugin {
  let markup = '';
  return {
    name: 'theyard-draw-the-landing-page',
    apply: 'build',
    async configResolved(config) {
      // A build of the server-side module itself carries the ssr flag: nothing to draw there.
      if (config.build.ssr) return;
      let timer: unknown;
      const late = new Promise<never>((_, reject) => {
        timer = timers.setTimeout(
          () => reject(new Error('Drawing the landing page took over a minute')),
          DRAW_TIMEOUT_MS
        );
      });
      try {
        markup = await Promise.race([drawLandingMarkup(config.root), late]);
      } finally {
        timers.clearTimeout(timer);
      }
    },
    transformIndexHtml: {
      order: 'post',
      handler(html, context) {
        // Only the built page; the development server draws in the browser.
        if (!context.bundle) return html;
        const empty = '<div id="root"></div>';
        if (!html.includes(empty)) throw new Error('index.html has no empty #root to draw into');
        return html.replace(empty, `<div id="root" data-drawn="landing">${markup}</div>`);
      },
    },
  };
}
// #endregion draw-the-landing-page

// #region release-facts
// The landing's releases of the last seven days and the header badge's CodeRabbit chip are read from the
// repository's own records when the site is built, so the first paint carries them and the bundle does not carry
// the files (ADR-132): the changelog's dated lines as a count a day, the newest row of
// data/coderabbit-findings.json, the gate run in data/test-results.json and the newest row of data/gate-reds.json.
// src/lib/releaseFacts.ts does the reading; this only hands it the texts. The
// file reader is imported by a name held in a variable because this project carries no @types/node.
const RELEASE_FACTS = 'virtual:release-facts';

function carryTheReleaseFacts(): Plugin {
  let root = '';
  return {
    name: 'theyard-release-facts',
    configResolved(config) {
      root = config.root;
    },
    resolveId(id) {
      return id === RELEASE_FACTS ? `\0${RELEASE_FACTS}` : null;
    },
    async load(id) {
      if (id !== `\0${RELEASE_FACTS}`) return null;
      const reader = 'node:fs';
      const fs = (await import(/* @vite-ignore */ reader)) as {
        readFileSync(path: string, encoding: 'utf8'): string;
      };
      const changelog = `${root}/docs/CHANGELOG.md`;
      const findings = `${root}/data/coderabbit-findings.json`;
      const history = `${root}/data/quality-history.json`;
      const hooks = `${root}/data/hooks.json`;
      const results = `${root}/data/test-results.json`;
      const reds = `${root}/data/gate-reds.json`;
      for (const file of [changelog, findings, history, hooks, results, reds])
        this.addWatchFile(file);
      // The numbers the hooks chart, so the build carries their lines and no page carries the whole history.
      const charted = (
        JSON.parse(fs.readFileSync(hooks, 'utf8')) as {
          hooks: { chart: { number: string } | null }[];
        }
      ).hooks.flatMap((hook) => (hook.chart ? [hook.chart.number] : []));
      // The run id and the gate's reds are G5's (scripts/gate_feed.sh); a tree that has not written them yet has none.
      const optional = (file: string, empty: unknown) => {
        try {
          return JSON.parse(fs.readFileSync(file, 'utf8')) as unknown;
        } catch {
          return empty;
        }
      };
      const facts = releaseFacts(
        fs.readFileSync(changelog, 'utf8'),
        JSON.parse(fs.readFileSync(findings, 'utf8')),
        new Date(),
        JSON.parse(fs.readFileSync(history, 'utf8')),
        charted,
        optional(results, {}) as Parameters<typeof releaseFacts>[5],
        optional(reds, { rows: [] }) as Parameters<typeof releaseFacts>[6]
      );
      return `export default ${JSON.stringify(facts)};`;
    },
  };
}
// #endregion release-facts

// #region late-view-styles
// The views src/app/lateViews.tsx fetches apart leave the chunk every route loads, but their stylesheets stay in the
// site's one entry stylesheet, in the order they always had: a page the rendering service drew is painted from that
// sheet before any script runs, so a view's rules arriving with its script would show it unstyled first. App.tsx
// imports virtual:late-styles/<section>/<Name> where it imported the view, and on the browser's build this answers with
// an import of every stylesheet the view's own imports reach, depth first in import order, the order the bundler
// writes them in; a stylesheet already in the sheet stays where it was. Behind a dynamic import is the view's own late
// code (PathBar's), as it was. Everywhere else (the dev server, the tests, the server builds) it is empty: those load
// a view's styles with its code, as they always did.
const LATE_STYLES = 'virtual:late-styles/';

function carryTheLateViewStyles(): Plugin {
  let root = '';
  let browserBuild = false;
  return {
    name: 'theyard-late-view-styles',
    configResolved(config) {
      root = config.root;
      browserBuild = config.command === 'build' && !config.build.ssr;
    },
    resolveId(id) {
      return id.startsWith(LATE_STYLES) ? `\0${id}` : null;
    },
    async load(id) {
      if (!id.startsWith(`\0${LATE_STYLES}`)) return null;
      if (!browserBuild) return '';
      const view = await this.resolve(
        `${root}/src/components/${id.slice(LATE_STYLES.length + 1)}/index.ts`
      );
      if (!view) throw new Error(`${id} names no component folder`);
      const seen = new Set<string>();
      const sheets: string[] = [];
      const walk = async (module: string): Promise<void> => {
        if (seen.has(module)) return;
        seen.add(module);
        // A sheet read as text (?raw, ?inline) styles nothing; only a sheet imported as a sheet is the view's.
        if (/\.css$/.test(module)) {
          sheets.push(module);
          return;
        }
        if (module.startsWith('\0') || module.includes('/node_modules/') || module.includes('?'))
          return;
        const info = await this.load({ id: module, resolveDependencies: true });
        for (const imported of info.importedIds) await walk(imported);
      };
      await walk(view.id);
      // A CSS module is free of side effects to the bundler, so an import that used nothing of it would be dropped and
      // its rules would go with the view's code after all: its class names are kept on a list nothing reads.
      const modules = sheets.flatMap((sheet, n) =>
        sheet.endsWith('.module.css') ? [`s${n}`] : []
      );
      return [
        ...sheets.map((sheet, n) =>
          sheet.endsWith('.module.css')
            ? `import s${n} from ${JSON.stringify(sheet)};`
            : `import ${JSON.stringify(sheet)};`
        ),
        `(globalThis.__yardLateSheets ??= []).push(${modules.join(', ')});`,
      ].join('\n');
    },
  };
}
// #endregion late-view-styles

// #region dev-server
// The .NET API (api/) owns /api: data and vehicle photos. Proxying keeps the
// browser same-origin, so the API needs no CORS configuration. The preview
// server needs the same proxy or `npm run preview` breaks.
const apiProxy = {
  '/api': 'http://localhost:5210',
  // The page about him is the API's too (Features/Docs/AboutPage.cs), outside /api: exactly /about with or without its
  // query, the shape /review uses, so its drawings in public/ (/about-lead.svg, /about-birdhouse.svg) stay this server's.
  '^/about(\\?.*)?$': 'http://localhost:5210',
  // The blog's pictures are the API's too (BlogImageEndpoints.cs), served from the site's own address.
  '/blog/images': 'http://localhost:5210',
  // And the resume at its own address (ResumeDoor.cs), exactly /resume with or without its query.
  '^/resume(\\?.*)?$': 'http://localhost:5210',
  // And the two crawler files the blog writes from its store (BlogSitemap.cs, LlmsText.cs).
  '^/sitemap-blog\\.xml$': 'http://localhost:5210',
  // And the main sitemap, which is public/sitemap.xml with every post added by the API (BlogSitemap.cs).
  '^/sitemap\\.xml$': 'http://localhost:5210',
  '^/llms\\.txt$': 'http://localhost:5210',
  // And the review route's short door (DocumentationEndpoints.cs), a redirect to /?view=review.
  '^/review(\\?.*)?$': 'http://localhost:5210',
  // And the recommendations page's short door, the same shape.
  '^/recommendations(\\?.*)?$': 'http://localhost:5210',
};

export default defineConfig({
  plugins: [
    react(),
    preloadTheFonts(),
    drawTheLandingPage(),
    carryTheReleaseFacts(),
    carryTheLateViewStyles(),
  ],
  server: {
    proxy: apiProxy,
    // Keep Vite's file watcher out of the .NET build output, because dotnet holds
    // locks on those files, which crashes the watcher on Windows (EBUSY).
    watch: {
      ignored: ['**/api/**'],
    },
  },
  preview: {
    proxy: apiProxy,
  },
  // #endregion dev-server
  // Every module the first load runs is written into one script, so the bundler cuts no small shared chunks out of it
  // when a late view (src/app/lateViews.tsx) uses the same code: one file compresses better than twenty, and only what
  // a late view alone draws leaves it (tests/budgets/lateViews.test.ts holds where the line falls).
  build: {
    rolldownOptions: {
      output: { codeSplitting: { groups: [{ name: 'index', tags: ['$initial'] }] } },
    },
  },
  // #region unit-tests
  // Vitest reads its settings from the same file as the dev server, which is
  // why there is no vitest.config.ts. The include pattern keeps it to the unit
  // tests, and the one CSS entry exists because Vitest blanks CSS imports it
  // is not told to process, which would leave the palette test with nothing to
  // measure.
  test: {
    // Unit tests only; tests/e2e belongs to Playwright. render/ holds the rendering service's own.
    include: ['src/**/*.test.ts', 'render/**/*.test.ts', 'tests/budgets/*.test.ts'],
    // allowOnly is deliberately not set. Vitest already defaults it to
    // !process.env.CI, which is the rule this project wants: a committed
    // `it.only` turns a suite into one test and still reports green, so CI
    // refuses one while a developer debugging a single test can focus it.
    // Writing the default out would need @types/node in a project that has
    // never needed it, for one boolean. What is checked instead is that
    // nothing here turns it off (ADR: Broken windows, and the rule that
    // answers them).
    // Vitest blanks CSS imports it is not told to process. These are read as
    // text: the four token sheets (through src/lib/styleSheet.ts, for the
    // contrast tests and the swatches), the panels sheet (panels.test.ts), the
    // ribbon sheet (ribbons.test.ts) and every component sheet (icons.test.ts,
    // for a stroke written as a number of its own).
    // The blog's front-end logic held to a floor that only moves up (npm test runs with --coverage; CI on main runs
    // npm test): the filter in the address, the reads and their abort, the body, the API reads and the rendering
    // service's headers and post lookups. Its hooks and components are covered by the browser suite instead.
    coverage: {
      provider: 'v8',
      include: ['src/lib/blog*.ts', 'render/security.ts', 'render/page.ts'],
      exclude: ['**/*.test.ts'],
      reporter: ['text-summary'],
      thresholds: { lines: 99, statements: 97, functions: 98, branches: 91 },
    },
    css: {
      include: [
        /(colors|sizes|typography|effects)\.css\?raw$/,
        /panels\.css\?raw$/,
        /Ribbons\.module\.css\?raw$/,
        /(components|library)\/.+\.module\.css\?raw$/,
      ],
    },
  },
  // #endregion unit-tests
});
