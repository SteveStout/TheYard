/**
 * Does:      The Blog tags card's data and rules (ADR: Tags and synonyms are data): the shape GET
 *            /api/admin/blog/tags answers, the form a typed label or word loads, and the operator's four writes,
 *            each answering ok or the route's own sentence.
 * Does not:  Draw anything (BlogTagsCard does), or word a count line, a "Found by" or a "From" (the API sends every
 *            sentence the card shows).
 * Used by:   BlogTagsCard, BlogTagForms.
 */
import { request } from './request';

/** One tag's row, as the API answers it. */
export type BlogTagRow = {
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

/** One search synonym's row, as the API answers it. */
export type BlogSynonymRow = {
  word: string;
  terms: string[];
  also_finds: string;
  stand_in_only: boolean;
  from: string;
};

/** The card's report: every tag in chip order, every synonym by word, and the two count lines. */
export type BlogTagsReport = {
  available: boolean;
  kept: string;
  count_line: string;
  synonyms_line: string;
  tags: BlogTagRow[];
  synonyms: BlogSynonymRow[];
};

/** The tag form as typed: the words that count as a mention are one comma-separated line. */
export type TagForm = {
  label: string;
  kind: 'topic' | 'keyword';
  aliases: string;
  minimum: string;
  after: string;
  caseMatters: boolean;
};

/** The synonym form as typed. */
export type SynonymForm = { word: string; terms: string; standIn: boolean };

export const EMPTY_TAG: TagForm = {
  label: '',
  kind: 'topic',
  aliases: '',
  minimum: '',
  after: '',
  caseMatters: false,
};

export const EMPTY_SYNONYM: SynonymForm = { word: '', terms: '', standIn: false };

/** A comma-separated line as its words: trimmed, empties dropped. */
export function wordsOf(line: string): string[] {
  return line
    .split(',')
    .map((word) => word.trim())
    .filter((word) => word !== '');
}

const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

/**
 * The form once a label is typed: a label or key that names a tag loads its row, placed after the
 * tag before it so a save keeps its place; any other label keeps what was typed beside it.
 */
export function tagFormFor(tags: BlogTagRow[], form: TagForm, label: string): TagForm {
  const at = tags.findIndex((tag) => same(tag.label, label) || same(tag.key, label));
  if (at < 0) return { ...form, label };
  const tag = tags[at];
  return {
    label,
    kind: tag.kind,
    aliases: tag.aliases.join(', '),
    minimum: tag.minimum === null ? '' : String(tag.minimum),
    after: at === 0 ? '' : tags[at - 1].key,
    caseMatters: tag.case_matters,
  };
}

/** The form once a word is typed: a word that has a row loads its terms and whether it stands in only. */
export function synonymFormFor(
  synonyms: BlogSynonymRow[],
  form: SynonymForm,
  word: string
): SynonymForm {
  const row = synonyms.find((synonym) => same(synonym.word, word));
  return row === undefined
    ? { ...form, word }
    : { word, terms: row.terms.join(', '), standIn: row.stand_in_only };
}

/** What a write answers: done, or the route's own sentence. */
export type WriteAnswer = { ok: true } | { ok: false; refused: string };

async function send(
  adminKey: string,
  url: string,
  method: 'POST' | 'DELETE',
  body?: unknown
): Promise<WriteAnswer> {
  const headers: Record<string, string> = { 'X-Admin-Key': adminKey };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  try {
    const r = await request(url, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (r.ok) return { ok: true };
    const problem = (await r.json().catch(() => ({}))) as { detail?: string };
    return { ok: false, refused: problem.detail ?? `The change was not kept (${r.status}).` };
  } catch {
    return { ok: false, refused: 'The server could not be reached.' };
  }
}

/** POST /api/admin/blog/tags: adds the tag or changes the one its label names. */
export function saveTag(adminKey: string, form: TagForm): Promise<WriteAnswer> {
  const minimum = form.minimum.trim() === '' ? null : Number(form.minimum);
  return send(adminKey, '/api/admin/blog/tags', 'POST', {
    label: form.label,
    kind: form.kind,
    aliases: wordsOf(form.aliases),
    minimum,
    case_matters: form.caseMatters,
    after: form.after === '' ? null : form.after,
  });
}

/** DELETE /api/admin/blog/tags/{key}: removes the tag its label or key names. */
export function removeTag(adminKey: string, labelOrKey: string): Promise<WriteAnswer> {
  return send(adminKey, `/api/admin/blog/tags/${encodeURIComponent(labelOrKey.trim())}`, 'DELETE');
}

/** POST /api/admin/blog/synonyms: adds the word or replaces what it finds. */
export function saveSynonym(adminKey: string, form: SynonymForm): Promise<WriteAnswer> {
  return send(adminKey, '/api/admin/blog/synonyms', 'POST', {
    word: form.word,
    terms: wordsOf(form.terms),
    stand_in_only: form.standIn,
  });
}

/** DELETE /api/admin/blog/synonyms/{word}: removes the word. */
export function removeSynonym(adminKey: string, word: string): Promise<WriteAnswer> {
  return send(
    adminKey,
    `/api/admin/blog/synonyms/${encodeURIComponent(word.trim().toLowerCase())}`,
    'DELETE'
  );
}
