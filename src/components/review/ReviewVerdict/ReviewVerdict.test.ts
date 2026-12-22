import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { REVIEW_ACTIONS } from '../../../lib/reviewProgress';
import { ROLE_LINKS, VERDICT } from '../../../lib/reviewVerdict';
import { ReviewVerdict } from './ReviewVerdict';

// The review route's first screen holds every door (easyyes1205): the gold Resume (PDF) in the first moves, and five
// more in the roles card under them, each an icon and its name, each reporting its own action.
describe('the roles card on the review route', () => {
  const html = renderToStaticMarkup(
    createElement(ReviewVerdict, {
      summary: null,
      recommendations: null,
      quality: null,
      rightNow: [],
      asOf: null,
      onAction: () => {},
      onBook: () => {},
    })
  );
  const start = html.indexOf('data-mock="roles"');
  const card = html.slice(start, html.indexOf('</section>', start));
  const doors = [...card.matchAll(/<a [^>]*data-mock="door"[^>]*>(.*?)<\/a>/g)];

  it('keeps its sentence, word for word, over a list named for where it goes', () => {
    expect(card).toContain(VERDICT.roles);
    expect(card).toMatch(/<ul [^>]*aria-label="Go straight to"[^>]*data-mock="doors"/);
  });

  it('holds five doors, in order, at their addresses, and no other link', () => {
    expect(doors.map((door) => door[1].replace(/<svg.*<\/svg>/, ''))).toEqual([
      'Recommendations',
      'About Steven',
      'GitHub',
      'LinkedIn',
      'Blog',
    ]);
    expect(doors.map((door) => /href="([^"]+)"/.exec(door[0])![1])).toEqual([
      '/?view=recommendations',
      '/?view=about',
      'https://github.com/SteveStout/TheYard',
      'https://www.linkedin.com/in/stevenwstout/',
      '/?view=blog',
    ]);
    expect(doors.map((door) => /data-door="([^"]+)"/.exec(door[0])![1])).toEqual([
      'recommendations',
      'about',
      'github',
      'linkedin',
      'blog',
    ]);
    expect([...card.matchAll(/<a /g)]).toHaveLength(5);
  });

  it('gives each door its icon before its name, hidden from a screen reader', () => {
    for (const door of doors) {
      expect(door[1]).toMatch(
        /^<svg viewBox="0 0 20 20" aria-hidden="true" focusable="false"><path d="[^"]+"><\/path><\/svg>/
      );
    }
  });

  it('reports each door as the action it already had', () => {
    expect(doors.map((door) => /data-action="([^"]+)"/.exec(door[0])![1])).toEqual([
      'review.recommendations',
      'review.about',
      'review.github',
      'review.linkedin',
      'review.blog',
    ]);
    for (const link of ROLE_LINKS) expect(REVIEW_ACTIONS).toContain(link.action);
  });

  it('marks the gold Resume (PDF) as door one, still in the first moves', () => {
    const moves = html.slice(
      html.indexOf('data-mock="hero-moves"'),
      html.indexOf('data-mock="roles"')
    );
    expect(moves).toMatch(
      /<a class="op-pill-resume" href="\/resume\?pdf=1"[^>]*data-testid="review-resume" data-mock="door-resume">/
    );
  });

  it('draws the moves, then the roles card, then the proof tiles, the phone’s order at every width (ADR: One layout on every page)', () => {
    const at = (hook: string) => html.indexOf(`data-mock="${hook}"`);
    expect(at('hero-moves')).toBeGreaterThan(-1);
    expect(at('hero-moves')).toBeLessThan(at('roles'));
    expect(at('roles')).toBeLessThan(at('hero-tiles'));
  });
});
