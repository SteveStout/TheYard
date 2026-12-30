/**
 * One of the site map's actions pinned at the foot of the sidebar: a view the
 * app opens, or a link out in a new tab when the caller hands it an address.
 * Its own file because the pinned rows draw from the site map, not from the
 * document sections, and read as current by view rather than by document.
 * The Factory row carries the In progress tag while a lane building the site is at work: at its end, or on a
 * collapsed rail as a dot on its icon with In progress in its name and tooltip.
 */
import type { ReactNode } from 'react';
import { BUSY_WORDS, FactoryBusy } from '../../shared/FactoryBusy';
import { NavGlyph } from '../../shared/SheetIcons';
import type { SiteAction } from '../../../lib/siteMap';
import styles from '../SideNav/SideNav.module.css';

/**
 * One of the site map's actions as a pinned row: a view the app opens, or a link
 * out (the resume and the repository) in a new tab when `href` is given. Whatever
 * `after` holds is drawn straight under the row; a `badge` (the Blog's NEW POST) sits at the row's end.
 */
export function RailPinnedRow({
  action,
  iconsOnly,
  current,
  label,
  href,
  onOpen,
  after,
  badge,
  busy = false,
}: {
  action: SiteAction;
  iconsOnly: boolean;
  current: boolean;
  label: string;
  href?: string;
  onOpen: () => void;
  after: ReactNode;
  badge?: string | null;
  /** The Factory row's In progress: a lane building the site is at work. */
  busy?: boolean;
}) {
  const named = busy && iconsOnly ? `${label}, ${BUSY_WORDS}` : label;
  const inner = (
    <>
      <NavGlyph icon={action.icon} className={styles.icon} />
      {iconsOnly && <FactoryBusy busy={busy} kind="dot" />}
      <span className={iconsOnly ? styles.srOnly : styles.label}>{named}</span>
      {!iconsOnly && <FactoryBusy busy={busy} kind="row" />}
      {badge && !iconsOnly ? (
        <span className={styles.newBadge} data-testid="rail-new-post">
          {badge}
        </span>
      ) : null}
    </>
  );
  const row =
    href !== undefined ? (
      <a
        className={styles.row}
        href={href}
        target="_blank"
        rel="noreferrer"
        title={iconsOnly ? label : undefined}
      >
        {inner}
      </a>
    ) : (
      <button
        type="button"
        className={styles.row}
        onClick={onOpen}
        aria-current={current ? 'page' : undefined}
        title={iconsOnly ? named : undefined}
      >
        {inner}
      </button>
    );
  return (
    <>
      {row}
      {after}
    </>
  );
}
