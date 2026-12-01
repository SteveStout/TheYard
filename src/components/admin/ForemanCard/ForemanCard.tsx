/**
 * Does:      The Foreman's card: an AI agent's nightly read of every Cloud infrastructure card, in the mockup's order.
 *            The sub line, the three proof tiles, what happened, the readings, the likely cause as the agent wrote it
 *            and code admitted it, where to start, what a person graded, how a night runs, last night's trace, what
 *            it could not read and the foot. A section whose field the API leaves null is not drawn.
 * Does not:  Compute a sentence, a confidence or a figure (the API sends every one), or act on anything: it suggests.
 * Used by:   AdminBenchCard, through cardChunks.ts.
 */
import { CardState } from '../shared/CardState';
import styles from '../shared/card.module.css';
import type { ForemanCardReading, ForemanPage, ForemanStart } from '../shared/types';
import { useRead, failed, tonePill } from '../shared/common';
import { type Column, DataTable } from '../DataTable';
import fm from './ForemanCard.module.css';
import { ForemanCause } from './ForemanCause';
import { ForemanGradedBox, ForemanHow, ForemanTraceSection } from './ForemanNight';
import { ForemanProof } from './ForemanProof';

const toneOf = (tone: ForemanCardReading['tone']) =>
  tone === 'red' ? 'bad' : tone === 'amber' ? 'warn' : 'good';

const readingColumns: Column<ForemanCardReading>[] = [
  {
    name: 'Card',
    rowHeader: true,
    cell: (row) => <a href={`/?view=admin&card=${encodeURIComponent(row.key)}`}>{row.title}</a>,
  },
  {
    name: 'Tone',
    short: true,
    cell: (row) => <span className={tonePill(toneOf(row.tone))}>{row.tone}</span>,
  },
  { name: 'Figure', mono: true, cell: (row) => row.headline ?? '' },
  { name: 'Note', cell: (row) => row.note ?? '' },
];

const startColumns: Column<ForemanStart>[] = [
  { name: 'Card', rowHeader: true, cell: (row) => row.card },
  { name: 'Record', cell: (row) => row.record },
  { name: 'File', mono: true, cell: (row) => row.file },
  { name: 'Test', mono: true, cell: (row) => row.test },
];

function Page({ page, adminKey }: { page: ForemanPage; adminKey: string | null }) {
  return (
    <>
      <p className={fm.sub} data-testid="foreman-sub">
        An AI agent reads every card each night at 02:00 Central and writes the likely cause below.
        Code computes the rest of the page. It suggests and never acts. The agent is built on
        Microsoft Agent Framework and runs inside this site&apos;s API, and its model is a Microsoft
        Foundry deployment.
      </p>
      {page.proof === null ? null : <ForemanProof proof={page.proof} />}
      <h3>What happened</h3>
      <p data-testid="foreman-what">{page.what}</p>
      <h3>The readings</h3>
      <DataTable
        label="The cards that moved"
        testId="foreman-readings"
        rows={page.readings}
        rowKey={(row) => row.key}
        columns={readingColumns}
        empty="every card reads fine"
      />
      <h3>The likely cause</h3>
      <ForemanCause agent={page.agent} cause={page.cause} adminKey={adminKey} />
      <h3>Where to start</h3>
      <DataTable
        label="Where to start"
        testId="foreman-start"
        rows={page.start}
        rowKey={(row) => row.card}
        columns={startColumns}
        empty="nowhere: nothing moved"
      />
      {page.graded === null ? null : (
        <>
          <h3>Graded by a person</h3>
          <ForemanGradedBox graded={page.graded} />
          <h3>How a night runs</h3>
          <ForemanHow />
        </>
      )}
      {page.trace === null ? null : (
        <>
          <h3 id="foreman-trace">Last night&apos;s trace</h3>
          <ForemanTraceSection trace={page.trace} />
        </>
      )}
      <h3>What it could not read</h3>
      {page.could_not_read.length === 0 ? (
        <p className={styles.muted} data-testid="foreman-unread">
          Nothing: every card, Application Insights and the model answered.
        </p>
      ) : (
        <ul className={styles.muted} data-testid="foreman-unread">
          {page.could_not_read.map((line) => (
            <li key={line}>{line}</li>
          ))}
        </ul>
      )}
      <p className={styles.muted} data-testid="foreman-foot">
        The model rung: the agent writes the cause and nothing is acted on. The same page as
        markdown is at <a href="/api/admin/foreman.md">/api/admin/foreman.md</a>. Why it is built
        this way: <a href="/?doc=adr-the-foreman-gets-a-model">ADR: The Foreman gets a model</a>.
      </p>
    </>
  );
}

export default function ForemanCard({
  tick,
  adminKey = null,
}: {
  tick: number;
  adminKey?: string | null;
}) {
  const page = useRead<ForemanPage>('/api/admin/foreman', tick);
  return (
    <article className={`${styles.card} op-glass ${fm.card}`} data-testid="foreman-card">
      <h2 className={styles.cardTitle}>The Foreman, a place to start</h2>
      {page === null ? (
        <CardState state="loading" />
      ) : page === 'failed' ? (
        failed('the Foreman')
      ) : (
        <Page page={page} adminKey={adminKey} />
      )}
    </article>
  );
}
