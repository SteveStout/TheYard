/**
 * Does:      The folder entry for SeriesKey: re-exports SeriesKey, SeriesHead and SeriesChip, so an import names the
 *            folder, components/admin/SeriesKey.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   ActivityGraph.tsx, ActivityReadout.tsx, ActivityTotals.tsx, AdminHourAtAGlance.tsx, BoxLivePanels.tsx,
 *            CloudChart.tsx, CloudProcesses.tsx, MachineChart.tsx, PeopleReadouts.tsx, SpendCard.tsx, SpendSpike.tsx.
 */
export { SeriesChip, SeriesHead, SeriesKey } from './SeriesKey';
