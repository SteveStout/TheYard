/**
 * Does:      The folder entry for BlogTagsCard: re-exports BlogTagsCard, so an import names the folder,
 *            components/admin/BlogTagsCard.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   nothing: cardChunks.ts loads BlogTagsCard.tsx itself, on demand.
 */
export { default } from './BlogTagsCard';
