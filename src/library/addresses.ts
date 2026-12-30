/**
 * Does:      Turns a document into its address (?doc=slug) and an address back into a document.
 * Does not:  Read or write the address bar (useAddressBar.ts does), or fetch a document.
 * Used by:   useAddressBar.ts, useNavigation.ts, firstAddress.ts, heads.ts, render.ts, pageAnswer.ts, aiTeams.ts,
 *            aiTeams.test.ts, reviewStops.test.ts, strengths.test.ts, reviewCalls.ts, reviewCalls.test.ts, addresses.test.ts, FactoryPage.tsx.
 */
import { DOCS, type DocKey } from './documents';

// #region doc-addresses
/**
 * The slug in a document's API URL, which is also the name it takes in the
 * address bar. Derived from the one URL rather than written a second time, so
 * a record cannot become linkable under a name the API does not serve.
 */
export function docSlug(key: DocKey): string {
  return DOCS[key].url.slice('/api/docs/'.length);
}

const KEY_BY_SLUG: Record<string, DocKey> = Object.fromEntries(
  (Object.keys(DOCS) as DocKey[]).map((key) => [docSlug(key), key])
);

/**
 * The document a `?doc=` value names, or null when it names none. An address
 * that matches nothing opens nothing: a stale link should land on the
 * inventory, not on an error.
 */
export function docKeyForSlug(slug: string | null): DocKey | null {
  if (slug === null) return null;
  const now = Object.hasOwn(FORMER_ADDRESSES, slug) ? FORMER_ADDRESSES[slug]! : slug;
  return KEY_BY_SLUG[now] ?? null;
}

/**
 * Former addresses: the slug a document was served at before it was retitled, to the slug it has now. A post or a
 * page outside this repository may still link the old one, so it keeps opening the document. The same table as
 * FormerAddresses in DocumentationCatalog.cs, which DocumentationCatalogTests holds to this one.
 */
export const FORMER_ADDRESSES: Readonly<Record<string, string>> = {
  'adr-a-red-that-lasts-an-hour-gets-a-postmortem':
    'adr-a-red-that-lasts-an-hour-gets-a-root-cause-analysis',
};
// #endregion doc-addresses
