/**
 * Does:      Draws the hello row in the home page's head, where the page head's lede stands (profileaudit1127, H2; ADR-082,
 *            the addendum on the head with his face): his photo, a circle in the gold ring with its size set so nothing
 *            moves when it arrives, and the head's lede, "Hi, I'm Steve." in bold, then the line on what he does. The
 *            photo is on the first screen, so it is never lazy.
 * Does not:  Hold the words or the photo's address (hello.ts does) or the lede's look (PageHead's PageLede does).
 * Used by:   LandingHead.tsx.
 */
import { HELLO, HELLO_PHOTO } from '../../../lib/hello';
import { PageLede } from '../../shared/PageHead';
import styles from './HelloLine.module.css';

export function HelloLine() {
  return (
    <div className={styles.hello} data-mock="hello">
      <img
        className={styles.photo}
        src={HELLO_PHOTO.src}
        srcSet={HELLO_PHOTO.srcSet}
        sizes={HELLO_PHOTO.sizes}
        width={HELLO_PHOTO.size}
        height={HELLO_PHOTO.size}
        alt={HELLO_PHOTO.alt}
        decoding="async"
      />
      <PageLede>
        <strong>{HELLO.greeting}</strong> {HELLO.line}
      </PageLede>
    </div>
  );
}
