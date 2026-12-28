/**
 * Does:      Draws the one closing row every public page a reader is sent to ends on (ADR: The sales pages set the site's
 *            look, the addendum on the one close): a glass card holding the question "What has to work, where is it
 *            today, and what does success look like?", its line, and three moves: Talk about a role (the filled pill, the
 *            booking email, which opens the booking sheet too), the gold Resume (PDF) and Message me on LinkedIn (the
 *            outlined pill). A close given a number opens with the section head every numbered section opens with
 *            (SectionHead: the badge and the question, the close's name) and the card under it holds the line and the
 *            moves (the addendum on the numbered close's head): the blog, a post, the recommendations page, the stack
 *            page, and through ReviewClose the review route, with its send line, and About. The home page keeps its
 *            one card, the question drawn as words under its badge beneath a heading a screen reader lands on; a close
 *            with no number is the card alone. Every word and address is read from reviewVerdict.ts (CLOSE,
 *            CLOSE_MOVES), so they live in one place; /about, which the API draws, holds the same words
 *            (AskCloseHtml.cs, held equal by a test).
 * Does not:  Open the booking sheet (the page does, on onBook), count anything (each address is the counted one the
 *            rest of the site uses; the review route reports its own actions through onAction) or hold a colour of its
 *            own (sales.css draws the row, pills.css the pills).
 * Used by:   ReviewClose.tsx, BlogPage.tsx, RecommendationsPage.tsx, StackPage.tsx.
 */
import type { ReactNode } from 'react';
import { CLOSE, CLOSE_MOVES } from '../../../lib/reviewVerdict';
import { PdfMark } from '../PdfMark';
import { SectionHead } from '../SectionHead';
import styles from './AskClose.module.css';

/** The three moves, the names a page reports them under. */
export type AskMove = (typeof CLOSE_MOVES)[number]['action'];

export function AskClose({
  onBook,
  onAction,
  action = 'next',
  number,
  question = CLOSE.question,
  line = CLOSE.line,
  heading,
  form,
  after,
  holder,
  spaced = true,
  id,
  headingId = 'ask-close-title',
  className = '',
  cardClassName = '',
  testId = 'ask-close',
}: {
  /** Opens the booking sheet beside the email app. */
  onBook: () => void;
  /** Reports a move, on a page that counts its own; the others are counted by their addresses. */
  onAction?: (move: AskMove) => void;
  /** The prefix of each move's data-action: the review route's own, or next on the pages it leads to. */
  action?: string;
  /** The number badge before the question, on a page whose sections are numbered. */
  number?: string;
  /** The question, the review route's own unless a page names it. */
  question?: string;
  /** The line under the question, the review route's own unless a page names it. */
  line?: string;
  /** A heading a screen reader lands on, the question then drawn as words under it (the home page's form). */
  heading?: string;
  /** The form a page's own sheet lays the row out by (data-form). */
  form?: string;
  /** What follows the three moves inside their column: the review route's send line. */
  after?: ReactNode;
  /** The ref a page's motions watch the card through. */
  holder?: (element: HTMLElement | null) => void;
  /** A step above the card; off where the page spaces its own sections. */
  spaced?: boolean;
  id?: string;
  headingId?: string;
  /** The page's own spacing (its step above, where a jump lands), on the section. */
  className?: string;
  /** The layout a page hands the card (the review route's grid, gap and padding). */
  cardClassName?: string;
  testId?: string;
}) {
  // A numbered close opens with a section head; the home page's form and a close with no number are one card.
  const headed = number !== undefined && heading === undefined;
  const badge = number && (
    <span className="op-num" data-mock="section-num">
      {number}
    </span>
  );
  const card = [styles.card, cardClassName, 'op-glass'];
  const ask = (
    <div className="op-ask" data-mock="close-ask">
      <div>
        {headed ? null : heading !== undefined ? (
          <p className="op-ask-q" data-mock="close-question">
            {badge}
            {question}
          </p>
        ) : (
          <h2 id={headingId} className="op-ask-q" data-mock="close-question">
            {question}
          </h2>
        )}
        <p className="op-ask-sub">{line}</p>
      </div>
      <Moves onBook={onBook} onAction={onAction} action={action} testId={testId} after={after} />
    </div>
  );
  return (
    <section
      ref={holder}
      id={id}
      className={
        [spaced ? styles.spaced : '', className, ...(headed ? [] : card)]
          .filter(Boolean)
          .join(' ') || undefined
      }
      aria-labelledby={headingId}
      data-form={form}
      data-mock="close"
      data-mk="close"
      data-testid={testId}
    >
      {heading !== undefined && (
        <h2 id={headingId} className={styles.srOnly}>
          {heading}
        </h2>
      )}
      {headed ? (
        <>
          <SectionHead id={headingId} number={number} title={question} mock="close-question" />
          <div className={[...card, styles.under].filter(Boolean).join(' ')} data-mock="close-card">
            {ask}
          </div>
        </>
      ) : (
        ask
      )}
    </section>
  );
}

/** The three moves, at the right of their column, and what follows them. */
function Moves({
  onBook,
  onAction,
  action,
  testId,
  after,
}: {
  onBook: () => void;
  onAction?: (move: AskMove) => void;
  action: string;
  testId: string;
  after?: ReactNode;
}) {
  return (
    <div className={styles.moves} data-mock="close-moves">
      {CLOSE_MOVES.map((move) => (
        <a
          key={move.action}
          className={`${move.look} ${move.look === 'op-pill-resume' ? styles.resume : styles.move}`}
          href={move.href}
          rel={move.action === 'linkedin' ? 'noopener' : undefined}
          onClick={() => {
            onAction?.(move.action);
            if (move.action === 'book') onBook();
          }}
          data-action={`${action}.${move.action}`}
          data-testid={move.action === 'resume' ? `${testId}-resume` : undefined}
        >
          {move.action === 'resume' && <PdfMark />}
          {move.label}
        </a>
      ))}
      {after}
    </div>
  );
}
