/**
 * Does:      The Foreman card's arithmetic and its words with numbers in them: thousands with commas, seconds to one
 *            decimal, a cost to three, a plural, a day as "28 Nov", the ring's percent, and the cost line's
 *            points. React-free, so what the card prints is a rule a test reads.
 * Does not:  Fetch the page or draw anything (ForemanCard and its parts do); no React in here.
 * Used by:   ForemanCause.tsx, ForemanNight.tsx, ForemanProof.tsx, foreman.test.ts.
 */

/** A whole number with commas: 18240 is "18,240". */
export function thousands(value: number): string {
  return Math.round(value).toLocaleString('en-US');
}

/** Milliseconds as seconds to one decimal: 5900 is "5.9". */
export function secondsOf(ms: number): string {
  return (ms / 1000).toFixed(1);
}

/** Dollars to three decimals: 0.0123 is "0.012". */
export function dollars(cost: number): string {
  return cost.toFixed(3);
}

/** A count and its word, the word plural unless the count is one. */
export function plural(count: number, word: string, many = `${word}s`): string {
  return `${count} ${count === 1 ? word : many}`;
}

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** A yyyy-MM-dd day as "28 Nov"; anything else comes back as it was. */
export function shortDay(day: string): string {
  const parts = /^(\d{4})-(\d{2})-(\d{2})$/.exec(day);
  if (parts === null) return day;
  const month = MONTHS[Number(parts[2]) - 1];
  return month === undefined ? day : `${Number(parts[3])} ${month}`;
}

/** Passed of total as a whole percent; nothing of nothing is 0. */
export function percentOf(passed: number, total: number): number {
  return total <= 0 ? 0 : Math.round((100 * passed) / total);
}

/**
 * The cost line's points in a 100 by 24 box, oldest night at the left: the lowest night sits near the foot and the
 * highest near the top, two units in from each edge. One night is a flat line across; no nights is no line.
 */
export function sparkPoints(values: readonly number[]): string {
  if (values.length === 0) return '';
  const low = Math.min(...values);
  const high = Math.max(...values);
  const span = high - low;
  const y = (value: number) => (span === 0 ? 12 : 22 - (20 * (value - low)) / span);
  const round = (value: number) => Math.round(value * 10) / 10;
  if (values.length === 1) return `0,${round(y(values[0]))} 100,${round(y(values[0]))}`;
  const step = 100 / (values.length - 1);
  return values.map((value, at) => `${round(at * step)},${round(y(value))}`).join(' ');
}
