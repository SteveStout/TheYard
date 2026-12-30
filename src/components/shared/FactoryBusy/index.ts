/**
 * Does:      The folder entry for FactoryBusy: re-exports FactoryBusy and its words, so an import names the folder,
 *            components/shared/FactoryBusy.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   FactoryStrip.tsx, RailPinnedRow.tsx.
 */
export { BUSY_WORDS, FactoryBusy } from './FactoryBusy';
