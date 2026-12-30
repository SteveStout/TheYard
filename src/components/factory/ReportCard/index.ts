/**
 * Does:      The folder entry for ReportCard: re-exports ReportCard, so an import names the folder,
 *            components/factory/ReportCard.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   ReleaseCard.tsx, FactoryStopped.tsx.
 */
export { ReportCard, type ReportRow } from './ReportCard';
