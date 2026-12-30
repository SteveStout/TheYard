/**
 * Does:      Draws the home page's factory strip (ADR: The software factory is a page of its own), always there, on the
 *            dark live panel: "My gates decide what ships" on a phone and "AI writes it. My gates decide what ships."
 *            wider (ADR: The factory page leads with the gates), drawn at once, then the rest once the reading arrives:
 *            Watch while a listed lane builds, else the version it last shipped and when, wider. Under the Check my work button at a desk, over it on a phone. Beside its link, the
 *            In progress tag while a lane building this site is at work, in space the strip keeps for it from 480 wide;
 *            narrower, the tag takes no room while off and the gold link shortens to its arrow while it shows.
 * Does not:  Read on its own (the one shared read, useFactoryBusy, does, at most once a minute) or decide what is
 *            listed (the server does).
 * Used by:   LandingHead.
 */
import type { MouseEvent } from 'react';
import { useFactoryBusy } from '../../../hooks/useFactoryBusy';
import { stripWords } from '../../../lib/factoryWords';
import { FactoryBusy } from '../../shared/FactoryBusy';
import styles from './FactoryStrip.module.css';

/** The factory's address: the strip is an ordinary link, so a modified click opens it in a new tab. */
export const FACTORY_ADDRESS = '/?view=factory';

export function FactoryStrip({ onOpenFactory }: { onOpenFactory: () => void }) {
  const { answer, busy } = useFactoryBusy();
  const words = stripWords(answer?.view ?? null);
  const go = words?.go ?? 'See it →';
  const arrow = go.endsWith('→');
  const open = (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    onOpenFactory();
  };
  return (
    <div className={styles.slot}>
      <a
        className={`op-live-panel ${styles.strip}`}
        href={FACTORY_ADDRESS}
        onClick={open}
        data-mock="home-strip"
        data-testid="home-strip"
      >
        <span>
          <span className={styles.dot} aria-hidden="true">
            ●
          </span>{' '}
          <span className={styles.long}>AI writes it. </span>My gates decide what ships
          <span className={styles.long}>{words?.rest ?? ''}</span>
        </span>
        <FactoryBusy busy={busy} kind="strip" />
        <b className={styles.go} data-busy={busy}>
          <span className={styles.goWords}>{arrow ? go.slice(0, -1) : go}</span>
          {arrow ? '→' : ''}
        </b>
      </a>
    </div>
  );
}
