/**
 * Does:      Draws the review route's first screen (ADR: The review route gives a reason before it asks, and ADR: The
 *            sales pages set the site's look) as the sales1120 picture draws it: the eyebrow, the claim, the lede, the
 *            lead that says what the site is (WhatThisIs, without its doors: the roles card already holds them), the
 *            first moves in order (See the work, the gold Resume (PDF), Talk about a role), the roles card under them
 *            with its five doors (Recommendations, About Steven, GitHub, LinkedIn, Blog), then four proof tiles (the
 *            team first, two from the record, one live from this build), each a door to its case card, in that order at
 *            every width (ADR: One layout on every page), and at the side the dark live
 *            panel, "TheYard, right now", over the one named quote and the home page head's second voice under it
 *            (levelanchor1208). Every button reports its action; See the work and the tiles' doors scroll down to the
 *            work and report work.
 *            The grid, the eyebrow, the title and the lede are the shared page head every landing view opens with.
 * Does not:  Read the API (useReviewReadings.ts and usePulse.ts do), hold the words (reviewVerdict.ts does) or lay out
 *            the head's grid (PageHead does).
 * Used by:   ReviewPage.tsx.
 */
import { useFirstSeen } from '../../../hooks/useFirstSeen';
import type { TestSummary } from '../../../lib/landingProof';
import type { NowRow } from '../../../lib/nowPanel';
import type { Recommendation } from '../../../lib/recommendations';
import { WORK_ID } from '../../../lib/reviewCases';
import type { ReviewAction } from '../../../lib/reviewProgress';
import {
  BOOK_ADDRESS,
  leadQuote,
  RECORD_TILES,
  RESUME_ADDRESS,
  ROLE_LINKS,
  TEAM_TILE,
  testsTile,
  VERDICT,
  type HeldQuality,
} from '../../../lib/reviewVerdict';
import { scrollToSection } from '../../../lib/sectionScroll';
import { VOICES } from '../../../lib/voices';
import { NowPanel } from '../../shared/NowPanel';
import { PageHead } from '../../shared/PageHead';
import { PdfMark } from '../../shared/PdfMark';
import { ProofTile } from '../../shared/ProofTile';
import { Voice } from '../../shared/Voice';
import { WhatThisIs } from '../../shared/WhatThisIs';
import { ReviewLeadQuote } from '../ReviewLeadQuote';
import { DoorIcon } from './DoorIcon';
import styles from './ReviewVerdict.module.css';

export function ReviewVerdict({
  summary,
  recommendations,
  quality,
  rightNow,
  asOf,
  onAction,
  onBook,
}: {
  summary: TestSummary | null;
  recommendations: Recommendation[] | null;
  /** The quality numbers this build held, or null when it has no reading of its own. */
  quality: HeldQuality;
  /** "TheYard, right now": the live panel's rows, each only when read; none, no panel. */
  rightNow: readonly NowRow[];
  /** "as of HH:MM" when the newest read of the pulse failed. */
  asOf: string | null;
  onAction: (action: ReviewAction) => void;
  /** Opens the booking sheet beside the email app. */
  onBook: () => void;
}) {
  const tiles = [TEAM_TILE, ...RECORD_TILES, testsTile(summary, quality)];
  const quote = leadQuote(recommendations);
  // The holder of the first move's arrow and the live panel's dot.
  const [holder] = useFirstSeen<HTMLDivElement>();

  return (
    <PageHead
      holder={holder}
      testId="review-verdict"
      eyebrow={VERDICT.eyebrow}
      title={
        <>
          {VERDICT.title[0]} <span className={styles.line}>{VERDICT.title[1]}</span>
        </>
      }
      titleId="review-title"
      titleClass={styles.title}
      lede={VERDICT.lede}
      framing={<WhatThisIs />}
      bodyClass={styles.main}
      sideLabel="Who vouches for him"
      sideMock="hero-side"
      sideClass={`${styles.side} ${styles.sideFill}`}
      side={
        <>
          <NowPanel
            id="live-now"
            title="TheYard, right now"
            live
            rows={rightNow}
            asOf={asOf}
            hook="live-panel"
          />
          <ReviewLeadQuote
            quote={quote}
            count={recommendations?.length ?? 0}
            onFollow={() => onAction('recommendations')}
            sideFill
          />
          <Voice
            name={VOICES.hero[1]}
            recommendations={recommendations}
            onFollow={() => onAction('recommendations')}
            hook="hero-voice"
            sideFill
          />
        </>
      }
    >
      <div className={`${styles.moves} ${styles.moveRow}`} data-mock="hero-moves" data-mk="moves">
        <a
          className={`op-pill-primary ${styles.proof}`}
          href={`#${WORK_ID}`}
          onClick={(event) => {
            onAction('work');
            scrollToSection(event, WORK_ID);
          }}
          data-action="review.work"
          data-testid="review-proof"
        >
          {VERDICT.primary}
          <span className="op-nudge" aria-hidden="true">
            ↓
          </span>
        </a>
        <a
          className="op-pill-resume"
          href={RESUME_ADDRESS}
          onClick={() => onAction('resume')}
          data-action="review.resume"
          data-testid="review-resume"
          data-mock="door-resume"
        >
          <PdfMark />
          {VERDICT.resume}
        </a>
        <a
          className={`op-pill-secondary ${styles.book}`}
          href={BOOK_ADDRESS}
          onClick={() => {
            onAction('book');
            onBook();
          }}
          data-action="review.book"
          data-testid="review-book"
        >
          {VERDICT.book}
        </a>
      </div>
      <section
        className={`${styles.roles} op-glass op-roles-row`}
        aria-label="Roles"
        data-mock="roles"
        data-mk="roles"
      >
        <p className={styles.rolesLine}>{VERDICT.roles}</p>
        <ul className={styles.roleLinks} aria-label="Go straight to" data-mock="doors">
          {ROLE_LINKS.map((link) => (
            <li key={link.key}>
              <a
                className={`op-pill-secondary ${styles.door}`}
                href={link.href}
                onClick={() => onAction(link.action)}
                data-action={`review.${link.action}`}
                data-mock="door"
                data-door={link.key}
              >
                <DoorIcon door={link.key} />
                {link.label}
              </a>
            </li>
          ))}
        </ul>
      </section>
      <ul
        className={`${styles.tiles} ${styles.tilesFour}`}
        aria-label="The proof"
        data-mock="hero-tiles"
        data-mk="tiles"
      >
        {tiles.map((tile) => (
          <ProofTile key={tile.key} tile={tile} onDoor={() => onAction('work')} />
        ))}
      </ul>
    </PageHead>
  );
}
