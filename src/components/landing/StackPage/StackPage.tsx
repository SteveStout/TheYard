/**
 * Does:      Draws the stack page at ?view=stack (ADR: The stack has a page of its own) in the one layout every page
 *            takes (ADR: One layout on every page): the shared page head, whose title is the site map's own line for
 *            the page and which is still the page's hook (ADR-132), 01 Tech stack, the whole table the home page used
 *            to carry, 02 Keep going (three doors onward, in place of Where next), then the one close, 03, whose Talk
 *            about a role opens the booking sheet.
 * Does not:  Hold the table (src/lib/techStack.ts does, generated from the repository) or the line (siteMapEntries.ts
 *            does, where the sidebar and the home page's tile read it too).
 * Used by:   lateViews.tsx.
 */
import { useState } from 'react';
import { SITE_MAP } from '../../../lib/siteMap';
import { BookSheet } from '../../review/BookSheet';
import { AskClose } from '../../shared/AskClose';
import { PageHead } from '../../shared/PageHead';
import { KeepGoing } from '../../shared/KeepGoing';
import landing from '../Landing/Landing.module.css';
import { TechStack } from '../TechStack';

/** The page's one line: the stack entry's own, as the sidebar and the home page's tile word it. */
const LINE = SITE_MAP.sections.find((section) => section.menu === 'stack')?.blurb ?? '';

/** The line over the title: his name, the part of the site, the page. */
const EYEBROW = ['Steven Stout', 'How it is built', 'Tech stack'];

export function StackPage() {
  const [booking, setBooking] = useState(false);
  return (
    <section className={landing.landing} aria-labelledby="stack-title" data-testid="stack-page">
      <PageHead eyebrow={EYEBROW} title={LINE} titleId="stack-title" testId="hook" hook="stack" />
      <TechStack number="01" />
      <KeepGoing page="stack" number="02" className={landing.stackClose} />
      <AskClose
        onBook={() => setBooking(true)}
        number="03"
        spaced={false}
        className={landing.stackClose}
      />
      <BookSheet open={booking} onClose={() => setBooking(false)} onAction={() => {}} />
    </section>
  );
}
