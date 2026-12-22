/**
 * Does:      Draws the head every landing view opens with, the review route's hero grid made shared (ADR-142, the addendum
 *            on the landing views): a main column and the 344 px side, written with three areas (head, body, side) so a
 *            page says where its side goes on a phone, right after the title ("early", About's photo) or after the body
 *            ("late", the blog's side cards). The head is the eyebrow, the one h1 with the gold rule, and the lede, or a
 *            row a page draws in the lede's place around the same lede (the home page's hello, PageLede), then what a
 *            page hands in to stand right after them (the block that says what the site is). From 1280 the
 *            two columns end on one line, and a page may hand in a part that runs the full width under both (ADR: Square
 *            on a desk).
 * Does not:  Hold a word of its own (each page hands in its eyebrow, title, lede, body and side), draw a card's glass
 *            (panels.css does) or the title's and eyebrow's look (sales.css, op-title and op-eyebrow, does).
 *            A page with no side (the stack, the inventory, Admin) draws the head alone in one column, its title the main
 *            column's 810 px with its gold rule, and Admin's way back at the far end of the title's row (ADR: One layout
 *            on every page).
 * Used by:   ReviewVerdict.tsx, AboutPage.tsx, BlogPage.tsx, LandingHead.tsx, HelloLine.tsx, StackPage.tsx,
 *            InventoryView.tsx, AdminPanel.tsx.
 */
import type { ReactNode, Ref } from 'react';
import { Eyebrow } from '../Eyebrow';
import styles from './PageHead.module.css';

/** The head's one sentence under the title, in the lede's look: PageHead draws it, and a row in its place reuses it. */
export function PageLede({ children }: { children: ReactNode }) {
  return (
    <p className={styles.lede} data-mock="lede" data-mk="lede">
      {children}
    </p>
  );
}

export function PageHead({
  eyebrow,
  eyebrowTestId,
  title,
  titleId,
  titleClass = '',
  titleLevel = 'h1',
  lede,
  greeting,
  framing,
  titleEnd,
  side,
  sideLabel,
  sideMock = 'page-side',
  sideClass = '',
  sideOnPhone = 'late',
  bodyClass = '',
  full,
  holder,
  testId,
  hook,
  children,
}: {
  /** The eyebrow's parts, "Steven Stout" first. */
  eyebrow: readonly string[];
  /** The eyebrow's test id, when a page's tests read it. */
  eyebrowTestId?: string;
  /** The page's one h1. */
  title: ReactNode;
  titleId: string;
  /** A page's own touch on the title (the review route's title fits its words). */
  titleClass?: string;
  /** h1, unless a document's window is open over the page: then the window's title is the page's one h1. */
  titleLevel?: 'h1' | 'h2';
  /** The one sentence under the title, when the page has one. */
  lede?: ReactNode;
  /** A row drawn in the lede's place, holding its own PageLede (the home page's photo beside its hello). */
  greeting?: ReactNode;
  /** What stands right after the lede or the greeting, inside the head: the block that says what the site is. */
  framing?: ReactNode;
  /** What stands at the far end of the title's row (Admin's way back); none, the title stands alone. */
  titleEnd?: ReactNode;
  /** What stands in the 344 px column; none, the head is one column, its title the main column's 810 px (the stack,
      the inventory and Admin: ADR: One layout on every page). */
  side?: ReactNode;
  /** When given, the side is an aside a screen reader names by these words. */
  sideLabel?: string;
  /** The side's data-mock name, which the design checks read. */
  sideMock?: string;
  /** A page's own layout for its side's cards (the review route sets its two side by side under 1280). */
  sideClass?: string;
  /** Where the side goes once the columns stack: straight after the title, or after the body. */
  sideOnPhone?: 'early' | 'late';
  /** A page's own layout for its body (the review route moves its buttons up on a phone). */
  bodyClass?: string;
  /** What runs the full width once the side's cards end: after the body in the document, before the side on a phone. */
  full?: ReactNode;
  /** The ref a page's motions watch the head through. */
  holder?: Ref<HTMLDivElement>;
  testId?: string;
  /** The page's name in data/hooks.json, when the head is the page's hook (the stack: ADR-132). */
  hook?: string;
  /** The body: what the main column holds under the head; none on a page whose head stands alone. */
  children?: ReactNode;
}) {
  const Side = sideLabel === undefined ? 'div' : 'aside';
  const Title = titleLevel;
  const alone = side === undefined;
  const heading = (
    <Title id={titleId} className={`op-title ${titleClass}`} data-mock="title">
      {title}
    </Title>
  );
  return (
    <div
      ref={holder}
      className={styles.grid}
      data-side={alone ? 'none' : sideOnPhone}
      data-mock="page-head"
      data-mk={alone ? 'pagehead' : undefined}
      data-full={full === undefined ? undefined : ''}
      data-testid={testId}
      data-hook={hook}
    >
      <div className={styles.head}>
        <Eyebrow parts={eyebrow} testId={eyebrowTestId} />
        {titleEnd === undefined ? (
          heading
        ) : (
          <div className={styles.row} data-mk="headrow">
            {heading}
            {titleEnd}
          </div>
        )}
        {lede !== undefined && <PageLede>{lede}</PageLede>}
        {greeting}
        {framing}
      </div>
      {children !== undefined && (
        <div className={`${styles.body} ${bodyClass}`} data-mock="page-body" data-mk="body">
          {children}
        </div>
      )}
      {full !== undefined && (
        <div className={styles.full} data-mock="page-full">
          {full}
        </div>
      )}
      {!alone && (
        <Side className={`${styles.side} ${sideClass}`} aria-label={sideLabel} data-mock={sideMock}>
          {side}
        </Side>
      )}
    </div>
  );
}
