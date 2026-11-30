import { describe, expect, it } from 'vitest';
import {
  captureLinkedInReturn,
  linkedInReturn,
  readLinkedInReturn,
  returnStrip,
  type LinkedInStatus,
} from './linkedin';

const status = (over: Partial<LinkedInStatus> = {}): LinkedInStatus => ({
  state: 'connected',
  tone: 'good',
  line: 'Connected. 60 days left.',
  facts: [],
  operator_note: '',
  connected: true,
  owner_name: 'Steven W. Stout',
  connected_at: 'Sun, Jan 24, 2027',
  expires_at: 'Thu, Mar 25, 2027',
  days_left: 60,
  reconnect_from: 'Mon, Mar 15, 2027',
  reconnect_url: '/api/linkedin/connect',
  ics_url: '/api/linkedin/reminder.ics',
  api_version: '2026-11',
  ...over,
});

describe('the LinkedIn posting card result strip', () => {
  it('reads the result only on the LinkedIn card, and an unknown result or reason as LinkedIn’s', () => {
    expect(readLinkedInReturn('?view=admin&card=linkedin')).toBeNull();
    expect(readLinkedInReturn('?view=admin&card=blogtags&linkedin=ok')).toBeNull();
    expect(readLinkedInReturn('?view=admin&card=linkedin&linkedin=ok')).toEqual({
      result: 'ok',
      reason: '',
    });
    expect(readLinkedInReturn('?card=linkedin&linkedin=error&reason=denied')).toEqual({
      result: 'error',
      reason: 'denied',
    });
    expect(readLinkedInReturn('?card=linkedin&linkedin=error&reason=<script>')).toEqual({
      result: 'error',
      reason: 'linkedin',
    });
    expect(readLinkedInReturn('?card=linkedin&linkedin=hacked')).toEqual({
      result: 'error',
      reason: 'linkedin',
    });
  });

  it('draws ok only when the status also says connected, with the calendar link', () => {
    const back = readLinkedInReturn('?card=linkedin&linkedin=ok');
    expect(returnStrip(back, status())).toEqual({
      tone: 'good',
      word: 'done',
      line: 'Connected as Steven W. Stout. Good until Thu, Mar 25, 2027.',
      calendar: true,
    });
    expect(returnStrip(back, status({ connected: false, state: 'not_connected' }))).toBeNull();
    expect(returnStrip(null, status())).toBeNull();
  });

  it('says a different account changed nothing and names the pinned one', () => {
    const strip = returnStrip(
      readLinkedInReturn('?card=linkedin&linkedin=wrong_account'),
      status()
    );
    expect(strip?.tone).toBe('bad');
    expect(strip?.word).toBe('needs attention');
    expect(strip?.line).toBe(
      'That was a different LinkedIn account, so nothing changed. Sign in to LinkedIn as Steven W. Stout, then open your reconnect link again.'
    );
  });

  it.each([
    [
      'state',
      'That link was more than 10 minutes old or already used, so nothing changed. Open your reconnect link again.',
    ],
    ['denied', 'You pressed Cancel on LinkedIn, so nothing changed.'],
    ['first_connect', "The first connect is on this card, with the operator's key."],
    ['not_set_up', 'The LinkedIn app is not set up yet.'],
    ['linkedin', 'LinkedIn did not finish, so nothing changed. Try again in a minute.'],
  ])('words the %s reason in the page’s own sentence, amber', (reason, line) => {
    const strip = returnStrip(
      readLinkedInReturn(`?card=linkedin&linkedin=error&reason=${reason}`),
      status()
    );
    expect(strip).toEqual({ tone: 'warn', word: 'worth a look', line, calendar: false });
  });

  it('keeps the result it read at startup after the address bar is tidied', () => {
    captureLinkedInReturn('?view=admin&card=linkedin&linkedin=error&reason=state');
    expect(linkedInReturn()).toEqual({ result: 'error', reason: 'state' });
    captureLinkedInReturn('');
    expect(linkedInReturn()).toBeNull();
  });
});
