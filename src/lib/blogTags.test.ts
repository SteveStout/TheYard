import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  type BlogTagRow,
  EMPTY_SYNONYM,
  EMPTY_TAG,
  removeSynonym,
  removeTag,
  saveSynonym,
  saveTag,
  synonymFormFor,
  tagFormFor,
  wordsOf,
} from './blogTags';

const row = (key: string, label: string, extra: Partial<BlogTagRow> = {}): BlogTagRow => ({
  key,
  label,
  kind: 'topic',
  kind_label: 'Topic',
  posts: 1,
  found_by: 'Saved on a post',
  from: 'Starter list',
  aliases: [],
  minimum: null,
  case_matters: false,
  ...extra,
});

const TAGS = [
  row('azure', 'Azure'),
  row('microsoft', 'Microsoft', { kind: 'keyword', aliases: ['microsoft', 'msft'] }),
  row('solid', 'SOLID', { kind: 'keyword', aliases: ['solid'], minimum: 3, case_matters: true }),
];

describe('the Blog tags card (ADR: Tags and synonyms are data)', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('reads a comma line as its words', () => {
    expect(wordsOf(' windows 11, win11 ,, ')).toEqual(['windows 11', 'win11']);
    expect(wordsOf('')).toEqual([]);
  });

  it('loads a tag that exists by its label or key, placed after the tag before it', () => {
    expect(tagFormFor(TAGS, EMPTY_TAG, 'solid')).toEqual({
      label: 'solid',
      kind: 'keyword',
      aliases: 'solid',
      minimum: '3',
      after: 'microsoft',
      caseMatters: true,
    });
    expect(tagFormFor(TAGS, EMPTY_TAG, 'AZURE').after).toBe('');
  });

  it('keeps what was typed beside a label no tag has', () => {
    const typed = { ...EMPTY_TAG, kind: 'keyword' as const, aliases: 'windows 11' };
    expect(tagFormFor(TAGS, typed, 'Windows 11')).toEqual({ ...typed, label: 'Windows 11' });
  });

  it('loads a synonym word that exists, and keeps the form for a new one', () => {
    const synonyms = [
      { word: 'ms', terms: ['microsoft'], also_finds: '', stand_in_only: true, from: '' },
    ];
    expect(synonymFormFor(synonyms, EMPTY_SYNONYM, 'MS')).toEqual({
      word: 'MS',
      terms: 'microsoft',
      standIn: true,
    });
    expect(synonymFormFor(synonyms, EMPTY_SYNONYM, 'win11')).toEqual({
      ...EMPTY_SYNONYM,
      word: 'win11',
    });
  });

  it('sends a tag with the key and answers the route sentence when refused', async () => {
    const fetch = vi
      .fn()
      .mockResolvedValueOnce(
        new Response(JSON.stringify({ detail: 'the kind is topic or keyword' }), { status: 400 })
      );
    vi.stubGlobal('fetch', fetch);
    const form = { ...EMPTY_TAG, label: 'DevOps', aliases: 'devops', minimum: '2', after: 'azure' };
    expect(await saveTag('made-up-key', form)).toEqual({
      ok: false,
      refused: 'the kind is topic or keyword',
    });
    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toContain('/api/admin/blog/tags');
    expect((init.headers as Record<string, string>)['X-Admin-Key']).toBe('made-up-key');
    expect(JSON.parse(String(init.body))).toEqual({
      label: 'DevOps',
      kind: 'topic',
      aliases: ['devops'],
      minimum: 2,
      case_matters: false,
      after: 'azure',
    });
  });

  it('removes a tag by its label in the address, and saves a synonym', async () => {
    const fetch = vi.fn().mockResolvedValue(new Response('{}', { status: 200 }));
    vi.stubGlobal('fetch', fetch);
    expect(await removeTag('k', 'Windows 11')).toEqual({ ok: true });
    expect(String(fetch.mock.calls[0][0])).toContain('/api/admin/blog/tags/Windows%2011');
    expect(await saveSynonym('k', { word: 'win11', terms: 'windows 11', standIn: true })).toEqual({
      ok: true,
    });
    expect(JSON.parse(String((fetch.mock.calls[1][1] as RequestInit).body))).toEqual({
      word: 'win11',
      terms: ['windows 11'],
      stand_in_only: true,
    });
  });

  it('removes a synonym by its word, lower case, with no body, and answers a refusal with no sentence by its status', async () => {
    const fetch = vi.fn().mockResolvedValue(new Response('not json', { status: 404 }));
    vi.stubGlobal('fetch', fetch);
    expect(await removeSynonym('k', ' Win11 ')).toEqual({
      ok: false,
      refused: 'The change was not kept (404).',
    });
    const [url, init] = fetch.mock.calls[0] as [string, RequestInit];
    expect(url).toContain('/api/admin/blog/synonyms/win11');
    expect(init.method).toBe('DELETE');
    expect(init.body).toBeUndefined();
    expect((init.headers as Record<string, string>)['Content-Type']).toBeUndefined();
  });

  it('says the server could not be reached when the request throws', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('down')));
    expect(await saveTag('k', { ...EMPTY_TAG, label: 'x' })).toEqual({
      ok: false,
      refused: 'The server could not be reached.',
    });
  });
});
