/**
 * Does:      Draws the home page's head (profileaudit1127, H1 to H4; ADR-082 and ADR-142, the addenda on the head with
 *            his face) through the shared page head the review route, About and the blog open with: the name line, the
 *            review route's claim as the page's one h1, his photo beside "Hi, I'm Steve.", three proof tiles, the team
 *            first and the two from the record (each a door to its case on the review route), the four moves (Check my
 *            work, the resume, Book 20 minutes and the live auction, the fourth pill; before the tiles on a phone), and
 *            at the side the two colleagues the head names (voices.ts, hero), the first as the lead quote and the
 *            second as a voice, over the newest post. The primary move's arrow nudges right when the moves are first
 *            seen.
 * Does not:  Read the API (the page hands in the one recommendations answer), hold a word (reviewVerdict.ts,
 *            landingMoves.ts, hello.ts and voices.ts do) or lay out the grid (PageHead does); its title, tiles and side
 *            take the review route's own rules (ReviewVerdict.module.css), as the picture draws them.
 * Used by:   Landing.tsx.
 */
import type { MouseEvent } from 'react';
import { useFirstSeen } from '../../../hooks/useFirstSeen';
import { MOVES } from '../../../lib/landingMoves';
import type { Recommendation } from '../../../lib/recommendations';
import { REVIEW_ADDRESS } from '../../../lib/reviewStops';
import { BOOK_ADDRESS, RECORD_TILES, TEAM_TILE, VERDICT } from '../../../lib/reviewVerdict';
import { plainClick } from '../../../lib/sectionScroll';
import { VOICES, voiceOf } from '../../../lib/voices';
import { LINKS } from '../../../library/sections';
import { ReviewLeadQuote } from '../../review/ReviewLeadQuote';
import verdict from '../../review/ReviewVerdict/ReviewVerdict.module.css';
import { PageHead } from '../../shared/PageHead';
import { PdfMark } from '../../shared/PdfMark';
import { ProofTile } from '../../shared/ProofTile';
import { Voice } from '../../shared/Voice';
import { HelloLine } from '../HelloLine';
import { NewestPost } from '../NewestPost';
import styles from '../Landing/Landing.module.css';

/** A press on a part that counts itself by its address: nothing more to report. */
const counted = () => {};

/** Opens a view in place on a plain click; the address stays a real one for a crawler and a new tab. */
const inPlace = (open: () => void) => (event: MouseEvent<HTMLAnchorElement>) => {
  if (!plainClick(event)) return;
  event.preventDefault();
  open();
};

export function LandingHead({
  recommendations,
  onOpenReview,
  onOpenInventory,
  onOpenBlog,
  onBook,
  titleLevel = 'h1',
}: {
  /** The page's one /api/recommendations answer, or null before it arrives (the server's draw already has it). */
  recommendations: Recommendation[] | null;
  onOpenReview: () => void;
  onOpenInventory: () => void;
  onOpenBlog: (slug: string | null) => void;
  /** Opens the booking sheet beside the email app. */
  onBook: () => void;
  /** h2 while a document's window is open over the page, whose title is then the page's one h1. */
  titleLevel?: 'h1' | 'h2';
}) {
  // The holder of the primary move's nudge.
  const [moves] = useFirstSeen<HTMLDivElement>();
  const [lead, voice] = VOICES.hero;
  return (
    <PageHead
      testId="landing-head"
      eyebrow={VERDICT.eyebrow}
      eyebrowTestId="landing-name"
      title={
        <>
          {VERDICT.title[0]} <span className={verdict.line}>{VERDICT.title[1]}</span>
        </>
      }
      titleId="landing-title"
      titleClass={verdict.title}
      titleLevel={titleLevel}
      greeting={<HelloLine />}
      sideLabel="Who vouches for him"
      sideMock="hero-side"
      sideClass={`${verdict.side} ${styles.heroSide}`}
      side={
        <>
          <ReviewLeadQuote
            quote={voiceOf(recommendations, lead)}
            count={recommendations?.length ?? 0}
            onFollow={counted}
            testId="landing-lead-quote"
            action="landing.recommendations"
          />
          <Voice
            name={voice}
            recommendations={recommendations}
            onFollow={counted}
            hook="hero-voice"
          />
          <NewestPost onOpenBlog={onOpenBlog} />
        </>
      }
    >
      <ul
        className={`${verdict.tiles} ${styles.homeProof}`}
        aria-label="The proof"
        data-mock="home-proof"
      >
        {[TEAM_TILE, ...RECORD_TILES].map((tile) => (
          <ProofTile key={tile.key} tile={tile} onDoor={counted} leaves action="landing.work" />
        ))}
      </ul>
      <div ref={moves} className={styles.moves} data-mock="home-moves" data-testid="landing-moves">
        <a
          className={`op-pill-primary ${styles.primaryMove}`}
          href={REVIEW_ADDRESS}
          onClick={inPlace(onOpenReview)}
          data-testid="landing-primary"
        >
          {MOVES.primary}
          <span className="op-nudge-x" aria-hidden="true">
            →
          </span>
        </a>
        <a
          className="op-pill-resume"
          href={LINKS.resume.href}
          target="_blank"
          rel="noreferrer"
          data-testid="landing-resume"
        >
          <PdfMark />
          {MOVES.resume}
        </a>
        <a
          className={`op-pill-secondary ${styles.move}`}
          href={BOOK_ADDRESS}
          onClick={onBook}
          data-action="landing.book"
          data-testid="landing-book"
        >
          {MOVES.book}
        </a>
        <a
          className={`op-pill-secondary ${styles.move}`}
          href="/?view=inventory"
          onClick={inPlace(onOpenInventory)}
          data-testid="landing-inventory"
        >
          {MOVES.inventory}
        </a>
      </div>
    </PageHead>
  );
}
