/**
 * Does:      The folder entry for SeriesKey: re-exports SeriesKey, SeriesHead and SeriesChip, so an import names the
 *            folder, components/admin/SeriesKey.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   BoxLivePanels.tsx, CloudChart.tsx, CloudProcesses.tsx.
 */
export { SeriesChip, SeriesHead, SeriesKey } from './SeriesKey';
