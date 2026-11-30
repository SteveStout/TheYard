/**
 * Does:      The LinkedIn posting card's words that are the page's own (ADR: LinkedIn posting through the self-serve
 *            API): the status the API sends, the result LinkedIn's callback writes into the address (kept at startup,
 *            before the address bar is tidied), and the result strip's pill and sentence for it.
 * Does not:  Word the state line, the readings or the operator's note (GET /api/linkedin/status sends every one), or
 *            ever show what the address carries as typed: an unknown reason reads as LinkedIn's.
 * Used by:   main.tsx (the capture), LinkedInCard.
 */

/** One reading of the card's table. */
export type LinkedInFact = { reading: string; now: string };

/** GET /api/linkedin/status. */
export type LinkedInStatus = {
  state: 'not_set_up' | 'not_connected' | 'connected' | 'expiring' | 'lapsed';
  tone: 'info' | 'good' | 'warn' | 'bad';
  line: string;
  facts: LinkedInFact[];
  operator_note: string;
  connected: boolean;
  owner_name: string | null;
  connected_at: string | null;
  expires_at: string | null;
  days_left: number | null;
  reconnect_from: string | null;
  reconnect_url: string;
  ics_url: string;
  api_version: string;
};

/** What LinkedIn's callback wrote into the card's address. */
export type LinkedInReturn = { result: 'ok' | 'wrong_account' | 'error'; reason: string };

/** The result strip: its pill's tone and word, and its sentence. */
export type ReturnStrip = {
  tone: 'good' | 'warn' | 'bad';
  word: string;
  line: string;
  calendar: boolean;
};

const REASONS: Record<string, string> = {
  state:
    'That link was more than 10 minutes old or already used, so nothing changed. Open your reconnect link again.',
  denied: 'You pressed Cancel on LinkedIn, so nothing changed.',
  first_connect: "The first connect is on this card, with the operator's key.",
  not_set_up: 'The LinkedIn app is not set up yet.',
  linkedin: 'LinkedIn did not finish, so nothing changed. Try again in a minute.',
};

/** The result in an address, or null when it carries none; a result or reason not on the list reads as LinkedIn's. */
export function readLinkedInReturn(search: string): LinkedInReturn | null {
  const params = new URLSearchParams(search);
  if (params.get('card') !== 'linkedin') return null;
  const result = params.get('linkedin');
  if (result === null) return null;
  const known = result === 'ok' || result === 'wrong_account' ? result : 'error';
  const reason = params.get('reason') ?? '';
  return { result: known, reason: known === 'error' && !(reason in REASONS) ? 'linkedin' : reason };
}

// #region capture-at-startup
// The card arrives in a chunk of its own, after the first render has tidied the address bar, so the result is read
// here, at startup, the way the operator's key is (lib/adminKey.ts).
let captured: LinkedInReturn | null = null;

/** Reads the callback's result out of the address bar, once, at startup. */
export function captureLinkedInReturn(
  search: string = typeof window === 'undefined' ? '' : window.location.search
): LinkedInReturn | null {
  captured = readLinkedInReturn(search);
  return captured;
}

/** The result this page arrived with, as captured at startup. */
export function linkedInReturn(): LinkedInReturn | null {
  return captured;
}
// #endregion capture-at-startup

/**
 * The strip for a result, in the page's own sentences. ok is drawn only when the status also says connected, so a
 * made-up address cannot draw a success.
 */
export function returnStrip(
  back: LinkedInReturn | null,
  status: LinkedInStatus
): ReturnStrip | null {
  if (back === null) return null;
  if (back.result === 'ok') {
    return status.connected
      ? {
          tone: 'good',
          word: 'done',
          line: `Connected as ${status.owner_name ?? ''}. Good until ${status.expires_at ?? ''}.`,
          calendar: true,
        }
      : null;
  }
  if (back.result === 'wrong_account') {
    return {
      tone: 'bad',
      word: 'needs attention',
      line: `That was a different LinkedIn account, so nothing changed. Sign in to LinkedIn as ${status.owner_name ?? 'the connected account'}, then open your reconnect link again.`,
      calendar: false,
    };
  }
  return { tone: 'warn', word: 'worth a look', line: REASONS[back.reason], calendar: false };
}
