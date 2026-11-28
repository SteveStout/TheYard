/**
 * Does:      The Admin tab's Blog tags card (ADR: Tags and synonyms are data): every tag the blog's chips are made
 *            from and every word a search widens, each a row in the database with where it came from, and with the
 *            operator's key the two forms that change them with no release.
 * Does not:  Word a count line, a "Found by" or a "From" (the API sends every sentence), or hold the forms
 *            (BlogTagForms does).
 * Used by:   AdminBenchCard, through cardChunks.ts.
 */
import { useState } from 'react';
import { type BlogSynonymRow, type BlogTagRow, type BlogTagsReport } from '../../../lib/blogTags';
import styles from '../shared/card.module.css';
import { About, failed, useRead } from '../shared/common';
import { CardState } from '../shared/CardState';
import { SynonymForm, TagForm, sectionHeading } from '../BlogTagForms';
import { type Column, DataTable } from '../DataTable';

const tagColumns: Column<BlogTagRow>[] = [
  { name: 'Tag', rowHeader: true, cell: (row) => row.label },
  { name: 'Kind', short: true, cell: (row) => row.kind_label },
  { name: 'Posts', num: true, cell: (row) => row.posts },
  { name: 'Found by', cell: (row) => row.found_by },
  { name: 'From', short: true, cell: (row) => row.from },
];

const synonymColumns: Column<BlogSynonymRow>[] = [
  { name: 'Word typed', rowHeader: true, cell: (row) => row.word },
  { name: 'Also finds', cell: (row) => row.also_finds },
  { name: 'From', short: true, cell: (row) => row.from },
];

export default function BlogTagsCard({
  tick,
  adminKey,
}: {
  tick: number;
  adminKey: string | null;
}) {
  // A save reads the card again at once, on top of the page's own refresh.
  const [reads, setReads] = useState(0);
  const report = useRead<BlogTagsReport>(`/api/admin/blog/tags?read=${reads}`, tick);
  const again = () => setReads((n) => n + 1);
  const locked = (
    <p className={styles.muted} data-mock="tags-locked">
      Adding or changing a tag or a synonym is the operator&apos;s, behind the operator&apos;s key,
      which the Operator card takes.
    </p>
  );
  return (
    <article
      className={`${styles.wide} op-glass`}
      data-testid="blogtags-card"
      data-mock="tags-card"
    >
      <h2 className={styles.cardTitle}>Blog tags</h2>
      <About>
        Every chip on the blog is a row in the database. A tag is on a post because it was saved on
        it, because the post&apos;s words name it, or both. The starter list in the code only adds a
        row that is missing and never changes one, so a tag added or renamed here needs no release.
      </About>
      {report === null ? (
        <CardState state="loading" />
      ) : report === 'failed' ? (
        failed('the blog tags')
      ) : !report.available ? (
        <p className={styles.muted} data-testid="blogtags-absent">
          {report.kept}
        </p>
      ) : (
        <>
          <p className={styles.muted} data-mock="tags-count">
            {report.count_line}
          </p>
          <DataTable
            label="Every tag"
            mock="tags-table"
            rows={report.tags}
            rowKey={(row) => row.key}
            columns={tagColumns}
          />
          {adminKey !== null && <TagForm adminKey={adminKey} tags={report.tags} onDone={again} />}
          <h3 style={sectionHeading} data-mock="synonyms-title">
            Search synonyms
          </h3>
          <p className={styles.muted} data-mock="synonyms-count">
            {report.synonyms_line}
          </p>
          <DataTable
            label="Every synonym"
            mock="synonyms-table"
            rows={report.synonyms}
            rowKey={(row) => row.word}
            columns={synonymColumns}
          />
          {adminKey !== null ? (
            <SynonymForm adminKey={adminKey} synonyms={report.synonyms} onDone={again} />
          ) : (
            locked
          )}
        </>
      )}
    </article>
  );
}
