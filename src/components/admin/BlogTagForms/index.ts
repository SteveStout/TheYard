/**
 * Does:      The folder entry for BlogTagForms: re-exports the tag and synonym forms, so an import names the folder,
 *            components/admin/BlogTagForms.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   BlogTagsCard.
 */
export { SynonymForm, TagForm, sectionHeading } from './BlogTagForms';
