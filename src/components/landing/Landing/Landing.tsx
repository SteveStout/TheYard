import { lazy, Suspense, useEffect, useState, useSyncExternalStore, type MouseEvent } from 'react';
import { useReviewReadings } from '../../../hooks/useReviewReadings';
import { INTRO } from '../../../lib/intro';
import { landingHealth, storesUp, type LandingHealth } from '../../../lib/landingHealth';
import {
  DOCK_REVIEW,
  LANDING_CLOSE,
  MOVES,
  SECTION_NUMBERS,
  START_HERE,
} from '../../../lib/landingMoves';
import { landingTiles, type LandingTile as LandingTileEntry } from '../../../lib/siteMap';
import type { DocKey } from '../../../library/documents';
import { LINKS, MENUS } from '../../../library/sections';
import { AiTeams } from '../../shared/AiTeams';
import { Verified } from '../../shared/Verified';
import { Strengths } from '../../shared/Strengths';
import { Hook } from '../../shared/Hook';
import { SectionHead } from '../../shared/SectionHead';
import { QualityTrend } from '../../shared/QualityTrend';
import { hookFor, hookTrend, landingLines, stoppedLine } from '../../../lib/pageHooks';
import { centralDay, releasesInLastSevenDays } from '../../../lib/releaseFacts';
import RELEASES from 'virtual:release-facts';
import { ProofStrip } from '../ProofStrip';
import { PulseBand } from '../PulseBand';
import { TechStackSummary } from '../TechStack';
import { LatestPosts } from '../LatestPosts';
import { LandingVoices } from '../LandingVoices';
import { LandingTile } from '../LandingTile';
import { LandingHead } from '../LandingHead';
import { REVIEW_ADDRESS } from '../../../lib/reviewStops';
import { BookSheet } from '../../review/BookSheet';
import { ReviewClose } from '../../review/ReviewClose';
import { ReviewDock } from '../../review/ReviewDock';
import styles from './Landing.module.css';
import { request } from '../../../lib/request';
import { liveVersion, type RunningVersion } from '../../../lib/verified';
import { useLandOnSection } from '../../../hooks/useLandOnSection';
import { STRENGTHS_TITLE_ID } from '../../../lib/strengths';
import { HOME_STEPS } from '../../../lib/pathSteps';

/**
 * The landing page: what the address opens with no query (ADR-082, the addendum on the home page's order). It opens
 * with the shared page head the review route, About and the blog open with (ADR-142, the addendum on the head with his
 * face; LandingHead): the name line, the review route's claim as the page's one heading, his photo beside his hello,
 * two proof tiles from the record, the four moves (Check my work, the resume, Talk about a role, the auction demo), and
 * at the side two colleagues over the newest post. Under it 01 Verified, the section both sales pages open with
 * under their first screen (ADR-142, the addendum on Verified): his photo as a seal, Identity by LinkedIn and the
 * running version. Then 02 Strengths, the ten strengths each with its proof and its door (ADR-142, the addendum on
 * Strengths), the same section the review route and About carry. Then the gate card, what was the first screen
 * kept whole as one glass card (ADR-132, the addendum on the gate card): the hook's sentence as its h2, who built it
 * in one sentence, the hook's sentences, and the Quality page's first chart drawn from the history the build carries,
 * with its link. Then the live readings (ADR-100); 03 Start here, four doors in one row with what each costs; 04
 * Where teams are heading, the case both sales pages carry; the blog's Latest posts beside three more named voices
 * and the way to all of them; the build, the gate's three figures and the stack's summary with the way to the whole
 * table on its own page; the small tiles under their groups, drawn from the same site map the sidebar is drawn from
 * (src/lib/siteMap.ts), Sign in and Admin left to the sidebar; and the close, the page's last section. On a phone a
 * dock keeps the next step in reach once the moves have scrolled away, and from the moves on the numbered path names
 * the eleven steps (ADR: One layout on every page, PathBar loaded after the first screen), each section holding the
 * anchor its step scrolls to. Every section has the page's one width and one
 * gap. It takes the sales pages' look (ADR: The sales pages set the site's look): the live readings are the dark live
 * panel on its side, every group opens with the shared section head and its number, 01 to 10, and the close asks the
 * review route's question under 11.
 */
/** The day never changes under a mounted page in a way worth a redraw, so nothing is subscribed. */
// The numbered path is loaded after the first screen, as the review route loads it, so no first screen grows.
const PathBar = lazy(() =>
  import('../../shared/PathBar').then((module) => ({ default: module.PathBar }))
);

const noSubscription = () => () => {};
const visitorsDay = () => centralDay(new Date());
const buildsDay = () => RELEASES.builtOn;
const inBrowser = () => true;
const notYet = () => false;

const HOOK = hookFor('landing');
const HOOK_TREND = hookTrend(HOOK);

/** A plain click, which the page answers itself; any other keeps the browser's own meaning. */
const plainClick = (event: MouseEvent) =>
  !(event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0);

/** Opens a view in place on a plain click; the address stays a real one for a crawler and a new tab. */
const inPlace = (open: () => void) => (event: MouseEvent<HTMLAnchorElement>) => {
  if (!plainClick(event)) return;
  event.preventDefault();
  open();
};

export function Landing({
  accountLabel,
  onOpenInventory,
  onOpenFactory,
  onOpenAccount,
  onOpenAdmin,
  onOpenDoc,
  onOpenBlog,
  onOpenReview,
  build,
  covered = false,
}: {
  accountLabel: string;
  onOpenInventory: () => void;
  /** Opens the software factory (the strip under Check my work). */
  onOpenFactory: () => void;
  onOpenAccount: () => void;
  onOpenAdmin: () => void;
  onOpenDoc: (key: DocKey) => void;
  onOpenBlog: (slug: string | null) => void;
  onOpenReview: () => void;
  /** The running build as the API reports it (App.tsx's one read), null until it answers. */
  build: RunningVersion;
  /** A document's window is open over the page (?doc=), so its title, not the claim, is the page's one h1. */
  covered?: boolean;
}) {
  const { doors, explore } = landingTiles();
  const [health, setHealth] = useState<LandingHealth>('reading');
  const [stores, setStores] = useState<{ up: number; of: number } | null>(null);
  const [booking, setBooking] = useState(false);
  const { summary, recommendations } = useReviewReadings();
  // The week's releases, counted from the day the build ran while the page drawn ahead of a visit is taken over, so
  // the two draws agree, then from the visitor's own Central day (ADR-132).
  const today = useSyncExternalStore(noSubscription, visitorsDay, buildsDay);
  const releases = releasesInLastSevenDays(RELEASES.days, today);
  // The numbered path waits until the browser has taken the page over: the build draws this page with renderToString,
  // which cannot wait for a part loaded later, so the drawn page carries none and the first draw here matches it.
  const takenOver = useSyncExternalStore(noSubscription, inBrowser, notYet);
  const lines = landingLines(HOOK, releases);
  // A tagged address that names a section (…#verified, #case-conway) lands on it after the first draw.
  useLandOnSection();
  useEffect(() => {
    let live = true;
    request('/api/health', undefined, { background: true })
      .then((r) => (r.ok ? (r.json() as Promise<{ status?: unknown; checks?: unknown }>) : null))
      .catch(() => null)
      .then((answer) => {
        if (!live) return;
        setHealth(landingHealth(answer));
        setStores(storesUp(answer));
      });
    return () => {
      live = false;
    };
  }, []);

  const opens = { onOpenInventory, onOpenAccount, onOpenAdmin, onOpenDoc, onOpenReview };
  const tile = (entry: LandingTileEntry, large: boolean) => (
    <LandingTile
      key={entry.kind === 'section' ? entry.section.menu : entry.action.key}
      entry={entry}
      large={large}
      accountLabel={accountLabel}
      health={health}
      open={opens}
    />
  );

  return (
    <>
      <section className={styles.landing} aria-labelledby="landing-title" data-testid="landing">
        <LandingHead
          recommendations={recommendations}
          onOpenReview={onOpenReview}
          onOpenInventory={onOpenInventory}
          onOpenFactory={onOpenFactory}
          onOpenBlog={onOpenBlog}
          onBook={() => setBooking(true)}
          titleLevel={covered ? 'h2' : 'h1'}
        />
        <Verified
          testId="landing-verified"
          number={SECTION_NUMBERS.verified}
          className={styles.section}
          next={STRENGTHS_TITLE_ID}
          version={liveVersion(build, RELEASES.version)}
          prefix="landing"
        />
        <Strengths number={SECTION_NUMBERS.strengths} className={styles.section} prefix="landing" />
        <Hook
          page="landing"
          lines={lines}
          headingId="landing-gate-title"
          headingLevel="h2"
          mock="gate-card"
          caption={HOOK.chart ? `${HOOK.chart.label}, ${HOOK.chart.direction}` : undefined}
          figure={HOOK_TREND && <QualityTrend data={HOOK_TREND} />}
          link={HOOK.link}
          onLink={inPlace(() => onOpenDoc('quality'))}
          split={{ lede: INTRO.sentence }}
        />
        <PulseBand onOpenDoc={onOpenDoc} />
        <section
          id="start"
          className={styles.section}
          aria-labelledby="landing-start"
          data-mock="start"
          data-testid="landing-start"
        >
          <SectionHead id="landing-start" number={SECTION_NUMBERS.start} title={START_HERE} />
          <ul className={styles.doors}>{doors.map((entry) => tile(entry, true))}</ul>
        </section>
        <AiTeams
          testId="landing-ai-teams"
          number={SECTION_NUMBERS.aiTeams}
          action="landing.aiteams"
          className={styles.section}
          onOpenDoc={onOpenDoc}
        />
        <section className={styles.pv} aria-label="Posts and voices">
          <LatestPosts onOpenBlog={onOpenBlog} />
          <LandingVoices recommendations={recommendations} />
        </section>
        <section
          id="tech-stack"
          className={`${styles.section} ${styles.build}`}
          aria-labelledby="landing-stack"
          data-mock="stack"
          data-testid="landing-build"
        >
          <SectionHead
            id="landing-stack"
            number={SECTION_NUMBERS.stack}
            title={MENUS.stack.label}
          />
          <div className={styles.buildRow}>
            <ProofStrip summary={summary} stores={stores} />
            <TechStackSummary />
          </div>
          {/* The last release the gate turned back (G5), under the stack's header. Left out when none is kept. */}
          {RELEASES.stopped && (
            <p className={styles.stopped} data-testid="landing-stopped">
              {stoppedLine(RELEASES.stopped)}
            </p>
          )}
        </section>
        <div className={styles.explore} data-testid="landing-wide">
          {explore.map((group) => (
            <section
              key={group.key}
              id={group.key}
              className={styles.group}
              aria-labelledby={`landing-group-${group.key}`}
              data-mock={group.key === 'who' ? 'who' : undefined}
              data-testid={`landing-group-${group.key}`}
            >
              <SectionHead
                id={`landing-group-${group.key}`}
                number={SECTION_NUMBERS[group.key]}
                title={group.label}
              />
              <ul className={styles.small}>{group.tiles.map((entry) => tile(entry, false))}</ul>
            </section>
          ))}
        </div>
        <ReviewClose
          onAction={() => {}}
          onBook={() => setBooking(true)}
          ask={LANDING_CLOSE}
          heading={LANDING_CLOSE.label}
        />
      </section>
      <ReviewDock
        watch='[data-testid="landing-primary"]'
        hidden={booking}
        moves={[
          { label: DOCK_REVIEW, href: REVIEW_ADDRESS, onClick: inPlace(onOpenReview) },
          { label: MOVES.resume, href: LINKS.resume.href, onClick: () => {}, resume: true },
        ]}
      />
      {takenOver && (
        <Suspense fallback={null}>
          <PathBar
            steps={HOME_STEPS}
            watch='[data-testid="landing-primary"]'
            prefix="landing"
            hidden={booking}
            onBook={() => setBooking(true)}
          />
        </Suspense>
      )}
      <BookSheet open={booking} onClose={() => setBooking(false)} onAction={() => {}} />
    </>
  );
}
