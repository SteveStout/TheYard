/**
 * Does:      Draws a sales page's numbered path (ADR: One layout on every page, on ADR: The sales pages set the site's look),
 *            as the sales1120 picture draws it, from the steps the page hands it. At a desk (1024 up): a bar fixed to the
 *            top of the window, from the collapsed rail's edge to the right edge, on once the part it watches has left the
 *            window and off when it returns, with the steps (the one the reader is in marked current, the ones before it
 *            done, only the current one's name under 1440 px and past nine steps at every width), then the gold resume
 *            and Talk about a role. On a phone: no bar, a thin row with one mark a step and "02 of 09, Strengths", over
 *            the dock where the page has one and on the window's bottom edge where it has none. A step scrolls to its
 *            section and leaves the address as the reader had it, its view and any r= code with it.
 * Does not:  Hold the steps or decide which is current (pathSteps.ts does), open the booking sheet (the page does, on
 *            Book), count a move (the page's onAction does, the review route's alone) or draw its look (sales.css,
 *            op-pathbar and op-pathdock, does). Loaded after the first screen.
 * Used by:   ReviewPage.tsx, Landing.tsx, AboutPage.tsx, RecommendationsPage.tsx.
 */
import { useEffect, useState } from 'react';
import {
  compactPath,
  currentStep,
  dockLine,
  PATH_LABEL,
  stepState,
  type PathStep,
} from '../../../lib/pathSteps';
import type { ReviewAction } from '../../../lib/reviewProgress';
import { BOOK_ADDRESS, RESUME_ADDRESS, VERDICT } from '../../../lib/reviewVerdict';
import { scrollToSection } from '../../../lib/sectionScroll';
import { PdfMark } from '../PdfMark';

export function PathBar({
  steps,
  watch,
  prefix,
  hidden,
  alone = false,
  onAction,
  onBook,
}: {
  /** The page's steps, in its order (pathSteps.ts). */
  steps: readonly PathStep[];
  /** The selector of the part of the first screen the path waits for: it is on once that has left the window. */
  watch: string;
  /** What the two moves' data-action begins with, and the bar's and row's test ids: review, landing, about or next. */
  prefix: string;
  /** The booking sheet is open: the phone's row goes with the dock. */
  hidden: boolean;
  /** The page has no dock: the phone's row sits on the window's bottom edge. */
  alone?: boolean;
  /** Counts a move; the review route's alone passes it. */
  onAction?: (action: ReviewAction) => void;
  onBook: () => void;
}) {
  const [place, setPlace] = useState({ on: false, current: -1 });
  useEffect(() => {
    let frame = 0;
    const read = () => {
      frame = 0;
      const first = document.querySelector(watch);
      const on = first !== null && first.getBoundingClientRect().bottom < 0;
      const tops = steps.map(
        (step) => document.getElementById(step.id)?.getBoundingClientRect().top ?? null
      );
      const foot = window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 2;
      const current = currentStep(tops, window.innerHeight, foot);
      setPlace((last) => (last.on === on && last.current === current ? last : { on, current }));
    };
    const soon = () => {
      if (frame === 0) frame = window.requestAnimationFrame(read);
    };
    read();
    window.addEventListener('scroll', soon, { passive: true });
    window.addEventListener('resize', soon);
    return () => {
      window.removeEventListener('scroll', soon);
      window.removeEventListener('resize', soon);
      if (frame !== 0) window.cancelAnimationFrame(frame);
    };
  }, [watch, steps]);

  const { on, current } = place;
  return (
    <>
      <nav
        className={`op-pathbar${on ? ' is-on' : ''}`}
        aria-label={PATH_LABEL}
        inert={!on}
        data-mock="pathbar"
        data-mk="pathbar"
        data-compact={compactPath(steps) ? '' : undefined}
        data-testid={`${prefix}-pathbar`}
      >
        <ol>
          {steps.map((step, index) => (
            <li key={step.id}>
              <a
                href={`#${step.id}`}
                className={stepState(index, current) === 'done' ? 'is-done' : undefined}
                aria-current={index === current ? 'true' : 'false'}
                onClick={(event) => scrollToSection(event, step.id)}
                data-mock="path-step"
              >
                <b>{step.number}</b>
                <span>{step.name}</span>
              </a>
            </li>
          ))}
        </ol>
        <div className="op-pathbar-moves">
          <a
            className="op-pill-resume"
            href={RESUME_ADDRESS}
            onClick={() => onAction?.('resume')}
            data-action={`${prefix}.resume`}
            data-mock="path-resume"
          >
            <PdfMark />
            {VERDICT.resume}
          </a>
          <a
            className="op-pill-primary"
            href={BOOK_ADDRESS}
            onClick={() => {
              onAction?.('book');
              onBook();
            }}
            data-action={`${prefix}.book`}
          >
            {VERDICT.book}
          </a>
        </div>
      </nav>
      {!hidden && (
        <div
          className={`op-pathdock${on ? ' is-on' : ''}`}
          aria-hidden="true"
          data-mock="pathdock"
          data-mk="pathdock"
          data-alone={alone ? '' : undefined}
          data-testid={`${prefix}-pathdock`}
        >
          {steps.map((step, index) => (
            <i key={step.id} className={`is-${stepState(index, current) || 'next'}`} />
          ))}
          <b>{dockLine(current, steps)}</b>
        </div>
      )}
    </>
  );
}
