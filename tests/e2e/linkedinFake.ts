import type { Page, Route } from '@playwright/test';

// #region linkedin-fake
/**
 * A made-up GET /api/linkedin/status for each state the LinkedIn posting card draws (ADR: LinkedIn posting through the
 * self-serve API), in the mockups' words and dates, and a made-up keyed connect. The real routes, the real key and
 * LinkedIn are never reached: every answer here is the test's.
 */
type Facts = [string, string, string, string, string, string, string, string, string];

const READINGS = [
  'Posts go out by',
  'LinkedIn app',
  'Connected as',
  'Connected on',
  'Good until',
  'Reconnect from',
  'Carousel upload',
  'First comment',
  'Last post sent',
];

const status = (
  state: string,
  tone: string,
  line: string,
  note: string,
  values: Facts,
  owner: string | null,
  expires: string | null
) => ({
  state,
  tone,
  line,
  facts: [
    ...READINGS.map((reading, at) => ({ reading, now: values[at] })),
    { reading: 'LinkedIn API version', now: '2026-11' },
  ],
  operator_note: note,
  connected: state === 'connected' || state === 'expiring',
  owner_name: owner,
  connected_at: null,
  expires_at: expires,
  days_left: null,
  reconnect_from: null,
  reconnect_url: '/api/linkedin/connect',
  ics_url: '/api/linkedin/reminder.ics',
  api_version: '2026-11',
});

const YES =
  'Reconnect any day. While the yes is still good, LinkedIn skips its Allow screen, so it is one tap.';
const ME = 'Steven W. Stout';
const LAST = 'Thu, Jan 21, 2027: What a 60-day token costs me';

export const NOT_SET_UP = status(
  'not_set_up',
  'info',
  'Not set up yet. Posts go out by the browser.',
  "Waiting on the app's two values, LINKEDIN_CLIENT_ID and LINKEDIN_CLIENT_SECRET, in GitHub's repository secrets. The next roll after that reads them.",
  [
    'The browser',
    'Not set up yet',
    'Nobody yet',
    'Not yet',
    'Not connected',
    'Not connected',
    'Not checked yet',
    'Not tried yet',
    'None yet',
  ],
  null,
  null
);

export const NOT_CONNECTED = status(
  'not_connected',
  'info',
  'Set up, not connected yet. Posts go out by the browser.',
  'LinkedIn asks you to allow TheYard Publisher. That pins your account: after it, only your account can reconnect.',
  [
    'The browser',
    'Set up',
    'Nobody yet',
    'Not yet',
    'Not connected',
    'Not connected',
    'Not checked yet',
    'Not tried yet',
    'None yet',
  ],
  null,
  null
);

export const CONNECTED = status(
  'connected',
  'good',
  'Connected. 60 days left.',
  YES,
  [
    "LinkedIn's API",
    'Set up',
    ME,
    'Mon, Nov 30, 2026',
    'Fri, Jan 29, 2027',
    'Tue, Jan 19, 2027',
    'Allowed, checked at connect',
    'Not tried yet',
    'None yet',
  ],
  ME,
  'Fri, Jan 29, 2027'
);

export const EXPIRING = status(
  'expiring',
  'warn',
  'Reconnect by Fri, Jan 29, 2027. 5 days left.',
  YES,
  [
    "LinkedIn's API",
    'Set up',
    ME,
    'Mon, Nov 30, 2026',
    'Fri, Jan 29, 2027',
    'Tue, Jan 19, 2027',
    'Allowed, checked at connect',
    'By the API',
    LAST,
  ],
  ME,
  'Fri, Jan 29, 2027'
);

export const LAPSED = status(
  'lapsed',
  'bad',
  'Lapsed on Fri, Jan 29, 2027. Posts go out by the browser until you reconnect.',
  'LinkedIn will show its Allow screen this time. Tap Allow and posting is back on the API.',
  [
    'The browser',
    'Set up',
    ME,
    'Mon, Nov 30, 2026',
    'Lapsed Fri, Jan 29, 2027',
    'Now',
    'Allowed, checked at connect',
    'By the API',
    LAST,
  ],
  ME,
  'Fri, Jan 29, 2027'
);

export const RECONNECTED = status(
  'connected',
  'good',
  'Connected. 60 days left.',
  YES,
  [
    "LinkedIn's API",
    'Set up',
    ME,
    'Sun, Jan 24, 2027',
    'Thu, Mar 25, 2027',
    'Mon, Mar 15, 2027',
    'Allowed, checked at connect',
    'By the API',
    LAST,
  ],
  ME,
  'Thu, Mar 25, 2027'
);

/** The ten drawn states: the status each answers, the address each opens, and whether it holds the made-up key. */
export const STATES = {
  'public-notset': { status: NOT_SET_UP, query: '', key: false },
  'public-connected': { status: CONNECTED, query: '', key: false },
  'operator-notset': { status: NOT_SET_UP, query: '', key: true },
  'operator-notconnected': { status: NOT_CONNECTED, query: '', key: true },
  'operator-connected': { status: CONNECTED, query: '', key: true },
  'operator-expiring': { status: EXPIRING, query: '', key: true },
  'operator-lapsed': { status: LAPSED, query: '', key: true },
  'callback-ok': { status: RECONNECTED, query: '&linkedin=ok', key: false },
  'callback-wrongaccount': { status: EXPIRING, query: '&linkedin=wrong_account', key: false },
  'callback-error': { status: EXPIRING, query: '&linkedin=error&reason=state', key: false },
} as const;

/** Answers the status with one state, and the keyed connect with LinkedIn's address; every key it was sent is kept. */
export async function answerLinkedIn(page: Page, answer: object, connect: object = {}) {
  const keys: (string | null)[] = [];
  await page.route('**/api/linkedin/status', (route: Route) => route.fulfill({ json: answer }));
  await page.route('**/api/admin/linkedin/connect', (route: Route) => {
    keys.push(route.request().headers()['x-admin-key'] ?? null);
    return route.fulfill(
      'detail' in connect
        ? { status: 409, json: connect }
        : { json: { authorize_url: '/?view=admin&card=linkedin&linkedin=ok', ...connect } }
    );
  });
  return keys;
}
// #endregion linkedin-fake
