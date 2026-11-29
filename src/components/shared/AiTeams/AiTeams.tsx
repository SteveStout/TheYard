/**
 * Does:      Draws "Where teams are heading" on both sales pages (A1, aiteams1128; ADR-142 and ADR-138, the addenda on
 *            it): the shared section head with its number and line, then one case card as CaseCard draws a card with a
 *            static panel, his stance on AI-augmented teams with the catch on this site as its proof and one door to
 *            Built with AI, beside the dark "How I run it" panel of four facts (under it on a phone). A plain click on
 *            the door opens the document in place, as the page's other document doors do; a modified click keeps the
 *            address.
 * Does not:  Hold a word (aiTeams.ts does), count the press beyond its data-action (the review route's "opened" and
 *            "seen" counts stay as they are) or carry a sheet of its own: the look is sales.css's op-case, and the
 *            card's step under the head is the work section's (ReviewWork.module.css).
 * Used by:   Landing.tsx, ReviewPage.tsx.
 */
import type { MouseEvent } from 'react';
import { landOnSection } from '../../../library/pendingAnchor';
import type { DocKey } from '../../../library/documents';
import { AI_TEAMS, AI_TEAMS_DOOR, AI_TEAMS_ID } from '../../../lib/aiTeams';
import { plainClick } from '../../../lib/sectionScroll';
import work from '../../review/ReviewWork/ReviewWork.module.css';
import { NowPanel } from '../NowPanel';
import { SectionHead } from '../SectionHead';

export function AiTeams({
  testId,
  number,
  action,
  className,
  onOpenDoc,
}: {
  /** The section's test id on its page: landing-ai-teams or review-ai-teams. */
  testId: string;
  /** Its place on the page, drawn as the section head's badge. */
  number: string;
  /** What a press on the door reports: landing.aiteams or review.aiteams. */
  action: string;
  /** The page's own section rule, so it takes that page's gaps and edges. */
  className: string;
  onOpenDoc: (key: DocKey) => void;
}) {
  const open = (event: MouseEvent<HTMLAnchorElement>) => {
    if (!plainClick(event)) return;
    // Opened in place at the top of the document, so the page is not loaded again.
    event.preventDefault();
    landOnSection('');
    onOpenDoc(AI_TEAMS_DOOR.doc);
  };
  return (
    <section
      id={AI_TEAMS_ID}
      className={className}
      aria-labelledby={`${testId}-title`}
      data-mock="ai-teams"
      data-testid={testId}
    >
      <SectionHead
        id={`${testId}-title`}
        number={number}
        title={AI_TEAMS.title}
        hint={AI_TEAMS.hint}
        seen
      />
      <div className={work.cases}>
        <article
          className="op-case"
          id="case-ai-teams"
          aria-labelledby={`${testId}-case-title`}
          data-mock="case"
        >
          <div className="op-case-body">
            <p className="op-case-eyebrow">{AI_TEAMS.eyebrow}</p>
            <h3 id={`${testId}-case-title`}>{AI_TEAMS.heading}</h3>
            <p>{AI_TEAMS.lede}</p>
            <ul>
              {AI_TEAMS.bullets.map((bullet) => (
                <li key={bullet}>{bullet}</li>
              ))}
            </ul>
            <p className="op-doors">
              <a
                className="op-door"
                href={AI_TEAMS_DOOR.href}
                onClick={open}
                data-action={action}
                data-mock="case-door"
              >
                {AI_TEAMS_DOOR.label}
                <i aria-hidden="true">→</i>
              </a>
            </p>
          </div>
          <NowPanel
            as="aside"
            title={AI_TEAMS.panel.title}
            facts={AI_TEAMS.panel.facts}
            hook="case-panel"
          />
        </article>
      </div>
    </section>
  );
}
