/**
 * Does:      The Foreman card's three later sections: Graded by a person (the counts and what a grade becomes), How a
 *            night runs (four numbered boxes) and Last night's trace (the spans read back from the workspace, or the
 *            one sentence saying why they are not there yet).
 * Does not:  Count a grade or read a trace (the API sends both), or draw a section whose field is null (ForemanCard
 *            decides that).
 * Used by:   ForemanCard.
 */
import { plural, secondsOf, thousands } from '../../../lib/foreman';
import cardStyles from '../shared/card.module.css';
import type { ForemanGraded, ForemanTrace, ForemanTraceStep } from '../shared/types';
import { type Column, DataTable } from '../DataTable';
import fm from './ForemanCard.module.css';

export function ForemanGradedBox({ graded }: { graded: ForemanGraded }) {
  return (
    <div className={fm.graded} data-testid="foreman-graded">
      <p>
        <b>
          {graded.total === 0
            ? `0 findings graded so far. The golden set holds ${plural(graded.golden, 'recorded night')}.`
            : `${plural(graded.total, 'finding')} graded so far: ${graded.agreed} agreed, ${graded.wrong} wrong, ${graded.not_incident} not an incident.`}
        </b>
      </p>
      <p className={cardStyles.muted}>
        Steve grades each finding after he signs in. A script turns each grade into a golden case by
        pull request, so the agent cannot quietly stop getting right what a person once corrected.
      </p>
    </div>
  );
}

export function ForemanHow() {
  return (
    <ol className={fm.how} aria-label="How a night runs" data-testid="foreman-how">
      <li>
        <b>Read</b>Code reads every card and the failures. No model.
      </li>
      <li>
        <b>Reason</b>The agent gets the readings and four read-only tools. It never sees a secret.
      </li>
      <li>
        <b>Check</b>Code checks each sentence against the reading it cites and drops what fails.
      </li>
      <li>
        <b>Grade</b>Steve agrees or corrects. The grade joins the golden set.
      </li>
    </ol>
  );
}

const traceColumns: Column<ForemanTraceStep & { at: number }>[] = [
  { name: 'Step', rowHeader: true, cell: (row) => `${row.at}. ${row.name}` },
  {
    name: 'Took and tokens',
    mono: true,
    cell: (row) =>
      row.tokens === null
        ? `${secondsOf(row.ms)} s`
        : `${secondsOf(row.ms)} s · ${thousands(row.tokens)} tokens`,
  },
];

export function ForemanTraceSection({ trace }: { trace: ForemanTrace }) {
  if (!trace.available) {
    return (
      <p className={cardStyles.muted} data-testid="foreman-trace-note">
        {trace.note ?? 'The trace has not reached Application Insights yet.'}
      </p>
    );
  }
  return (
    <>
      <DataTable
        label="Last night's trace"
        testId="foreman-trace"
        rows={trace.steps.map((step, index) => ({ ...step, at: index + 1 }))}
        rowKey={(row) => row.at}
        columns={traceColumns}
      />
      <p className={cardStyles.muted} data-testid="foreman-trace-note">
        {`Read back from Application Insights by the run's trace id, ${trace.trace_id.slice(0, 8)}. Names, times and counts are logged; prompts and answers are not.`}
      </p>
    </>
  );
}
