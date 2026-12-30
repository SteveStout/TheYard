/**
 * Does:      Draws the Gates tab's "Every release, and what proves it" (ADR: The factory page leads with the gates):
 *            how many releases carry their own test record and since when they name their run, the one record with a
 *            failed test, a square a release (oldest first, a picture and not links) with its legend, how many
 *            carried their Cosmos DB passes, where signed proof starts, and the newest releases, each a link to its
 *            page, with Show 20 older releases adding rows in place.
 * Does not:  Word anything (gateTab.ts does) or read the newest answer (FactoryGates hands it in); it reads older rows
 *            on request, once each.
 * Used by:   FactoryGates.
 */
import { useState, type MouseEvent } from 'react';
import { releasesOnce } from '../../../hooks/useReleases';
import type { GateCard, ReleasesAnswer } from '../../../lib/gates';
import { releaseLine, squaresOf } from '../../../lib/gateTab';
import { numberOf, whenOf } from '../../../lib/gateWords';
import styles from './ProofWall.module.css';

/** How many older releases one press adds. */
const OLDER = 20;

/** The version after one, in its fourth number: the first release the refusal held. */
const nextOf = (version: string): string =>
  version.replace(/\d+$/, (last) => String(Number(last) + 1));

function Release({ card, onOpen }: { card: GateCard; onOpen: (version: string) => void }) {
  const click = (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    onOpen(card.version);
  };
  return (
    <li>
      <a
        className={styles.release}
        href={`/?view=factory&release=${card.version}`}
        onClick={click}
        data-mock="proof-release"
      >
        <b>{card.version}</b>
        <span className={styles.at}>{card.ran_at ? whenOf(card.ran_at) : 'no record'}</span>
        <span className={styles.line}>{releaseLine(card)}</span>
        <span className={styles.chips}>
          <span className={styles.chip} data-has={card.suites !== null}>
            {card.suites !== null ? '✓ ' : ''}Results
          </span>
          <span className={styles.chip} data-has={card.run_id !== null}>
            {card.run_id !== null ? '✓ ' : ''}Run
          </span>
        </span>
        <span className={styles.go} aria-hidden="true">
          ›
        </span>
      </a>
    </li>
  );
}

export function ProofWall({
  answer,
  onOpenRelease,
}: {
  answer: ReleasesAnswer;
  onOpenRelease: (version: string) => void;
}) {
  const [older, setOlder] = useState<{ rows: GateCard[]; more: boolean } | null>(null);
  const [reading, setReading] = useState(false);
  const rows = [...answer.rows, ...(older?.rows ?? [])];
  const more = older?.more ?? answer.more;
  const kinds = squaresOf(answer.squares);
  const counts = answer.counts;
  const failed = counts.failed;
  const showOlder = async () => {
    const last = rows[rows.length - 1];
    if (!last || reading) return;
    setReading(true);
    const page = await releasesOnce({ before: last.version, count: OLDER });
    setReading(false);
    if (page !== null) setOlder({ rows: [...(older?.rows ?? []), ...page.rows], more: page.more });
  };
  return (
    <section
      className={`op-glass ${styles.wall}`}
      data-mock="proof-section"
      aria-labelledby="proof-title"
    >
      <h2 id="proof-title" className={styles.title}>
        Every release, and what proves it
      </h2>
      <p>
        <b>
          {numberOf(counts.with_record)} of {numberOf(counts.releases)} releases
        </b>{' '}
        since {counts.first} carry the gate&apos;s test record inside their own commit.
        {counts.first_run && ` Since ${counts.first_run} each one also names its run on GitHub.`} A
        release with a failed test is refused.
      </p>
      {failed.length > 0 && (
        <p data-mock="proof-failed">
          {failed.length === 1
            ? `One saved record, ${failed[0]}, shows a failed test: the wrong attempt's report was saved.`
            : `${numberOf(failed.length)} saved records show a failed test: ${failed.join(', ')}.`}{' '}
          Since {nextOf(failed[failed.length - 1]!)} a record with a failure is refused.
        </p>
      )}
      <div
        className={styles.squares}
        data-mock="proof-wall"
        role="img"
        aria-label={`${numberOf(counts.releases)} releases, one square each`}
      >
        {[...answer.squares].map((kind, at) => (
          <span key={at} className={styles.cell} data-kind={kind} data-mock="proof-cell" />
        ))}
      </div>
      <ul className={styles.legend}>
        {kinds.map((each) => (
          <li key={each.kind}>
            <span className={styles.cell} data-kind={each.kind} aria-hidden="true" /> {each.words}:{' '}
            <b>{numberOf(each.count)}</b>
          </li>
        ))}
      </ul>
      <p className={styles.small}>One square is one release, oldest first.</p>
      <p data-mock="proof-carried">
        In {numberOf(counts.carried)} releases the Cosmos DB passes were carried from an earlier
        release because nothing they read had changed. Each release says which.
      </p>
      <p>
        {counts.first_signed
          ? `A public signed proof from GitHub starts with ${counts.first_signed}${counts.attested > 0 ? `; it is read for ${numberOf(counts.attested)} so far` : ''}. It cannot be added to past ones.`
          : 'A public signed proof from GitHub starts with a later release. It cannot be added to past ones.'}
      </p>
      <h3 className={styles.sub}>Latest releases</h3>
      <ol className={styles.releases}>
        {rows.map((card) => (
          <Release key={card.version} card={card} onOpen={onOpenRelease} />
        ))}
      </ol>
      {more && (
        <button
          type="button"
          className={styles.more}
          onClick={() => void showOlder()}
          disabled={reading}
          data-mock="proof-more"
        >
          Show {OLDER} older releases
        </button>
      )}
    </section>
  );
}
