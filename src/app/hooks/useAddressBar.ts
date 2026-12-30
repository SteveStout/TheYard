/**
 * Does:      Holds the open view (the page, the vehicle, the Admin card, the document, the filters and sort)
 *            and keeps the address bar in step with it, both ways: the first-load reads, deep links, Back and Forward.
 * Does not:  Decide when a view opens (useNavigation.ts does), fetch the vehicle list, or draw anything.
 * Used by:   App.tsx, useNavigation.ts, useBlogNavigation.ts, useReviewNavigation.ts, useFactoryNavigation.ts, useInventory.ts,
 *            useOpenVehicle.ts.
 */
import { useEffect, useRef, useState } from 'react';
import { fetchVehicleById } from '../../lib/data';
import type { Vehicle } from '../../lib/types';
import {
  EMPTY_FILTERS,
  filtersFromSearchParams,
  filtersToSearchParams,
  opensInventory,
  type InventoryFilters,
  type SortKey,
} from '../../lib/inventory';
import { cardFromAddress, DEFAULT_CARD, pinFromAddress, type CardSlug } from '../../lib/workbench';
import { docKeyForSlug, docSlug } from '../../library/addresses';
import type { DocKey } from '../../library/documents';
import { useFirstLoad } from '../../hooks/useFirstLoad';
import {
  aboutAsked,
  blogPostFrom,
  pageQueryFrom,
  browserSearch,
  inventoryPart,
  readFirstAddress,
} from '../firstAddress';
import { landingOf, pageOf } from '../pageOpen';
import { addressOf } from '../../lib/viewAddress';

// This file is the only code that writes the address bar. Everything else
// that needs to push or replace an entry asks through the four functions it
// hands back (push, replace, replaceQuery, stepBack), so a reader looking for
// "what put that in the URL" has one file to read.

export type { BackTo, HistoryEntry } from '../historyEntry';
import type { HistoryEntry } from '../historyEntry';

export type Address = ReturnType<typeof useAddressBar>;

export function useAddressBar() {
  // The address the page opened on, read once: the one the rendering service drew, or the address bar.
  const firstLoad = useFirstLoad();
  const [first] = useState(() => readFirstAddress(firstLoad?.search ?? browserSearch()));
  const [filters, setFilters] = useState<InventoryFilters>(first.filters);
  const [sort, setSort] = useState<SortKey>(first.sort);
  /** Snapshot of the opened vehicle, so the detail view survives page refetches. */
  const [selectedVehicle, setSelectedVehicle] = useState<Vehicle | null>(
    firstLoad?.vehicle ?? null
  );
  /** The Admin tab (ADR-010): health, errors, and Azure's view, ?view=admin. */
  const [adminOpen, setAdminOpen] = useState(first.admin);
  // #region admin-card
  // The Admin workbench's open card and its pinned card (ADR-080). They live
  // here, beside the view, because the url-mirror effect below is the only code
  // that writes the address bar. If the address names a card that does not
  // exist, cardAsked keeps the name so the rail can say so, and Health opens.
  const [adminCard, setAdminCard] = useState<CardSlug>(first.card.slug);
  const [adminPin, setAdminPin] = useState<CardSlug | null>(first.pin);
  const [cardAsked, setCardAsked] = useState<string | null>(
    first.card.known ? null : first.card.asked
  );
  // #endregion admin-card
  /** The account view (ADR-037), ?view=account. */
  const [accountOpen, setAccountOpen] = useState(first.account);
  /** True when the base view is the inventory list rather than the landing page. */
  const [inventoryOpen, setInventoryOpen] = useState(first.inventory);
  const [openDocKey, setOpenDocKey] = useState<DocKey | null>(first.docKey);
  /** The blog (ADR: Every LinkedIn post is also a blog post), ?view=blog, and the post open on it. */
  const [blogOpen, setBlogOpen] = useState(first.blog);
  const [blogPost, setBlogPost] = useState<string | null>(first.blogPost);
  /** The open page's own parts of the address (the blog's filter or slide, the review's screen), never q and sort. */
  const [pageQuery, setPageQuery] = useState(first.pageQuery);
  /** The review route, the recommendations, the stack, About Steven and the factory (?view=review, ...); one close for all. */
  const [reviewOpen, setReviewOpen] = useState(first.review);
  const [recommendationsOpen, setRecommendationsOpen] = useState(first.recommendations);
  const [stackOpen, setStackOpen] = useState(first.stack);
  const [aboutOpen, setAboutOpen] = useState(first.about);
  const [factoryOpen, setFactoryOpen] = useState(first.factory);
  const page = pageOf(blogOpen, reviewOpen, recommendationsOpen, stackOpen, aboutOpen, factoryOpen);
  const pageSetters = [setBlogOpen, setReviewOpen, setRecommendationsOpen, setStackOpen];
  const closePages = () =>
    [...pageSetters, setAboutOpen, setFactoryOpen].forEach((set) => set(false));

  // #region url-mirror
  // Mirror the current view into the address bar: the filter GET parameters
  // plus ?vehicle={id} when a detail page is open. replaceState here, because
  // typing shouldn't pile up history entries; opening a tile pushes its own
  // entry (openVehicle, in useNavigation.ts) so the browser's Back button
  // closes the detail view.
  // A vehicle the rendering service already read is no longer pending: it is on the page.
  const deepLinkPending = useRef(first.vehicleId !== null && !firstLoad?.vehicle);
  useEffect(() => {
    if (deepLinkPending.current) return;
    // The landing page carries no filters: they belong to the inventory, and an
    // address with one in it opens the inventory (opensInventory).
    const onLanding = !inventoryOpen && !selectedVehicle && !adminOpen && !accountOpen && !page;
    const params =
      onLanding || page === 'blog' || page === 'factory'
        ? new URLSearchParams()
        : filtersToSearchParams(filters, sort);
    if (selectedVehicle) params.set('vehicle', selectedVehicle.id);
    const listOnly = inventoryOpen && !selectedVehicle && !adminOpen && !accountOpen;
    if (listOnly && !opensInventory(params)) params.set('view', 'inventory');
    if (adminOpen) {
      params.set('view', 'admin');
      // The Overview is the card ?view=admin opens, so it is the one card the address leaves unnamed.
      if (adminCard !== DEFAULT_CARD) params.set('card', adminCard);
      if (adminPin !== null) params.set('pin', adminPin);
    }
    if (accountOpen) params.set('view', 'account');
    if (page) params.set('view', page);
    if (page === 'blog' && blogPost !== null) params.set('post', blogPost);
    if (page === 'blog' || page === 'review' || page === 'factory')
      new URLSearchParams(pageQuery).forEach((v, k) => params.set(k, v));
    if (openDocKey) params.set('doc', docSlug(openDocKey));
    const query = params.toString();
    window.history.replaceState(window.history.state, '', addressOf(query));
  }, [
    filters,
    sort,
    selectedVehicle,
    adminOpen,
    adminCard,
    adminPin,
    accountOpen,
    openDocKey,
    inventoryOpen,
    page,
    blogPost,
    pageQuery,
  ]);
  // #endregion url-mirror

  // Restore a deep-linked detail view on first load (?vehicle={id}).
  useEffect(() => {
    if (!first.vehicleId || !deepLinkPending.current) return;
    let live = true;
    fetchVehicleById(first.vehicleId)
      .then((vehicle) => {
        if (!live) return;
        deepLinkPending.current = false;
        if (vehicle) {
          setSelectedVehicle(vehicle);
        } else {
          // Unknown id: drop the dead parameter and stay on the list.
          const params = new URLSearchParams(browserSearch());
          params.delete('vehicle');
          const query = params.toString();
          window.history.replaceState(null, '', addressOf(query));
        }
      })
      .catch(() => {
        deepLinkPending.current = false;
      });
    return () => {
      live = false;
    };
  }, [first]);

  // #region back-forward
  // Browser Back/Forward: re-read the whole view from the URL. The listener is
  // registered once, so it reads the open vehicle through selectedIdRef.
  const selectedIdRef = useRef<string | null>(null);
  useEffect(() => {
    selectedIdRef.current = selectedVehicle?.id ?? null;
  }, [selectedVehicle]);
  useEffect(() => {
    const onPopState = () => {
      const params = new URLSearchParams(browserSearch());
      const restored = filtersFromSearchParams(inventoryPart(params));
      setFilters(restored.filters);
      setSort(restored.sort);
      setAdminOpen(params.get('view') === 'admin');
      const card = cardFromAddress(params.get('card'));
      setAdminCard(card.slug);
      setAdminPin(pinFromAddress(params.get('pin')));
      setCardAsked(card.known ? null : card.asked);
      setAccountOpen(params.get('view') === 'account');
      setBlogOpen(params.get('view') === 'blog');
      setBlogPost(blogPostFrom(params));
      setPageQuery(pageQueryFrom(params));
      setReviewOpen(params.get('view') === 'review');
      setRecommendationsOpen(params.get('view') === 'recommendations');
      setStackOpen(params.get('view') === 'stack');
      setFactoryOpen(params.get('view') === 'factory');
      setAboutOpen(aboutAsked(params));
      setInventoryOpen(opensInventory(inventoryPart(params)));
      setOpenDocKey(aboutAsked(params) ? null : docKeyForSlug(params.get('doc')));
      const vehicleId = params.get('vehicle');
      if (!vehicleId) {
        setSelectedVehicle(null);
        return;
      }
      if (vehicleId === selectedIdRef.current) return;
      fetchVehicleById(vehicleId)
        .then((vehicle) => setSelectedVehicle(vehicle))
        .catch(() => setSelectedVehicle(null));
    };
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);
  // #endregion back-forward

  // Where the reader is looking, worked out once for everything that asks:
  // nothing covers the page when no vehicle, Admin, Account or document is open.
  const nothingCovers = !adminOpen && !accountOpen && !page && !selectedVehicle && !openDocKey;
  /** The landing page is what shows. */
  const homeShowing = !inventoryOpen && nothingCovers;
  /** The inventory list is what shows. */
  const listShowing = inventoryOpen && nothingCovers;
  /** A landing view shows: the band is the review route's (ADR-142); the rail starts closed on every view. */
  const landingOpen = landingOf({ page, homeShowing, adminOpen, accountOpen });

  // The four ways the rest of the app changes history, each one line of the
  // browser's own API, kept here so this file stays the only writer.
  /** A new entry, so Back returns to the view before it. No query means the bare landing address. */
  const push = (entry: HistoryEntry, params: URLSearchParams | null) =>
    window.history.pushState(entry, '', addressOf(params?.toString() ?? ''));
  /** The same entry, holding a new address and a new memory. */
  const replace = (entry: HistoryEntry, params: URLSearchParams) =>
    window.history.replaceState(entry, '', addressOf(params.toString()));
  /** The same entry, holding only an address: a view closed in place, with nothing behind it to go back to. */
  const replaceQuery = (params: URLSearchParams) => {
    const query = params.toString();
    window.history.replaceState(null, '', addressOf(query));
  };
  /** Back one entry, or several at once: Admin leaves past every card it opened. */
  const stepBack = (entries = 1) =>
    entries === 1 ? window.history.back() : window.history.go(-entries);
  /** What the entry on screen remembers, or nothing when the site did not push it or there is no window. */
  const entry = () =>
    typeof window === 'undefined' ? null : (window.history.state as HistoryEntry | null);

  return {
    filters,
    /** One filter or several changed; the rest stay. */
    patchFilters: (patch: Partial<InventoryFilters>) =>
      setFilters((prev) => ({ ...prev, ...patch })),
    clearFilters: () => setFilters(EMPTY_FILTERS),
    sort,
    setSort,
    selectedVehicle,
    setSelectedVehicle,
    adminOpen,
    setAdminOpen,
    adminCard,
    setAdminCard,
    adminPin,
    setAdminPin,
    cardAsked,
    setCardAsked,
    accountOpen,
    setAccountOpen,
    inventoryOpen,
    setInventoryOpen,
    openDocKey,
    setOpenDocKey,
    blogOpen,
    setBlogOpen,
    blogPost,
    setBlogPost,
    pageQuery,
    setPageQuery,
    reviewOpen,
    setReviewOpen,
    recommendationsOpen,
    stackOpen,
    factoryOpen,
    setFactoryOpen,
    aboutOpen,
    setAboutOpen,
    page,
    closePages,
    homeShowing,
    listShowing,
    landingOpen,
    /** True while a ?vehicle= link from the first load is still being looked up. */
    deepLinkPending,
    /** The open vehicle's id, readable from a listener registered once. */
    selectedIdRef,
    /** The first load named a vehicle (?vehicle=), so the list is needed even before it shows. */
    startedOnVehicleLink: first.vehicleId !== null,
    /** A password reset link's token, from the first load. */
    resetToken: first.resetToken,
    push,
    replace,
    replaceQuery,
    stepBack,
    entry,
  };
}
