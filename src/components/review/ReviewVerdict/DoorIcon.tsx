/**
 * Does:      Draws the small stroke icon that stands before a door's name in the review route's roles card, as the
 *            campaign1205 picture draws it: a speech card for Recommendations, a person for About Steven, the GitHub
 *            mark (filled), the LinkedIn square and a page of lines with a pen for the blog.
 * Does not:  Size or colour the icon (ReviewVerdict.module.css's .door does) or say anything to a screen reader: the
 *            door's words do.
 * Used by:   ReviewVerdict.tsx.
 */
import type { DoorKey } from '../../../lib/reviewVerdict';

/** Each door's path, on a 20 by 20 box. */
const PATHS: Record<DoorKey, string> = {
  recommendations: 'M3.5 5.5h13v8h-6l-3.5 3v-3h-3.5zM7 9.5h6',
  about: 'M10 9.5a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM4 17c.6-3 3-4.5 6-4.5s5.4 1.5 6 4.5',
  github:
    'M10 2.5a7.5 7.5 0 0 0-2.4 14.6c.4.1.5-.2.5-.4v-1.4c-2.1.5-2.5-.9-2.5-.9-.3-.9-.8-1.1-.8-1.1-.7-.5.1-.5.1-.5.8.1 1.2.8 1.2.8.7 1.2 1.8.8 2.2.6.1-.5.3-.8.5-1-1.7-.2-3.4-.8-3.4-3.7 0-.8.3-1.5.8-2-.1-.2-.3-1 .1-2 0 0 .6-.2 2 .8a7 7 0 0 1 3.7 0c1.4-1 2-.8 2-.8.4 1 .2 1.8.1 2 .5.5.8 1.2.8 2 0 2.9-1.8 3.5-3.4 3.7.3.2.5.7.5 1.4v2.1c0 .2.1.5.5.4A7.5 7.5 0 0 0 10 2.5z',
  linkedin: 'M4 4h12v12H4zM7 9v4.5M7 6.8v.1M10 13.5V9M10 11c0-1.2.8-2 1.8-2s1.7.7 1.7 2v2.5',
  blog: 'M4 4.5h12M4 8h12M4 11.5h8M4 15h6M14.5 12.5l2 2-3.5 3.5h-2v-2z',
};

export function DoorIcon({ door }: { door: DoorKey }) {
  return (
    <svg viewBox="0 0 20 20" aria-hidden="true" focusable="false">
      <path d={PATHS[door]} />
    </svg>
  );
}
