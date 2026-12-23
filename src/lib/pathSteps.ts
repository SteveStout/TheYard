/**
 * Does:      Holds the numbered paths (ADR: One layout on every page, on ADR: The sales pages set the site's look), one list
 *            a page: the review route's ten, the home page's eleven and About's six, each step a number, a name and the
 *            anchor of its section in the page's order, and the recommendations' built from the groups the page draws,
 *            then Keep going and Talk. Then the rules the bar and the phone's row read: which step the reader is in (the last whose
 *            section's top has passed 45 per cent of the window, or at the page's foot the last in view), which steps
 *            are done, whether the bar names only the current step (past nine), and the phone row's line, "02 of 10, Strengths".
 * Does not:  Read the page or draw anything (PathBar.tsx does); no React in here.
 * Used by:   PathBar.tsx, ReviewPage.tsx, Landing.tsx, AboutPage.tsx, RecommendationsPage.tsx, pathSteps.test.ts.
 */

/** One step of the path: its number, its name and its section's anchor. */
export type PathStep = { number: string; name: string; id: string };

/** The review route's ten, in the page's order; Verified is 01, Strengths 02, Where teams are heading (A1) 05 and Keep going 09. */
export const PATH_STEPS: readonly PathStep[] = [
  { number: '01', name: 'Verified', id: 'verified' },
  { number: '02', name: 'Strengths', id: 'strengths' },
  { number: '03', name: 'The work', id: 'the-work' },
  { number: '04', name: 'Three questions', id: 'questions' },
  { number: '05', name: 'Where teams are heading', id: 'ai-teams' },
  { number: '06', name: 'Who worked with him', id: 'voices' },
  { number: '07', name: 'From the blog', id: 'blog' },
  { number: '08', name: 'The tour', id: 'review-tour' },
  { number: '09', name: 'Keep going', id: 'keep-going' },
  { number: '10', name: 'Talk', id: 'talk' },
];

/** Numbers a page's rows 01 up, in the order given. */
function numbered(rows: readonly { name: string; id: string }[]): PathStep[] {
  return rows.map((row, index) => ({ number: String(index + 1).padStart(2, '0'), ...row }));
}

/** The home page's eleven, Verified to Talk; the posts are the review route's anchor, as the same part draws them. */
export const HOME_STEPS: readonly PathStep[] = numbered([
  { name: 'Verified', id: 'verified' },
  { name: 'Strengths', id: 'strengths' },
  { name: 'Start here', id: 'start' },
  { name: 'Where teams are heading', id: 'ai-teams' },
  { name: 'Latest posts', id: 'blog' },
  { name: 'What colleagues say', id: 'voices' },
  { name: 'Tech stack', id: 'tech-stack' },
  { name: 'How it is built', id: 'built' },
  { name: 'How it is run', id: 'run' },
  { name: 'Who and why', id: 'who' },
  { name: 'Talk', id: 'talk' },
]);

/** About Steven's, in its order, Keep going and the close numbered next. */
export const ABOUT_STEPS: readonly PathStep[] = numbered([
  { name: 'Strengths', id: 'strengths' },
  { name: 'How I lead', id: 'lead' },
  { name: 'The work', id: 'the-work' },
  { name: 'Who worked with him says', id: 'voices' },
  { name: 'Keep going', id: 'keep-going' },
  { name: 'Talk', id: 'talk' },
]);

/** The recommendations': one step a group the page draws, in the wire's order and words, then Keep going and Talk. */
export function groupSteps(groups: readonly { key: string; title: string }[]): PathStep[] {
  return numbered([
    ...groups.map((group) => ({ name: group.title, id: `group-${group.key}` })),
    { name: 'Keep going', id: 'keep-going' },
    { name: 'Talk', id: 'talk' },
  ]);
}

/** Past nine steps the names do not fit beside the two moves: the bar names only the current one, at every width. */
export function compactPath(steps: readonly PathStep[]): boolean {
  return steps.length > 9;
}

/** The path's name for a screen reader. */
export const PATH_LABEL = 'The path down this page';

/** How far down the window a section's top must pass for its step to be the current one. */
export const CURRENT_AT = 0.45;

/**
 * The current step: the last whose section's top (in the window, null when the page has not drawn it) has passed
 * CURRENT_AT of the window's height; -1 while the reader is above the first. At the page's foot, where the last
 * sections can never scroll that high, it is the last step whose section has come into the window at all.
 */
export function currentStep(
  tops: readonly (number | null)[],
  windowHeight: number,
  atFoot = false
): number {
  const line = atFoot ? windowHeight : windowHeight * CURRENT_AT;
  let current = -1;
  tops.forEach((top, index) => {
    if (top !== null && top < line) current = index;
  });
  return current;
}

/** How a step is drawn: done before the current one, now at it, nothing after it. */
export function stepState(index: number, current: number): 'done' | 'now' | '' {
  if (current < 0) return '';
  return index < current ? 'done' : index === current ? 'now' : '';
}

/** The phone row's line: "02 of 10, Strengths", nothing above the first step. */
export function dockLine(current: number, steps: readonly PathStep[] = PATH_STEPS): string {
  const step = steps[current];
  if (!step) return '';
  return `${step.number} of ${String(steps.length).padStart(2, '0')}, ${step.name}`;
}
