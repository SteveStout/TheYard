/**
 * Does:      Holds "Where teams are heading", the section both sales pages carry (A1, aiteams1128; ADR-142 and ADR-138,
 *            the addenda on it), word for word as the design files print it: the section's title and line, the case's
 *            eyebrow, heading, paragraph and two bullets, the door to Built with AI (its words that document's own menu
 *            label, its address made from the document's slug, so neither is typed and neither can drift), and the dark
 *            panel's four facts. The second bullet is the catch on this site: docs/built-with-ai/BUILT-WITH-AI.md,
 *            ADR-103 and ADR-104.
 * Does not:  Draw anything (AiTeams.tsx does) or pick a section's number (each page does); no React in here.
 * Used by:   AiTeams.tsx, aiTeams.test.ts.
 */
import { docSlug } from '../library/addresses';
import { DOCS } from '../library/documents';

/** The section's anchor on both pages, which the review route's path names. */
export const AI_TEAMS_ID = 'ai-teams';

/** The section and its one case, in the order the card draws them. */
export const AI_TEAMS = {
  title: 'Where teams are heading',
  hint: 'How I see engineering with AI, and the setup on this site that backs it.',
  eyebrow: 'AI-augmented teams · Architecture and ownership',
  heading: 'AI writes more of the code. Someone still has to own what ships.',
  lede: 'Teams are going to be heavily AI-augmented. That moves the senior job toward architecture and technical ownership: deciding what to build in pieces small enough to verify, and owning what ships.',
  bullets: [
    'Task tracking will get automated too. Judgment stays human: seeing a design fail at scale before it does.',
    "On this site the AI's first design held the whole catalogue in memory. I caught it when the App Service plan hit 82 per cent and moved the work to the store.",
  ],
  panel: {
    title: 'How I run it',
    facts: [
      ['Design', 'I spec it, Claude drafts'],
      ['Build', 'Coding sessions I supervise'],
      ['Unit of work', 'One verifiable prototype'],
      ['Gate', 'Tests, CI and CodeRabbit'],
    ],
  },
} as const;

/** The card's one door: Built with AI, under that document's own menu label, at its own address. */
export const AI_TEAMS_DOOR = {
  doc: 'builtWithAi',
  label: DOCS.builtWithAi.menuLabel,
  href: `/?doc=${docSlug('builtWithAi')}`,
} as const;
