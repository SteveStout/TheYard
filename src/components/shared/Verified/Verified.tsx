/**
 * Does:      Draws 01 Verified on both sales pages, right under the first screen (ADR-142, the addendum on Verified;
 *            ADR-082 and ADR-138, the addenda on each page's order): the shared section head, then one glass card with
 *            his photo in a teal ring with a check as one link to his LinkedIn profile and his line under it, beside the
 *            proof (Identity by LinkedIn, the Code row once commits on main are signed, the Running system with the live
 *            version, then Who I am with its door to About Steven), and one plain line over a gold rule that scrolls on
 *            to the next block. On a phone the seal sits on top and each row is its label, one bold line and its doors.
 * Does not:  Hold a word or a switch (verified.ts does), ask which build runs (App.tsx hands the answer in), or count a
 *            press beyond its data-action: the review route's "opened" and "seen" counts stay as they are.
 * Used by:   Landing.tsx, ReviewPage.tsx.
 */
import type { ReactNode } from 'react';
import { HELLO_PHOTO } from '../../../lib/hello';
import { scrollToSection } from '../../../lib/sectionScroll';
import {
  IDENTITY_SENTENCE,
  RUNNING_FACT,
  VERIFIED,
  VERIFIED_ID,
  VERIFIED_SWITCHES,
  verifiedRows,
  type VerifiedDoor,
  type VerifiedRow,
  type VerifiedSwitches,
} from '../../../lib/verified';
import work from '../../review/ReviewWork/ReviewWork.module.css';
import { SectionHead } from '../SectionHead';
import styles from './Verified.module.css';

/** Each row's icon, drawn in the row's teal; none of them is read out. */
const ICONS: Record<VerifiedRow['key'], ReactNode> = {
  identity: (
    <>
      <rect x="3" y="5" width="18" height="14" rx="2" />
      <circle cx="9" cy="11" r="2.2" />
      <path d="M5.8 16c.6-1.6 1.8-2.4 3.2-2.4s2.6.8 3.2 2.4" />
      <path d="M14.5 10h4M14.5 13.5h3" />
    </>
  ),
  code: (
    <>
      <path d="M8 7l-5 5 5 5M16 7l5 5-5 5" />
      <path d="M13.5 4l-3 16" />
    </>
  ),
  running: <path d="M3 12h4l2.5-6 4 12 2.5-6H21" />,
  about: (
    <>
      <circle cx="12" cy="8" r="3.6" />
      <path d="M5 20c.8-3.8 3.6-5.6 7-5.6s6.2 1.8 7 5.6" />
    </>
  ),
};

/** The seal's photo: the head's own two cuts, drawn 120 px inside the ring (86 on a phone). */
const SEAL_SIZES = '(max-width: 639.98px) 86px, 120px';

export function Verified({
  testId,
  number,
  className,
  next,
  version,
  prefix,
  switches = VERIFIED_SWITCHES,
}: {
  /** The section's test id on its page: landing-verified or review-verified. */
  testId: string;
  /** Its place on the page, drawn as the section head's badge. */
  number: string;
  /** The page's own section rule, so it takes that page's gaps and edges. */
  className: string;
  /** The id of the block the way on lands on. */
  next: string;
  /** The version the Running system row prints (verified.ts liveVersion). */
  version: string;
  /** What every press reports, before ".verified.<door>": landing or review. */
  prefix: 'landing' | 'review';
  /** The two switches; the file's unless a test hands others in. */
  switches?: VerifiedSwitches;
}) {
  const rows = verifiedRows(switches, IDENTITY_SENTENCE, version);
  const door = (entry: VerifiedDoor) => (
    <a
      key={entry.key}
      className={`op-door ${styles.door}`}
      href={entry.href}
      target={entry.outside ? '_blank' : undefined}
      rel={entry.outside ? 'noreferrer' : undefined}
      data-mock="verified-door"
      data-door={entry.key}
      data-action={`${prefix}.verified.${entry.key}`}
    >
      {entry.label}
      <i aria-hidden="true">{entry.outside ? '↗' : '→'}</i>
    </a>
  );
  return (
    <section
      id={VERIFIED_ID}
      className={className}
      aria-labelledby={`${testId}-title`}
      data-mock="verified"
      data-testid={testId}
    >
      <SectionHead id={`${testId}-title`} number={number} title={VERIFIED.title} seen />
      <div className={work.cases}>
        <div className={`op-glass ${styles.card}`} data-mock="verified-card">
          <div className={styles.who} data-mock="verified-who">
            <a
              className={styles.seal}
              href={rows[0]!.doors[0]!.href}
              target="_blank"
              rel="noreferrer"
              aria-label={VERIFIED.seal}
              data-mock="verified-seal"
              data-action={`${prefix}.verified.seal`}
            >
              <img
                src={HELLO_PHOTO.src}
                srcSet={HELLO_PHOTO.srcSet}
                sizes={SEAL_SIZES}
                width={168}
                height={168}
                alt={VERIFIED.photoAlt}
                loading="lazy"
                decoding="async"
              />
              <span className={styles.check} data-mock="verified-check" aria-hidden="true">
                <svg viewBox="0 0 12 12" aria-hidden="true">
                  <path d="M2.5 6.2l2.3 2.3 4.7-5" />
                </svg>
              </span>
            </a>
            <p className={styles.claim} data-mock="verified-claim">
              {VERIFIED.claim}
            </p>
          </div>
          <div className={styles.proof} data-mock="verified-proof">
            <ul className={styles.rows} data-mock="verified-rows" aria-label={VERIFIED.list}>
              {rows.map((row) => (
                <li
                  key={row.key}
                  className={styles.row}
                  data-mock="verified-row"
                  data-row={row.key}
                  data-phone={row.version === undefined ? undefined : 'fact'}
                >
                  <span className={styles.icon} data-mock="verified-icon" aria-hidden="true">
                    <svg viewBox="0 0 24 24" aria-hidden="true">
                      {ICONS[row.key]}
                    </svg>
                  </span>
                  <div className={styles.words} data-mock="verified-words">
                    <p className={styles.label} data-mock="verified-label">
                      {row.label}
                    </p>
                    <h3 className={styles.head} data-mock="verified-head">
                      {row.head}
                    </h3>
                    <p className={styles.line} data-mock="verified-line">
                      {row.version === undefined ? (
                        row.line
                      ) : (
                        <>
                          <span data-mock="verified-fact">
                            {RUNNING_FACT[0]}
                            <strong data-mock="verified-version">{row.version}</strong>
                            {RUNNING_FACT[1]}
                          </span>{' '}
                          <span className={styles.more} data-mock="verified-more">
                            {row.line}
                          </span>
                        </>
                      )}
                    </p>
                  </div>
                  <p className={styles.links} data-mock="verified-links">
                    {row.doors.map(door)}
                  </p>
                </li>
              ))}
            </ul>
            <a
              className={styles.next}
              href={`#${next}`}
              onClick={(event) => scrollToSection(event, next)}
              data-mock="verified-next"
              data-action={`${prefix}.verified.next`}
            >
              {VERIFIED.next}
              <span aria-hidden="true">↓</span>
            </a>
          </div>
        </div>
      </div>
    </section>
  );
}
