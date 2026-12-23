/**
 * Does:      Draws the block that says what the site is, on both sales pages' first screen under the hello or the lede
 *            (ADR: The site says what it is on its first screen), as the identity1210 redraw draws it: one glass tile
 *            with the lead, "What this is:" in bold, and with doors the six doors under it, each a gold square (its
 *            place in the wave handed to the CSS as --i), its label and the line under it with the page's live counts
 *            filled in. A door that leaves the site opens a new tab. The home page draws the doors; the review route
 *            draws the lead alone, its roles row already holding the doors.
 * Does not:  Hold a word (whatThisIs.ts does), read an answer (the page hands the counts in) or place itself (PageHead's
 *            framing slot does).
 * Used by:   LandingHead.tsx, ReviewVerdict.tsx.
 */
import type { CSSProperties } from 'react';
import {
  doorLine,
  WHAT_THIS_IS,
  WHAT_THIS_IS_DOORS,
  type WhatThisIsCounts,
} from '../../../lib/whatThisIs';
import styles from './WhatThisIs.module.css';

/** Before any answer: every line reads without its count. */
const UNREAD: WhatThisIsCounts = { recommendations: '', posts: '', records: '', vehicles: '' };

export function WhatThisIs({
  doors = false,
  counts = UNREAD,
  prefix = 'landing',
}: {
  /** Draws the six doors under the lead; without it the lead stands alone. */
  doors?: boolean;
  /** The live counts in words, "" for one not read yet. */
  counts?: WhatThisIsCounts;
  /** What every press reports, before ".whatthis.<door>": landing or review. */
  prefix?: 'landing' | 'review';
}) {
  return (
    <div className={`op-glass op-tile ${styles.block}`} data-mock="whatthis">
      <p className={styles.lead} data-mock="whatthis-lead">
        <strong>{WHAT_THIS_IS.label}</strong> {WHAT_THIS_IS.lead}
      </p>
      {doors && (
        <ul className={styles.list} data-mock="whatthis-list">
          {WHAT_THIS_IS_DOORS.map((door, index) => (
            <li
              key={door.key}
              className={styles.item}
              data-mock="whatthis-item"
              data-key={door.key}
            >
              <span
                className={styles.square}
                data-mock="whatthis-square"
                aria-hidden="true"
                style={{ '--i': index } as CSSProperties}
              />
              <a
                className={styles.link}
                data-mk="door"
                href={door.href}
                target={door.outside ? '_blank' : undefined}
                rel={door.outside ? 'noreferrer' : undefined}
                data-action={`${prefix}.whatthis.${door.key}`}
              >
                <strong>{door.label}</strong>
                <span className={styles.say}>
                  {doorLine(door.line, counts).map((part, index) =>
                    part.count ? (
                      <span key={index} data-mock="whatthis-count">
                        {part.text}
                      </span>
                    ) : (
                      part.text
                    )
                  )}
                </span>
              </a>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
