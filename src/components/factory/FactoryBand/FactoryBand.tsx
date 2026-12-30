/**
 * Does:      Draws the band at the top of the Live tab (ADR: The software factory is a page of its own): up to two
 *            listed lanes at work, newest first, each its picture with the moving belt, its stage's words, its title,
 *            its builder, start, running time and plan step, and the four stages as marks; when none is, the idle
 *            band that says what shipped last. A quiet server (no reading for three minutes) stops the belt and the
 *            clock and says when it last reported.
 * Does not:  Read the API (FactoryPage does) or word a stage (factoryWords.ts does).
 * Used by:   FactoryLive.
 */
import type { MouseEvent } from 'react';
import { unlistedAtWork, type FactoryEntry, type FactoryView } from '../../../lib/factory';
import { artOf, bandLine, clockOf, stagesOf, stateWords } from '../../../lib/factoryWords';
import { FactoryBadge } from '../FactoryBadge';
import { FactoryMedia } from '../FactoryMedia';
import styles from './FactoryBand.module.css';

/** A same-page link: a plain click moves the page, a modified one opens the address as a link does. */
function moved(event: MouseEvent, move: () => void) {
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
  event.preventDefault();
  move();
}

function Running({
  entry,
  quiet,
  clockMs,
  onOpen,
}: {
  entry: FactoryEntry;
  quiet: boolean;
  clockMs: number;
  onOpen: (key: string) => void;
}) {
  return (
    <a
      className={`op-glass op-inset ${styles.band}`}
      href={`/?view=factory&lane=${entry.key}`}
      onClick={(event) => moved(event, () => onOpen(entry.key))}
    >
      <FactoryMedia
        kind={artOf(entry.area)}
        chip={null}
        on
        moving={!quiet}
        fit="meet"
        size="band"
      />
      <div className={styles.body}>
        <span className={styles.at}>{stateWords(entry)}</span>
        <h2 className={styles.title}>{entry.title}</h2>
        <p className={styles.line}>
          {bandLine(entry, clockMs).map((part, n) => (
            <span key={part.text}>
              {n > 0 && ' · '}
              {part.bold ? <b>{part.text}</b> : part.text}
            </span>
          ))}
        </p>
        {(quiet || entry.attempt > 1) && (
          <p className={styles.marks}>
            {quiet && <FactoryBadge tone="no">No reading for 3 min</FactoryBadge>}
            {entry.attempt > 1 && <FactoryBadge tone="plain">Attempt {entry.attempt}</FactoryBadge>}
          </p>
        )}
        <ol className={styles.mini}>
          {stagesOf(entry).map((stage, n) => (
            <li key={stage.name} className={styles[stage.mark]}>
              <i>{stage.mark === 'done' ? '✓' : n + 1}</i>
              {stage.name}
            </li>
          ))}
        </ol>
      </div>
    </a>
  );
}

/** When nothing listed is building: what shipped last, and how many unlisted lanes building this site are at work. */
function Idle({ view }: { view: FactoryView }) {
  const last = view.last_listed;
  // The same count the In progress tag reads: lanes building this site, never the box's media or job-hunt work.
  const unlisted = unlistedAtWork(view);
  return (
    <div className={`op-glass op-inset ${styles.band}`}>
      <FactoryMedia kind={last ? artOf(last.area) : 'head'} chip={null} fit="meet" size="band" />
      <div className={styles.body}>
        <span className={`${styles.at} ${styles.idle}`}>Idle</span>
        <h2 className={styles.title}>No listed lane is building right now</h2>
        <p className={styles.line}>
          {last?.version && last.landed_at
            ? `Last shipped ${last.version}, ${last.title}, at ${clockOf(last.landed_at)}.`
            : 'Every version still passes the full test suite before it ships.'}
          {unlisted > 0 &&
            ` ${unlisted} unlisted ${unlisted === 1 ? 'lane is' : 'lanes are'} at work.`}
        </p>
      </div>
    </div>
  );
}

export function FactoryBand({
  view,
  quiet,
  now,
  onOpen,
}: {
  view: FactoryView;
  quiet: boolean;
  now: number;
  onOpen: (key: string) => void;
}) {
  // A quiet server's clock stops at its last reading, so the running time never counts past what is known.
  const clockMs = quiet && view.reading_at ? Date.parse(view.reading_at) : now;
  const lanes = view.running.slice(0, 2);
  return (
    <div className={styles.bands} data-mock="factory-band">
      {lanes.length === 0 ? (
        <Idle view={view} />
      ) : (
        lanes.map((entry) => (
          <Running key={entry.key} entry={entry} quiet={quiet} clockMs={clockMs} onOpen={onOpen} />
        ))
      )}
      {quiet && view.reading_at && (
        <p className={styles.quiet}>
          The server last reported at {clockOf(view.reading_at)}. The belt and the clock stop until
          it reports again; the history below is still current.
        </p>
      )}
    </div>
  );
}
