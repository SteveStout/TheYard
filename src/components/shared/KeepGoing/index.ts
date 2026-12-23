/**
 * Does:      The folder entry for KeepGoing: re-exports KeepGoing, so an import names the folder,
 *            components/shared/KeepGoing.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   ReviewPage.tsx, AboutPage.tsx, BlogPage.tsx, RecommendationsPage.tsx, StackPage.tsx.
 */
export * from './KeepGoing';
