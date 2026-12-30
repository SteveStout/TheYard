/**
 * Does:      Words the software factory page (ADR: The software factory is a page of its own): times on Central's
 *            clock, a card's chip, footer and badge, the band's line, a lane's four stages and its state's words, the
 *            figures, the count line, the unlisted line and the home strip. Stages, never a percent or a countdown.
 * Does not:  Read the API (factory.ts does) or decide what is listed (the server does).
 * Used by:   FactoryLive, FactoryHistory, FactoryLane, FactoryCard, FactoryBand, FactoryStrip, factoryFilter.ts.
 */
import type { FactoryEntry, FactoryReview, FactoryView } from './factory';

/** Every time on the page is the home server's: Central. */
const ZONE = 'America/Chicago';

const CLOCK = /*#__PURE__*/ new Intl.DateTimeFormat('en-US', {
  timeZone: ZONE,
  hour: 'numeric',
  minute: '2-digit',
});
const WEEKDAY = /*#__PURE__*/ new Intl.DateTimeFormat('en-US', {
  timeZone: ZONE,
  weekday: 'short',
});
const STAMP = /*#__PURE__*/ new Intl.DateTimeFormat('en-US', {
  timeZone: ZONE,
  month: 'short',
  day: 'numeric',
  hour: 'numeric',
  minute: '2-digit',
  timeZoneName: 'short',
});
const LONG_DAY = /*#__PURE__*/ new Intl.DateTimeFormat('en-GB', {
  timeZone: ZONE,
  weekday: 'long',
  day: 'numeric',
  month: 'long',
});

/** "2:56 PM", on Central's clock. */
export const clockOf = (at: string | number): string => CLOCK.format(new Date(at));

/** "Tue 2:56 PM". */
export const dayClockOf = (at: string | number): string =>
  `${WEEKDAY.format(new Date(at))} ${clockOf(at)}`;

/** A lane's page writes the hour as the vehicle page does: "9:06 a.m.". */
const dotted = (text: string) => text.replace(/\bAM\b/, 'a.m.').replace(/\bPM\b/, 'p.m.');

/** "Dec 29, 1:06 p.m. CST". */
export const stampOf = (at: string | number): string =>
  dotted(STAMP.format(new Date(at)).replace(/ at /, ', '));

/** "Tuesday 29 December, 9:06 a.m.". */
export const longDayOf = (at: string | number): string =>
  `${LONG_DAY.format(new Date(at)).replace(',', '')}, ${dotted(clockOf(at))}`;

/** "1 h 52 min", "42 min", or "under a minute". */
export function lengthOf(ms: number): string {
  const minutes = Math.floor(Math.max(0, ms) / 60000);
  if (minutes < 1) return 'under a minute';
  const hours = Math.floor(minutes / 60);
  return hours === 0 ? `${minutes} min` : `${hours} h ${minutes % 60} min`;
}

/** 8,417. */
export const countOf = (n: number): string => n.toLocaleString('en-US');

/** "1 version", "3 versions". */
export const versionsOf = (n: number): string =>
  `${countOf(n)} ${n === 1 ? 'version' : 'versions'}`;

// #region card
/** The drawing a card shows for its area: Tests share the Docs drawing; Admin and Other share Design's head. */
export type FactoryArt = 'search' | 'blog' | 'speed' | 'head' | 'docs';

export function artOf(area: string): FactoryArt {
  switch (area) {
    case 'Search':
      return 'search';
    case 'Blog':
      return 'blog';
    case 'Speed':
      return 'speed';
    case 'Docs':
    case 'Tests':
      return 'docs';
    default:
      return 'head';
  }
}

/** The review badge's words and tone. */
export function reviewBadge(
  review: FactoryReview | null,
  short = false
): {
  words: string;
  tone: 'ok' | 'no';
} {
  if (review === 'reviewed') return { words: 'CodeRabbit reviewed', tone: 'ok' };
  if (review === 'rate_limited') return { words: 'Rate limited', tone: 'no' };
  return { words: short ? 'Not reviewed' : 'Not reviewed by CodeRabbit', tone: 'no' };
}

/** A card's first footer line: how fast it went live, else how much changed, else that it passed. */
export function shipLine(entry: FactoryEntry): string {
  if (entry.live_seconds !== null && entry.live_seconds > 0)
    return `Pushed to live in ${Math.max(1, Math.round(entry.live_seconds / 60))} min`;
  if (entry.lines !== null && entry.lines > 0) return `${countOf(entry.lines)} lines changed`;
  return 'Passed the full test suite';
}

/** A card's second footer line: its tests, or "just landed" for the newest, which has not been counted yet. */
export function testsLine(entry: FactoryEntry, newest: boolean): string {
  if (entry.tests !== null && entry.tests > 0) return `${countOf(entry.tests)} tests passing`;
  return newest ? 'just landed' : 'Full suite green';
}
// #endregion card

// #region states
/** What a lane is doing, in the words its chip shows. */
export function stateWords(entry: FactoryEntry): string {
  switch (entry.state) {
    case 'queued':
      return 'Queued';
    case 'gate':
      return 'In the gate';
    case 'stopped':
      return 'Stopped by the gate';
    case 'live':
      return 'Shipped';
    case 'ended':
      return 'Ended';
    default:
      return 'Building now';
  }
}

/** A stage's mark: done, the one now, stopped there, or still to come. */
export type StageMark = 'done' | 'now' | 'stop' | 'next';

/** One of a lane's four stages. */
export type FactoryStage = { name: string; note: string; mark: StageMark };

/** The gate stage's note once a version has passed it. */
function passedNote(entry: FactoryEntry): string {
  const tests = entry.tests
    ? `${countOf(entry.tests)} tests passing. `
    : 'The full test suite passed. ';
  const review =
    entry.review === 'reviewed'
      ? 'CodeRabbit reviewed it.'
      : entry.review === 'rate_limited'
        ? 'CodeRabbit was rate limited and did not review it.'
        : 'CodeRabbit did not finish a review in time.';
  return tests + review;
}

/** The failed job, in words: "The browser job failed." */
export function failedWords(entry: { failed: string[] }): string {
  if (entry.failed.length === 0) return 'A check in the gate failed.';
  const jobs = entry.failed.slice(0, 3).join(', ');
  return `The ${jobs} ${entry.failed.length === 1 ? 'job' : 'jobs'} failed.`;
}

/** The four stages, each marked by where the lane is. */
export function stagesOf(entry: FactoryEntry): FactoryStage[] {
  const at = { queued: 0, building: 1, gate: 2, stopped: 2, ended: 2, live: 4 }[entry.state];
  const mark = (n: number): StageMark =>
    n < at
      ? 'done'
      : n > at
        ? 'next'
        : entry.state === 'stopped' || entry.state === 'ended'
          ? 'stop'
          : 'now';
  const gate =
    entry.state === 'live'
      ? passedNote(entry)
      : entry.state === 'stopped'
        ? `${failedWords(entry)} Nothing shipped; the lane goes back to Building for its fix.`
        : entry.state === 'ended'
          ? 'It ended without a version. Nothing shipped.'
          : entry.state === 'gate'
            ? 'The full test suite is running. Nothing is live yet.'
            : 'The full test suite, then CodeRabbit when it can';
  return [
    { name: 'Queued', note: 'Approved and given a slot', mark: mark(0) },
    {
      name: 'Building',
      note: at > 1 ? 'Claude wrote the code and its tests' : 'Claude writes the code and its tests',
      mark: mark(1),
    },
    { name: 'In the gate', note: gate, mark: mark(2) },
    {
      name: 'Live',
      note: entry.version ? `Version ${entry.version}` : 'A version number, and on this site',
      mark: mark(3),
    },
  ];
}

/** How many of the four stages are done, as the ring says it: "2 of 4". */
export function stagesDone(entry: FactoryEntry): number {
  return stagesOf(entry).filter((stage) => stage.mark === 'done').length;
}

/** The plan's step, when the lane's plan has one: "step 2 of 6 of its plan". */
export function planWords(entry: FactoryEntry): string | null {
  return entry.step !== null && entry.steps !== null
    ? `step ${entry.step} of ${entry.steps}`
    : null;
}

/**
 * The band's line, part by part: the builder, when it started, how long it has run (the one part drawn bold) and its
 * plan's step; the parts are joined with a middle dot.
 * @param entry the running lane
 * @param clockMs the clock the length is read at: now, or the last reading when the server is quiet
 */
export function bandLine(entry: FactoryEntry, clockMs: number): { text: string; bold: boolean }[] {
  const parts = [{ text: entry.model ?? 'Claude', bold: false }];
  if (entry.started_at) {
    parts.push({ text: `started ${clockOf(entry.started_at)}`, bold: false });
    parts.push({ text: lengthOf(clockMs - Date.parse(entry.started_at)), bold: true });
  }
  const plan = planWords(entry);
  if (plan) parts.push({ text: `${plan} of its plan`, bold: false });
  return parts;
}
// #endregion states

// #region lines
/** "6 of 30 versions shown · as of 2:58 PM Central". */
export function countLine(shown: number, view: FactoryView): string {
  return `${countOf(shown)} of ${versionsOf(view.versions)} shown · as of ${clockOf(view.as_of)} Central`;
}

/** The line under the cards: what shipped today and is not listed, or that nothing else did. */
export function unlistedLine(n: number): string {
  if (n <= 0) return 'Nothing else shipped today.';
  return n === 1
    ? '1 more version shipped today that is not listed here.'
    : `${countOf(n)} more versions shipped today that are not listed here.`;
}

/** A day's small line: "3 versions · 1 run stopped". */
export function dayCount(shipped: number, stopped: number): string {
  const runs = stopped > 0 ? ` · ${stopped} ${stopped === 1 ? 'run' : 'runs'} stopped` : '';
  return versionsOf(shipped) + runs;
}

/** A day's count line for the versions nobody listed. */
export function unlistedDayLine(n: number): string {
  return n === 1
    ? '1 more version shipped, not listed here.'
    : `${countOf(n)} more versions shipped, not listed here.`;
}

/** A day's count line for stopped runs of unlisted work. */
export function stoppedDayLine(n: number): string {
  return n === 1
    ? '1 gate run on unlisted work was stopped. Nothing shipped from it.'
    : `${countOf(n)} gate runs on unlisted work were stopped. Nothing shipped from them.`;
}

/** The home strip's words after its fixed start, and its link's: building now, else the last listed version. */
export function stripWords(view: FactoryView | null): { rest: string; go: string } | null {
  if (view === null) return null;
  if (view.running.length > 0 && !view.quiet)
    return { rest: '. It is building this site right now.', go: 'Watch →' };
  const last = view.last_listed;
  if (last?.version && last.landed_at)
    return {
      rest: `. Last shipped ${last.version} at ${clockOf(last.landed_at)}.`,
      go: 'See it →',
    };
  return { rest: '.', go: 'See it →' };
}
// #endregion lines
