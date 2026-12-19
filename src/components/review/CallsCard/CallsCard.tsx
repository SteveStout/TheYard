/**
 * Does:      Draws the Five calls card, the last card inside "03 The work" on the review route (ADR-142, the addendum
 *            "the calls behind the work"), as the judgment1218 picture draws it: the eyebrow and title with the door to
 *            every decision record at the head's right, the line, then the five calls, each its number, name, line and
 *            one door to its proof. A plain click on a door opens the post or the document in place, as the case cards'
 *            doors do; a modified click follows the address.
 * Does not:  Hold a word or an address (reviewCalls.ts does), or draw the look (CallsCard.module.css, op-case-eyebrow and
 *            op-door do). It is not a numbered section: no head, no badge, no step on the path.
 * Used by:   ReviewWork.tsx.
 */
import type { MouseEvent } from 'react';
import type { DocKey } from '../../../library/documents';
import { landOnSection } from '../../../library/pendingAnchor';
import {
  ALL_RECORDS,
  allRecordsLabel,
  CALL_LIST,
  CALLS,
  CALLS_ID,
  CALLS_TITLE_ID,
  callHref,
  docAddress,
  type CallProof,
} from '../../../lib/reviewCalls';
import { plainClick } from '../../../lib/sectionScroll';
import styles from './CallsCard.module.css';

export function CallsCard({
  onOpenDoc,
  onOpenBlog,
}: {
  onOpenDoc: (key: DocKey) => void;
  onOpenBlog: (slug: string | null) => void;
}) {
  const open = (proof: CallProof, event: MouseEvent<HTMLAnchorElement>) => {
    if (!plainClick(event)) return;
    event.preventDefault();
    if (proof.kind === 'post') {
      onOpenBlog(proof.slug);
    } else {
      // Opened in place at the top of the document, as the proof door does.
      landOnSection('');
      onOpenDoc(proof.key);
    }
  };
  return (
    <div
      id={CALLS_ID}
      className={`op-glass ${styles.calls}`}
      role="group"
      aria-labelledby={CALLS_TITLE_ID}
      data-mock="calls"
      data-testid="review-calls"
    >
      <div className={styles.head} data-mock="calls-head">
        <div>
          <p className="op-case-eyebrow" data-mock="calls-eyebrow">
            {CALLS.eyebrow}
          </p>
          <h3 id={CALLS_TITLE_ID} className={styles.title} data-mock="calls-title">
            {CALLS.title}
          </h3>
        </div>
        <a
          className="op-door"
          href={docAddress(ALL_RECORDS)}
          onClick={(event) => open({ kind: 'doc', key: ALL_RECORDS }, event)}
          data-mock="calls-all"
          data-action="review.calls.records"
        >
          {allRecordsLabel()}
          <i aria-hidden="true">→</i>
        </a>
      </div>
      <p className={styles.lede} data-mock="calls-lede">
        {CALLS.lede}
      </p>
      <ul className={styles.grid} data-mock="calls-grid" aria-label="Five calls">
        {CALL_LIST.map((call, index) => (
          <li key={call.key} className={styles.call} data-mock="call" data-call={call.key}>
            <span className={styles.n} data-mock="call-n">
              {String(index + 1).padStart(2, '0')}
            </span>
            <h4 className={styles.name} data-mock="call-name">
              {call.name}
            </h4>
            <p className={styles.proof} data-mock="call-proof">
              {call.line}
            </p>
            <p className={`op-doors ${styles.doors}`}>
              <a
                className={`op-door ${styles.door}`}
                href={callHref(call.proof)}
                onClick={(event) => open(call.proof, event)}
                data-mock="call-door"
                data-action={`review.calls.${call.key}`}
              >
                {call.door}
                <i aria-hidden="true">→</i>
              </a>
            </p>
          </li>
        ))}
      </ul>
    </div>
  );
}
