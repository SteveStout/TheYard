/**
 * Does:      The folder entry for LinkedInCard: re-exports LinkedInCard, so an import names the folder,
 *            components/admin/LinkedInCard.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   nothing: cardChunks.ts loads LinkedInCard.tsx itself, on demand.
 */
export { default } from './LinkedInCard';
