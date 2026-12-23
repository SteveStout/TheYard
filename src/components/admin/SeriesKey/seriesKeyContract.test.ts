import { describe, expect, it } from 'vitest';

/**
 * The series key's contract (ADR-080, the addendum on the series key): every file of the Admin tab that draws with a
 * series colour renders the one series key, or is drawn only by a file that does, or sits on the short list below
 * with its reason. A series colour is a series token (--color-series-, --color-who-, --color-store-, --ring-fill-teal
 * or gold, --series-colour), a class of a sheet whose rule sets one, or a helper that hands one out.
 */
const tsx = import.meta.glob(['../**/*.tsx', '!../**/*.test.tsx'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;

const sheets = import.meta.glob(['../**/*.module.css', '../../shared/charts/*.module.css'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;

const TOKEN = /--color-(?:series|who|store)-|--ring-fill-(?:teal|gold)|--series-colour/;

/** The helpers that hand out a series colour or a class that sets one; each must still exist. */
const HELPERS = ['sharedColour(', 'driveColour(', 'RING_FILL', 'kindTone(', 'storeTone('];

/** The files that draw with a series colour and need no key, each with why. */
const ALLOWED: Record<string, string> = {
  'FollowsCard/FollowsCard.tsx':
    'its two plots each draw one series, named by the plot’s own title and axis words',
  'ReviewCard/ReviewCard.tsx': 'its bars each carry their name and count in words beside them',
  'ProofCard/ProofCard.tsx':
    'each paired bar carries its store and milliseconds in words beside it',
  'SeriesKey/SeriesKey.tsx': 'it is the key: its chips take each line’s own colour',
};

/** A glob's key from here ("../BoxCard/BoxCard.tsx") as a path from the admin folder ("BoxCard/BoxCard.tsx"). */
const fromAdmin = (key: string) =>
  key.startsWith('./') ? `SeriesKey/${key.slice(2)}` : key.replace(/^\.\.\//, '');

/** An import in a file, both as paths from the admin folder: "../../shared/charts/x" from "BoxCard/A.tsx" is "../shared/charts/x". */
function resolve(from: string, spec: string): string {
  const parts = from.split('/').slice(0, -1);
  for (const step of spec.split('/')) {
    if (step === '..' && parts.length > 0 && parts[parts.length - 1] !== '..') parts.pop();
    else if (step === '..') parts.push('..');
    else if (step !== '.') parts.push(step);
  }
  return parts.join('/');
}

const sheetText = new Map(Object.entries(sheets).map(([key, text]) => [fromAdmin(key), text]));

/** The classes of a sheet whose rule sets a series token. */
function seriesClasses(css: string): string[] {
  const plain = css.replace(/\/\*[\s\S]*?\*\//g, '');
  const found = new Set<string>();
  for (const rule of plain.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
    if (!TOKEN.test(rule[2])) continue;
    for (const name of rule[1].matchAll(/\.([A-Za-z_][\w-]*)/g)) found.add(name[1]);
  }
  return [...found];
}

/** What in a file draws with a series colour; empty when nothing does. */
function seriesUse(path: string, text: string): string[] {
  const uses: string[] = [];
  if (TOKEN.test(text)) uses.push('a series token');
  uses.push(...HELPERS.filter((helper) => text.includes(helper)));
  for (const [, name, spec] of text.matchAll(/import (\w+) from '([^']+\.module\.css)'/g)) {
    const css = sheetText.get(resolve(path, spec));
    if (css === undefined) continue;
    const used = seriesClasses(css).filter((cls) =>
      new RegExp(`\\b${name}\\.${cls}\\b`).test(text)
    );
    if (used.length > 0) uses.push(`${name}.${used.join(', ')}`);
  }
  return uses;
}

const KEYED = /from '(?:\.\.\/SeriesKey|\.\/SeriesKey)'/;

const files = Object.entries(tsx).map(([key, text]) => ({ path: fromAdmin(key), text }));

/** The files that draw a component: an import of its own file, or of its folder naming it. */
function drawnBy(path: string): typeof files {
  const self = path.replace(/\.tsx$/, '');
  const folder = self.split('/').slice(0, -1).join('/');
  const name = self.split('/').pop() ?? '';
  return files.filter(
    (other) =>
      other.path !== path &&
      [...other.text.matchAll(/import\s*\{?([^}']*)\}?\s*from '([^']+)'/g)].some(
        ([, names, spec]) =>
          resolve(other.path, spec) === self ||
          (resolve(other.path, spec) === folder && new RegExp(`\\b${name}\\b`).test(names))
      )
  );
}

describe('the series key contract', () => {
  it('reads every drawing of the Admin tab and every sheet it draws with', () => {
    expect(files.length).toBeGreaterThan(60);
    expect(sheetText.has('../shared/charts/charts.module.css')).toBe(true);
    expect(resolve('BoxCard/A.tsx', '../../shared/charts/charts.module.css')).toBe(
      '../shared/charts/charts.module.css'
    );
    expect(resolve('CloudChart/CloudChart.tsx', './CloudPanel')).toBe('CloudChart/CloudPanel');
    expect(seriesClasses('.a { color: var(--color-series-1); } .b { color: red; }')).toEqual(['a']);
  });

  it('every file that draws with a series colour renders the series key, is drawn by one that does, or is named here', () => {
    const bare = files
      .filter((file) => seriesUse(file.path, file.text).length > 0)
      .filter((file) => !KEYED.test(file.text))
      .filter((file) => {
        const parents = drawnBy(file.path);
        return parents.length === 0 || !parents.every((parent) => KEYED.test(parent.text));
      })
      .map((file) => file.path)
      .filter((path) => !(path in ALLOWED));
    expect(bare).toEqual([]);
  });

  it('every name on the list still draws with a series colour and says why', () => {
    for (const [path, why] of Object.entries(ALLOWED)) {
      const file = files.find((found) => found.path === path);
      expect(file, path).toBeDefined();
      expect(seriesUse(path, file?.text ?? ''), path).not.toEqual([]);
      expect(why.length, path).toBeGreaterThan(20);
    }
  });

  it('every helper on the list still hands out a series colour somewhere', () => {
    const all = files.map((file) => file.text).join('\n');
    for (const helper of HELPERS) expect(all.includes(helper), helper).toBe(true);
  });

  it('knows a drawing with no key when it sees one', () => {
    const lone =
      "import styles from './BoxCard.module.css';\nexport const A = () => <path className={styles.series1} />;";
    expect(seriesUse('BoxCard/Lone.tsx', lone)).toEqual(['styles.series1']);
    expect(KEYED.test(lone)).toBe(false);
  });
});
