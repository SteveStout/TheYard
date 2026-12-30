/**
 * Does:      Holds the views the blog route never draws (the review route, the recommendations, the stack, About Steven,
 *            the software factory, the account page and a vehicle's page) as code of their own, fetched when one opens, and fetches them
 *            ahead of a draw that must not wait: the page the rendering service draws, the page the browser takes over.
 * Does not:  Pick which view shows (App.tsx does) or decide when to fetch ahead (mount.tsx, entry-server.tsx and
 *            App.tsx's fetch-ahead do).
 * Used by:   App.tsx, mount.tsx, entry-server.tsx, lateViews.test.ts.
 */
import { lazy, Suspense, useState, type ComponentType, type JSX } from 'react';
import { readFirstAddress } from './firstAddress';

// #region late-views
// The blog route's scripts are held to 150 KB in brotli (tests/e2e/blog-budgets.spec.ts), and the chunk every route
// loads grows a little with every version. The seven views here are drawn on other routes only, so they leave that chunk:
// each is fetched when it opens, or ahead of the first draw when the address names it. A view whose code is in hand when
// it mounts (always so on the rendering service, and on a page the browser takes over) is drawn as itself, with no
// Suspense boundary around it: the server's renderer moves a large finished boundary out of its place in the stream, and
// the markup must be the markup the browser hydrates. One still on its way holds a screen's height inside a boundary,
// so the footer does not jump up and back; each mount keeps the way it started, so the view never mounts twice.

/** A view whose code is fetched apart: drawn at once when it has arrived, held a screen high while it is on its way. */
export type LateView<P> = ((props: P) => JSX.Element) & { load: () => Promise<void> };

export function late<P extends object>(fetchView: () => Promise<ComponentType<P>>): LateView<P> {
  let loaded: ComponentType<P> | null = null;
  let loading: Promise<void> | null = null;
  const load = () =>
    (loading ??= fetchView().then(
      (view) => {
        loaded = view;
      },
      (error: unknown) => {
        // A fetch that failed (a dropped connection) is tried again by the next open, not remembered as failed.
        loading = null;
        throw error;
      }
    ));
  const View = (props: P) => {
    // One lazy a mount: React keeps a lazy's failure for good, and a later open should fetch again.
    const [way] = useState<{ arrived: ComponentType<P> } | { waiting: ComponentType<P> }>(() =>
      loaded
        ? { arrived: loaded }
        : { waiting: lazy(() => load().then(() => ({ default: loaded as ComponentType<P> }))) }
    );
    if ('arrived' in way) {
      const Arrived = way.arrived;
      return <Arrived {...props} />;
    }
    const Waiting = way.waiting;
    return (
      <Suspense fallback={<div data-testid="view-hold" style={{ minHeight: '100vh' }} />}>
        <Waiting {...props} />
      </Suspense>
    );
  };
  return Object.assign(View, { load });
}

export const ReviewPage = late(() =>
  import('../components/review/ReviewPage').then((module) => module.ReviewPage)
);
export const RecommendationsPage = late(() =>
  import('../components/recommendations/RecommendationsPage').then(
    (module) => module.RecommendationsPage
  )
);
export const StackPage = late(() =>
  import('../components/landing/StackPage').then((module) => module.StackPage)
);
export const AboutPage = late(() =>
  import('../components/about/AboutPage').then((module) => module.AboutPage)
);
export const FactoryPage = late(() =>
  import('../components/factory/FactoryPage').then((module) => module.FactoryPage)
);
export const AccountPanel = late(() =>
  import('../components/account/AccountPanel').then((module) => module.AccountPanel)
);
export const VehicleDetail = late(() =>
  import('../components/vehicle/VehicleDetail').then((module) => module.VehicleDetail)
);

const ALL = [
  ReviewPage,
  RecommendationsPage,
  StackPage,
  AboutPage,
  FactoryPage,
  AccountPanel,
  VehicleDetail,
];

/** Every late view, fetched: the rendering service's draw, and the idle fetch-ahead off the blog. */
export function loadLateViews(): Promise<void> {
  return Promise.all(ALL.map((view) => view.load())).then(() => undefined);
}

/**
 * The late views an address may draw first, fetched before the browser draws it, or null when it names none of them
 * (home, the blog, the list), so those draw at once with nothing in between.
 * @param search the query the page opened on, with or without its leading "?"
 */
export function loadLateViewsFor(search: string): Promise<void> | null {
  const first = readFirstAddress(search);
  const named = [
    first.review && ReviewPage,
    first.recommendations && RecommendationsPage,
    first.stack && StackPage,
    first.about && AboutPage,
    first.factory && FactoryPage,
    first.account && AccountPanel,
    first.vehicleId !== null && VehicleDetail,
  ].filter((view): view is (typeof ALL)[number] => view !== false);
  return named.length === 0
    ? null
    : Promise.all(named.map((view) => view.load())).then(() => undefined);
}
// #endregion late-views
