/**
 * Does:      The folder entry for PageHead: re-exports PageHead and its PageLede, so an import names the folder,
 *            components/shared/PageHead.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   ReviewVerdict.tsx, AboutPage.tsx, BlogPage.tsx, LandingHead.tsx, HelloLine.tsx.
 */
export { PageHead, PageLede } from './PageHead';
