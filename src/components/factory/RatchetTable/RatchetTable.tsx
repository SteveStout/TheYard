/**
 * Does:      Draws the Gates tab's "The fifteen numbers since the ratchet started" (ADR: The factory page leads with the
 *            gates): a row a number, its name, a line of its readings from the ratchet's first version to now, its first
 *            reading and its newest, an arrow on the ones that may only rise, the line on the ones that ever got worse,
 *            and the way to the Quality page's charts. The first column waits on a phone.
 * Does not:  Count anything (the server does) or name a number (gateTab.ts does).
 * Used by:   FactoryGates.
 */
import type { MouseEvent } from 'react';
import type { GateNumber, ReleasesAnswer } from '../../../lib/gates';
import { dayMonthOf, numberName, orderedNumbers, roseLine } from '../../../lib/gateTab';
import { numberOf } from '../../../lib/gateWords';
import styles from './RatchetTable.module.css';

/** The Quality page, where every number has its own chart. */
const QUALITY_DOC = 'quality';

/** A number's readings as a line: its own scale, the first reading on the left and the newest on the right. */
function Line({ line }: { line: readonly number[] }) {
  const most = Math.max(...line);
  const least = Math.min(...line);
  const span = most - least || 1;
  const points = line
    .map(
      (value, at) =>
        `${(at / Math.max(1, line.length - 1)) * 120},${18 - ((value - least) / span) * 16}`
    )
    .join(' ');
  return (
    <svg className={styles.line} viewBox="0 0 120 20" preserveAspectRatio="none" aria-hidden="true">
      <polyline points={points} fill="none" />
    </svg>
  );
}

const shown = (value: number) => (Number.isInteger(value) ? numberOf(value) : String(value));

function Row({ number }: { number: GateNumber }) {
  const rises = number.key.endsWith('_higher_is_better');
  return (
    <tr data-mock="gates-number">
      <th scope="row">
        {numberName(number.key)}
        {rises ? ' ↑' : ''}
        {number.rises > 0 ? ' *' : ''}
      </th>
      <td className={styles.drawn}>
        <Line line={number.line} />
      </td>
      <td className={styles.first}>{shown(number.first)}</td>
      <td>
        <span className={styles.was} aria-hidden="true">
          {shown(number.first)} &gt;{' '}
        </span>
        <b>{shown(number.now)}</b>
      </td>
    </tr>
  );
}

export function RatchetTable({
  answer,
  onOpenDoc,
}: {
  answer: ReleasesAnswer;
  onOpenDoc: (slug: string) => void;
}) {
  const ratchet = answer.ratchet;
  const rose = roseLine(ratchet.numbers);
  const first = ratchet.first_date ? dayMonthOf(`${ratchet.first_date}T12:00:00Z`) : '';
  const open = (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    onOpenDoc(QUALITY_DOC);
  };
  return (
    <section
      className={`op-glass ${styles.ratchet}`}
      data-mock="gates-ratchet"
      aria-labelledby="gates-ratchet-title"
    >
      <h2 id="gates-ratchet-title" className={styles.title}>
        The fifteen numbers since the ratchet started
      </h2>
      <p className={styles.note}>
        From {ratchet.first} on {first} to {ratchet.now}. ↑ marks the two that may only rise.
      </p>
      <table className={styles.table}>
        <thead>
          <tr>
            <th scope="col">Number</th>
            <th scope="col" className={styles.drawn}>
              Over time
            </th>
            <th scope="col" className={styles.first}>
              {first}
            </th>
            <th scope="col">Now</th>
          </tr>
        </thead>
        <tbody>
          {orderedNumbers(ratchet.numbers).map((number) => (
            <Row key={number.key} number={number} />
          ))}
        </tbody>
      </table>
      {rose && <p className={styles.note}>{rose}</p>}
      <a className={styles.more} href={`/?doc=${QUALITY_DOC}`} onClick={open}>
        The charts are on the Quality page →
      </a>
    </section>
  );
}
