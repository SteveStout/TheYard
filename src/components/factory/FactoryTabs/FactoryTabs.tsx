/**
 * Does:      Draws a row of the factory's tabs as the site's segmented pill: Live, History and Gates, or the history's
 *            7 days, 30 days and All. Each is a link to its own address, so it can be opened in a new tab or sent;
 *            a plain click moves the page in place.
 * Does not:  Know where each leads (its caller hands the addresses in) or keep the choice (the address does).
 * Used by:   FactoryLive, FactoryHistory, FactoryGates.
 */
import styles from './FactoryTabs.module.css';

export type FactoryTab = { label: string; query: string; current: boolean };

export function FactoryTabs({
  tabs,
  label,
  mock,
  onMove,
}: {
  tabs: readonly FactoryTab[];
  /** What a screen reader calls the row. */
  label: string;
  /** The row's data-mock name, for the one the design checks read. */
  mock?: string;
  onMove: (query: string) => void;
}) {
  return (
    <nav className={`op-seg ${styles.tabs}`} aria-label={label} data-mock={mock}>
      {tabs.map((tab) => (
        <a
          key={tab.label}
          className={styles.tab}
          href={`/?view=factory${tab.query ? `&${tab.query}` : ''}`}
          aria-current={tab.current ? 'page' : undefined}
          onClick={(event) => {
            if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
            event.preventDefault();
            if (!tab.current) onMove(tab.query);
          }}
        >
          {tab.label}
        </a>
      ))}
    </nav>
  );
}
