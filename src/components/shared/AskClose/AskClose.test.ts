import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import {
  BOOK_ADDRESS,
  CLOSE,
  LINKEDIN_ADDRESS,
  RESUME_ADDRESS,
  VERDICT,
} from '../../../lib/reviewVerdict';
import { AskClose } from './AskClose';

// The site's one closing row (ADR: The sales pages set the site's look, the addendum on the one close, and the addendum
// on the numbered close's head): every page a reader is sent to draws it from here, with the words reviewVerdict.ts holds; /about draws
// the same words in C# (AskCloseHtmlTests holds them equal).
const drawn = (props: Partial<Parameters<typeof AskClose>[0]> = {}) =>
  renderToStaticMarkup(createElement(AskClose, { onBook: () => {}, ...props }));

const moves = (html: string) =>
  [
    ...html.matchAll(
      /<a class="([^"]+)" href="([^"]+)"[^>]*data-action="([^"]+)"[^>]*>(.*?)<\/a>/g
    ),
  ].map(([, classes, href, action, inner]) => ({
    kind: classes.split(' ')[0],
    href: href.replace(/&amp;/g, '&'),
    action,
    words: inner.replace(/<svg.*<\/svg>/, ''),
  }));

describe('the closing row', () => {
  it('asks the calibrated question with its line, in a card the picture checks can find', () => {
    const html = drawn();
    expect(CLOSE.question).toBe(
      'What has to work, where is it today, and what does success look like?'
    );
    expect(CLOSE.line).toBe(
      'Talk about a role starts an email to me with those three questions in it, and I answer with a time.'
    );
    expect(html).toMatch(/^<section[^>]+data-mock="close"/);
    expect(html).toContain('class="op-ask" data-mock="close-ask"');
    expect(html).toContain(
      `<h2 id="ask-close-title" class="op-ask-q" data-mock="close-question">${CLOSE.question}</h2>`
    );
    expect(html).toContain(`<p class="op-ask-sub">${CLOSE.line}</p>`);
    expect(html).toContain('aria-labelledby="ask-close-title"');
    expect(html).not.toContain('op-num');
  });

  it('draws the three moves in order: Book the filled pill, the resume the gold one, LinkedIn the outlined one', () => {
    expect(moves(drawn())).toEqual([
      { kind: 'op-pill-primary', href: BOOK_ADDRESS, action: 'next.book', words: VERDICT.book },
      {
        kind: 'op-pill-resume',
        href: RESUME_ADDRESS,
        action: 'next.resume',
        words: VERDICT.resume,
      },
      {
        kind: 'op-pill-secondary',
        href: LINKEDIN_ADDRESS,
        action: 'next.linkedin',
        words: CLOSE.linkedin,
      },
    ]);
    expect(BOOK_ADDRESS).toBe('/api/go/book');
    expect(drawn()).toMatch(/data-mock="close-moves">/);
    expect(drawn()).toMatch(/op-pill-resume[^>]*><svg/);
  });

  it('draws a numbered close under a section head: the number and the question over the card, the card the line and the moves', () => {
    const html = drawn({
      number: '06',
      action: 'review',
      id: 'talk',
      headingId: 'review-close-title',
      testId: 'review-close',
      className: 'pageSpacing',
      cardClassName: 'routeLayout',
      after: createElement('button', { type: 'button' }, 'Send it'),
    });
    // The section is a bare holder: the page's spacing, every hook and the name, and no glass of its own.
    const section = html.match(/^<section([^>]*)>/)?.[1] ?? '';
    expect(section).toContain('id="talk"');
    expect(section).toContain('aria-labelledby="review-close-title"');
    expect(section).toContain('data-mock="close"');
    expect(section).toContain('data-mk="close"');
    expect(section).toContain('data-testid="review-close"');
    expect(section).toMatch(/class="[^"]*pageSpacing/);
    expect(section).not.toContain('op-glass');
    expect(section).not.toContain('routeLayout');
    // First the section head, its h2 the close's name: the badge then the question, word for word.
    expect(html).toMatch(/^<section[^>]*><header data-mk="sechead">/);
    expect(html).toMatch(
      new RegExp(
        `<h2 id="review-close-title" class="[^"]*" data-mock="close-question"><span class="op-num" data-mock="section-num">06</span>${CLOSE.question.replace('?', '\\?')}</h2>`
      )
    );
    // Then the card: the glass, the route's layout, the line and the moves; the question is not said twice.
    const card = html.slice(html.indexOf('</header>') + '</header>'.length);
    expect(card).toMatch(
      /^<div class="[^"]*routeLayout[^"]*op-glass[^"]*" data-mock="close-card">/
    );
    expect(card).toContain(
      `<div class="op-ask" data-mock="close-ask"><div><p class="op-ask-sub">${CLOSE.line}</p></div>`
    );
    expect(card).not.toContain(CLOSE.question);
    expect(card).not.toContain('op-num');
    expect(card).not.toContain('op-ask-q');
    expect(html).toContain('data-testid="review-close-resume"');
    expect(moves(html).map((move) => move.action)).toEqual([
      'review.book',
      'review.resume',
      'review.linkedin',
    ]);
    expect(html).toMatch(
      /Message me on LinkedIn<\/a><button type="button">Send it<\/button><\/div><\/div><\/div><\/section>$/
    );
  });

  it('keeps a close with no number as one glass card holding its question', () => {
    const html = drawn({ cardClassName: 'routeLayout' });
    expect(html).toMatch(/^<section class="[^"]*routeLayout[^"]*op-glass"/);
    expect(html).not.toContain('data-mk="sechead"');
    expect(html).not.toContain('close-card');
  });

  it('draws the home page’s form as it was: Next step for a screen reader, the question as words under its badge', () => {
    const html = drawn({
      number: '11',
      heading: CLOSE.label,
      form: 'home',
      spaced: false,
      headingId: 'review-close-title',
    });
    expect(html).toContain('data-form="home"');
    expect(html).toMatch(/<h2 id="review-close-title" class="[^"]*srOnly[^"]*">Next step<\/h2>/);
    expect(html).toContain(
      `<p class="op-ask-q" data-mock="close-question"><span class="op-num" data-mock="section-num">11</span>${CLOSE.question}</p>`
    );
    expect(html).not.toContain('data-mk="sechead"');
    expect(html).not.toContain('close-card');
    expect(html).not.toMatch(/class="[^"]*spaced/);
    expect(drawn()).toMatch(/^<section class="[^"]*spaced/);
  });
});
