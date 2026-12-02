import { describe, expect, it } from 'vitest';

/**
 * One wording for the Conway record (profileaudit1127, N1; ADR-138's addendum): every place the site prints the 200+
 * releases says none took the platform down. The older words are built from their two halves here so this file is not a hit.
 */
const OLD = new RegExp(['zero', 'downtime'].join('[ -]'), 'i');

/** The other older wording, About's until strengths1201 (ADR-142, the addendum on Strengths). */
const OLDER = new RegExp(['no', 'downtime'].join(' '), 'i');

/** Every source the page and the server's draw are built from: src/lib and render, as text. */
const lib = import.meta.glob('./**/*.ts', { query: '?raw', import: 'default', eager: true });
const render = import.meta.glob('../../render/**/*.ts', {
  query: '?raw',
  import: 'default',
  eager: true,
});

/** His own words, which About and its head are drawn from. */
const author = import.meta.glob('../../docs/author/*.md', {
  query: '?raw',
  import: 'default',
  eager: true,
});

describe('the 200+ releases have one wording', () => {
  it('no file in src/lib or render says the old words', () => {
    const files = Object.entries({ ...lib, ...render }) as [string, string][];
    expect(files.length).toBeGreaterThan(100);
    for (const [path, text] of files) expect(OLD.test(text), path).toBe(false);
  });

  it('no file in src/lib, render or docs/author says either older wording', () => {
    const files = Object.entries({ ...lib, ...render, ...author }) as [string, string][];
    expect(Object.keys(author)).toContain('../../docs/author/AUTHOR.md');
    for (const [path, text] of files) {
      expect(OLD.test(text), path).toBe(false);
      expect(OLDER.test(text), path).toBe(false);
    }
    expect(author['../../docs/author/AUTHOR.md']).toContain(
      'more than 200 releases and none took the platform down'
    );
  });
});
