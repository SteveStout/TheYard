/**
 * Does:      The folder entry for FactoryLive: re-exports FactoryLive, so an import names the folder,
 *            components/factory/FactoryLive.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   FactoryPage.tsx, FactoryHistory.tsx.
 */
export { FactoryLive, type FactoryMoves } from './FactoryLive';
