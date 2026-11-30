/**
 * Does:      Holds the hello the home page's head says beside his photo (profileaudit1127, H2; ADR-082, the addendum on
 *            the head with his face): "Hi, I'm Steve." and the one line on what he does, both words the site already says
 *            (About's title and the How I lead line in docs/author/AUTHOR.md, which hello.test.ts holds to these), and
 *            the photo's cuts, the same files the Start here door draws.
 * Does not:  Draw anything (HelloLine.tsx does) or hold About's words (the document does); no React in here.
 * Used by:   HelloLine.tsx, Verified.tsx, hello.test.ts.
 */
import { AUTHOR_PHOTO } from './authorCard';

/** The greeting in bold, then the line, word for word from About. */
export const HELLO = {
  greeting: "Hi, I'm Steve.",
  line: 'I build the systems that make delivery boring in the best way, then coach people inside them.',
} as const;

/** His badge photo at the head: the 264 px cut, the 176 px one for a plain screen, 96 px across (72 on a phone). */
export const HELLO_PHOTO = {
  src: AUTHOR_PHOTO,
  srcSet: '/api/images/badges/steve-176.webp 176w, /api/images/badges/steve-264.webp 264w',
  sizes: '(max-width: 639.98px) 72px, 96px',
  size: 96,
  alt: 'Steven Stout',
} as const;
