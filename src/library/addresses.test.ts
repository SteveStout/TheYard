import { describe, expect, it } from 'vitest';
import { docKeyForSlug, docSlug, FORMER_ADDRESSES } from './addresses';

describe('a document’s address (ADR: A red that lasts an hour gets a root cause analysis, the addendum on its title)', () => {
  it('opens the retitled record at its new address and at its former one', () => {
    expect(docKeyForSlug('adr-a-red-that-lasts-an-hour-gets-a-root-cause-analysis')).toBe(
      'adrRootCauseAnalysis'
    );
    expect(docKeyForSlug('adr-a-red-that-lasts-an-hour-gets-a-postmortem')).toBe(
      'adrRootCauseAnalysis'
    );
    // The address a document is named by is always its current one.
    expect(docSlug('adrRootCauseAnalysis')).toBe(
      'adr-a-red-that-lasts-an-hour-gets-a-root-cause-analysis'
    );
  });

  it('moves each former address to a document the site serves, never to another former one', () => {
    for (const [former, now] of Object.entries(FORMER_ADDRESSES)) {
      expect(docKeyForSlug(now), now).not.toBeNull();
      expect(Object.hasOwn(FORMER_ADDRESSES, now), now).toBe(false);
      expect(former).not.toBe(now);
    }
  });

  it('opens nothing at an address no document had', () => {
    expect(docKeyForSlug('adr-nothing')).toBeNull();
    expect(docKeyForSlug(null)).toBeNull();
  });
});
