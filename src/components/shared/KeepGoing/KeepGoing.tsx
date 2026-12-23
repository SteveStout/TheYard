/**
 * Does:      Draws a page's Keep going row (ADR: One layout on every page, decision 6), directly above its close: the
 *            shared section head with the page's next number, then three doors drawn as the home page's Start here
 *            doors (the badge, the title, one line and its chip), three across at a desk and one column on a phone,
 *            where each ends where its words end. Each door is an ordinary link carrying the visit's code, as Where
 *            next's links do; nothing new is counted. The counts are the ones the page already holds: the posts every
 *            page reads once, and the recommendations the page hands in or, on the blog, one background read.
 * Does not:  Choose the doors or hold their words (keepGoing.ts does), or read the posts itself (useBlogPosts.ts does).
 * Used by:   ReviewPage.tsx, AboutPage.tsx, BlogPage.tsx, RecommendationsPage.tsx, StackPage.tsx.
 */
import { useSyncExternalStore } from 'react';
import { useBlogPosts } from '../../../hooks/useBlogPosts';
import { useRecommendationCount } from '../../../hooks/useRecommendationCount';
import {
  KEEP_GOING,
  KEEP_GOING_DOORS,
  KEEP_GOING_ID,
  keepGoingRow,
  type KeepGoingPage,
} from '../../../lib/keepGoing';
import { holdCode, sessionOrNull, withCode } from '../../../lib/links';
import { SectionHead } from '../SectionHead';
import { NavGlyph } from '../SheetIcons';
import doors from '../../landing/Landing/Landing.module.css';
import styles from './KeepGoing.module.css';

/** The held code never changes during a visit, so there is nothing to subscribe to. */
const noChange = () => () => {};
const heldCode = () => holdCode('', sessionOrNull());
const noCode = () => null;

export function KeepGoing({
  page,
  number,
  recommendations,
  className,
}: {
  page: KeepGoingPage;
  /** Its place on the page, the close's next one before. */
  number: string;
  /** The page's own count of recommendations (null while its read is out); left out where the page reads none. */
  recommendations?: number | null;
  /** The page's own section rule, so it takes that page's gap above. */
  className?: string;
}) {
  const needs = KEEP_GOING_DOORS[page].includes('recommendations');
  const count = useRecommendationCount(needs ? recommendations : null);
  const posts = useBlogPosts();
  const code = useSyncExternalStore(noChange, heldCode, noCode);
  const row = keepGoingRow(page, {
    recommendations: count,
    posts: posts.state === 'ready' ? posts.list.total : null,
  });
  return (
    <section
      id={KEEP_GOING_ID}
      className={`${styles.next}${className ? ` ${className}` : ''}`}
      aria-labelledby={`${KEEP_GOING_ID}-title`}
      data-mk="next"
      data-testid="keep-going"
    >
      <SectionHead id={`${KEEP_GOING_ID}-title`} number={number} title={KEEP_GOING} />
      <ul className={styles.doors}>
        {row.map((door) => (
          <li key={door.key}>
            <a
              className={`${doors.big} ${styles.door} op-glass`}
              href={withCode(door.href, code)}
              data-door={door.key}
            >
              <span
                className={`${doors.badge} ${doors.badgeBig}${door.photo ? ` ${doors.badgePhoto}` : ''}`}
              >
                {door.photo ? (
                  <img
                    className={doors.badgeImage}
                    src={door.photo.src}
                    srcSet={door.photo.srcSet}
                    sizes="(max-width: 639.98px) 64px, 88px"
                    width={88}
                    height={88}
                    alt={door.photo.alt}
                    loading="lazy"
                    decoding="async"
                  />
                ) : (
                  <NavGlyph icon={door.icon} size={40} />
                )}
              </span>
              <span className={doors.text}>
                <span className={doors.title}>{door.title}</span>
                <span className={doors.blurb}>{door.line}</span>
              </span>
              {door.chip !== null && <span className={doors.chip}>{door.chip}</span>}
            </a>
          </li>
        ))}
      </ul>
    </section>
  );
}
