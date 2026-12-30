/**
 * Does:      Opens the software factory at ?view=factory as a history entry, and moves its own part of the address (the
 *            History tab, a window, a lane's page) as an entry of its own, so Back returns to where the reader was.
 * Does not:  Close the other views' state of its own accord beyond what the caller hands it, or write the address bar itself.
 * Used by:   useNavigation.ts.
 */
import type { Address } from './useAddressBar';

/** The factory's two moves (ADR: The software factory is a page of its own), the same shape as the blog's. */
export function useFactoryNavigation(address: Address, closeOthers: () => void) {
  const factoryParams = (query: string) => {
    const params = new URLSearchParams({ view: 'factory' });
    new URLSearchParams(query).forEach((value, key) => params.set(key, value));
    return params;
  };

  /** The factory's page, on its Live tab unless a query names another place; pushed, so Back returns to where it was opened. */
  const openFactory = (query = '') => {
    address.push({ viaFactory: true }, factoryParams(query));
    closeOthers();
    address.setPageQuery(query);
    address.setFactoryOpen(true);
  };

  /** A tab, a window or a lane chosen on the page: a new entry, so Back steps to the place before it. */
  const moveFactory = (query: string) => {
    address.push({ viaFactory: true }, factoryParams(query));
    address.setPageQuery(query);
  };

  return { openFactory, moveFactory };
}
