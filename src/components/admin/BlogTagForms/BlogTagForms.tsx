/**
 * Does:      The Blog tags card's two forms behind the operator's key (ADR: Tags and synonyms are data): add or
 *            change a tag, add or change a search synonym, each with its remove button. Typing a label or a word
 *            that exists loads its row; a save sends the route and the card reads again; a refusal shows the
 *            route's own sentence under the form.
 * Does not:  Read the tags (BlogTagsCard does), or word a refusal (the route does).
 * Used by:   BlogTagsCard.
 */
import { type CSSProperties, useState } from 'react';
import {
  type BlogSynonymRow,
  type BlogTagRow,
  EMPTY_SYNONYM,
  EMPTY_TAG,
  removeSynonym,
  removeTag,
  saveSynonym,
  saveTag,
  synonymFormFor,
  tagFormFor,
  type WriteAnswer,
} from '../../../lib/blogTags';
import styles from '../shared/card.module.css';

/** The card's section headings, as the mockup draws them: the card's heading colour, a step smaller. */
export const sectionHeading: CSSProperties = {
  fontSize: 'var(--text-sm)',
  fontWeight: 'var(--weight-semibold)',
  color: 'var(--color-heading)',
  margin: 'var(--space-3) 0 0',
};
const wideInput: CSSProperties = { width: 'min(34ch, 100%)' };

/** Runs a write, then reads the card again or shows the route's sentence. */
function useWrite(onDone: () => void) {
  const [busy, setBusy] = useState(false);
  const [refused, setRefused] = useState<string | null>(null);
  const run = (write: Promise<WriteAnswer>) => {
    setBusy(true);
    setRefused(null);
    void write
      .then((answer) => (answer.ok ? onDone() : setRefused(answer.refused)))
      .finally(() => setBusy(false));
  };
  return { busy, refused, run };
}

export function TagForm({
  adminKey,
  tags,
  onDone,
}: {
  adminKey: string;
  tags: BlogTagRow[];
  onDone: () => void;
}) {
  const [form, setForm] = useState(EMPTY_TAG);
  const { busy, refused, run } = useWrite(onDone);
  return (
    <>
      <h3 style={sectionHeading} data-mock="tag-form-title">
        Add or change a tag
      </h3>
      <form
        className={styles.filterRow}
        aria-label="Add or change a tag"
        data-mock="tag-form"
        onSubmit={(event) => {
          event.preventDefault();
          run(saveTag(adminKey, form));
        }}
      >
        <label>
          Label{' '}
          <input
            type="text"
            required
            maxLength={60}
            value={form.label}
            onChange={(event) => setForm(tagFormFor(tags, form, event.target.value))}
            data-mock="tag-label"
          />
        </label>
        <label>
          Kind{' '}
          <select
            value={form.kind}
            onChange={(event) =>
              setForm({ ...form, kind: event.target.value === 'keyword' ? 'keyword' : 'topic' })
            }
            data-mock="tag-kind"
          >
            <option value="topic">Topic</option>
            <option value="keyword">Keyword</option>
          </select>
        </label>
        <label>
          Words that count as a mention{' '}
          <input
            type="text"
            style={wideInput}
            value={form.aliases}
            onChange={(event) => setForm({ ...form, aliases: event.target.value })}
            data-mock="tag-aliases"
          />
        </label>
        <label>
          Mentions needed{' '}
          <input
            type="number"
            min={1}
            max={99}
            placeholder="3"
            style={{ width: '7ch' }}
            value={form.minimum}
            onChange={(event) => setForm({ ...form, minimum: event.target.value })}
            data-mock="tag-minimum"
          />
        </label>
        <label>
          Place it after{' '}
          <select
            value={form.after}
            onChange={(event) => setForm({ ...form, after: event.target.value })}
            data-mock="tag-after"
          >
            <option value="">Where it is, or last</option>
            {tags.map((tag) => (
              <option key={tag.key} value={tag.key}>
                {tag.label}
              </option>
            ))}
          </select>
        </label>
        <button type="submit" className={styles.back} disabled={busy} data-mock="tag-save">
          Save tag
        </button>
        <button
          type="button"
          className={styles.back}
          disabled={busy || form.label.trim() === ''}
          onClick={() => run(removeTag(adminKey, form.label))}
          data-mock="tag-remove"
        >
          Remove tag
        </button>
      </form>
      {refused !== null && (
        <p className={styles.muted} role="alert" data-testid="tag-refused">
          {refused}
        </p>
      )}
      <p className={styles.muted} data-mock="tag-form-note">
        A label that exists is changed; a new one is added. Every post is worked out again at once,
        with no release.
      </p>
    </>
  );
}

export function SynonymForm({
  adminKey,
  synonyms,
  onDone,
}: {
  adminKey: string;
  synonyms: BlogSynonymRow[];
  onDone: () => void;
}) {
  const [form, setForm] = useState(EMPTY_SYNONYM);
  const { busy, refused, run } = useWrite(onDone);
  return (
    <>
      <h3 style={sectionHeading} data-mock="synonym-form-title">
        Add or change a synonym
      </h3>
      <form
        className={styles.filterRow}
        aria-label="Add or change a synonym"
        data-mock="synonym-form"
        onSubmit={(event) => {
          event.preventDefault();
          run(saveSynonym(adminKey, form));
        }}
      >
        <label>
          Word typed{' '}
          <input
            type="text"
            required
            maxLength={40}
            value={form.word}
            onChange={(event) => setForm(synonymFormFor(synonyms, form, event.target.value))}
            data-mock="synonym-word"
          />
        </label>
        <label>
          Also finds{' '}
          <input
            type="text"
            style={wideInput}
            value={form.terms}
            onChange={(event) => setForm({ ...form, terms: event.target.value })}
            data-mock="synonym-terms"
          />
        </label>
        <label>
          <input
            type="checkbox"
            style={{ width: 'auto', minHeight: 0 }}
            checked={form.standIn}
            onChange={(event) => setForm({ ...form, standIn: event.target.checked })}
            data-mock="synonym-standin"
          />{' '}
          Stand-in only
        </label>
        <button type="submit" className={styles.back} disabled={busy} data-mock="synonym-save">
          Save synonym
        </button>
        <button
          type="button"
          className={styles.back}
          disabled={busy || form.word.trim() === ''}
          onClick={() => run(removeSynonym(adminKey, form.word))}
          data-mock="synonym-remove"
        >
          Remove synonym
        </button>
      </form>
      {refused !== null && (
        <p className={styles.muted} role="alert" data-testid="synonym-refused">
          {refused}
        </p>
      )}
      <p className={styles.muted} data-mock="synonym-form-note">
        Stand-in only: the word finds its terms and is never matched as itself (ms finds Microsoft,
        never &quot;39 ms&quot;).
      </p>
    </>
  );
}
