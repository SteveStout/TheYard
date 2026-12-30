/**
 * Does:      Draws the home page's factory strip (ADR: The software factory is a page of its own), always there, on the
 *            dark live panel: "AI built my software factory" drawn at once, then the rest once the reading arrives,
 *            "It is building this site right now" while a listed lane builds, else the version it last shipped and
 *            when, short on a phone. Under the Check my work button at a desk, over it on a phone.
 * Does not:  Poll (the factory's own page does; this reads once) or decide what is listed (the server does).
 * Used by:   LandingHead.
 */
import type { MouseEvent } from 'react';
import { useFactory } from '../../../hooks/useFactory';
import { stripWords } from '../../../lib/factoryWords';
import styles from './FactoryStrip.module.css';

/** The factory's address: the strip is an ordinary link, so a modified click opens it in a new tab. */
export const FACTORY_ADDRESS = '/?view=factory';

export function FactoryStrip({ onOpenFactory }: { onOpenFactory: () => void }) {
  const answer = useFactory({ window: '7d', lane: null }, false);
  const words = stripWords(answer?.view ?? null);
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
          AI built my software factory
          <span className={styles.long}>{words?.rest ?? ''}</span>
        </span>
        <b className={styles.go}>{words?.go ?? 'See it →'}</b>
      </a>
    </div>
  );
}
