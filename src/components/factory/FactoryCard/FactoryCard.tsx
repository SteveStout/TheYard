/**
 * Does:      Draws one factory card in the inventory card's own look (ADR: The software factory is a page of its own):
 *            the area's picture with its chip, the title as the card's one control, opening the lane's page, the area
 *            and its builder, the version where a car shows its price, CodeRabbit's badge, and two footer lines:
 *            how it went live and how many tests it passed. A lane still running shows its stage in their place.
 * Does not:  Word anything itself (factoryWords.ts does) or hold the grid (FactoryLive does, with InventoryGrid's).
 * Used by:   FactoryLive.
 */
import type { FactoryEntry } from '../../../lib/factory';
import {
  artOf,
  dayClockOf,
  planWords,
  reviewBadge,
  shipLine,
  stateWords,
  testsLine,
} from '../../../lib/factoryWords';
import card from '../../inventory/VehicleCard/VehicleCard.module.css';
import { FactoryBadge } from '../FactoryBadge';
import { FactoryMedia } from '../FactoryMedia';

export function FactoryCard({
  entry,
  newest,
  moving,
  onOpen,
}: {
  entry: FactoryEntry;
  /** The newest card: "just landed" stands in for a test count not yet read. */
  newest: boolean;
  /** The server reported in the last three minutes, so a running lane's belt runs. */
  moving: boolean;
  onOpen: (key: string) => void;
}) {
  const shipped = entry.state === 'live' || entry.state === 'ended';
  const badge = reviewBadge(entry.review);
  const chip = shipped
    ? `Live · ${entry.landed_at ? dayClockOf(entry.landed_at) : 'shipped'}`
    : stateWords(entry);
  return (
    <li data-mock="factory-card">
      <article className={`${card.card} op-glass op-card`}>
        <FactoryMedia kind={artOf(entry.area)} chip={chip} on={!shipped} moving={moving} />
        <div className={card.body}>
          <header>
            <h3 className={card.title}>
              <button type="button" className={card.titleLink} onClick={() => onOpen(entry.key)}>
                {entry.title}
              </button>
            </h3>
            <p className={card.subtitle}>{entry.area} · built by Claude</p>
          </header>
          <div className={card.priceRow}>
            <div>
              <span className={card.priceLabel}>{shipped ? 'Version' : 'Stage'}</span>
              <span className={card.price}>{shipped ? entry.version : stateWords(entry)}</span>
            </div>
            <span className={card.bidCount}>
              {shipped ? 'shipped' : `attempt ${entry.attempt}`}
            </span>
          </div>
          <div className={card.badges}>
            {shipped ? (
              <FactoryBadge tone={badge.tone}>{badge.words}</FactoryBadge>
            ) : (
              <FactoryBadge tone={entry.state === 'stopped' ? 'red' : 'plain'}>
                {stateWords(entry)}
              </FactoryBadge>
            )}
          </div>
          <footer className={card.meta}>
            {shipped ? (
              <>
                <span>{shipLine(entry)}</span>
                <span>{testsLine(entry, newest)}</span>
              </>
            ) : (
              <>
                <span>{entry.model ?? 'Claude'}</span>
                <span>{planWords(entry) ?? 'on its plan'}</span>
              </>
            )}
          </footer>
        </div>
      </article>
    </li>
  );
}
