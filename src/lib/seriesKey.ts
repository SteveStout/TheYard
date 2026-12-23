/**
 * Does:      The plain rules of the one series key on the Admin tab (ADR-080, the addendum on the series key): an entry a
 *            series with the colour its line is drawn in, entries that share a colour grouped into one, the order of
 *            colours for lines that share one panel (furthest apart first), and the note's words when colours repeat.
 * Does not:  Draw anything (src/components/admin/SeriesKey does), hold a colour of its own for a series (a chip takes the
 *            class or token its line is drawn with), or name a colour in words. No React in here.
 * Used by:   src/components/admin/SeriesKey/SeriesKey.tsx, src/components/admin/BoxCard/BoxLivePanels.tsx,
 *            src/components/admin/CloudChart/CloudChart.tsx, src/components/admin/CloudChart/CloudPanel.tsx,
 *            src/lib/cloudChart.ts.
 */

/** How a chip is drawn: a square for a line, a bar or an area; a sample for a mark; an open square for a run that did not happen. */
export type SeriesShape = 'chip' | 'rule' | 'dash' | 'dots' | 'dot' | 'tick' | 'open';

/**
 * One entry of a key: its id, its name in words, an optional figure, and its colour as its line has it: a class the
 * line is drawn with (`tone`), or the token itself (`colour`, a CSS value such as `var(--color-series-1)`).
 */
export type SeriesEntry = {
  id: string;
  name: string;
  figure?: string;
  tone?: string;
  colour?: string;
  shape?: SeriesShape;
};

/** The chip of a series nothing is drawn for: an open square in the muted grey, never a series colour. */
export const NOT_DRAWN: Pick<SeriesEntry, 'colour' | 'shape'> = {
  colour: 'var(--color-text-muted)',
  shape: 'open',
};

/**
 * The colours lines that share one panel take, furthest apart first: teal, gold, grey, then dark green. Teal and gold
 * measure 56 apart in CIE Lab (46 under the common colour-blind kinds); teal and dark green only 16.
 */
export const SHARED_ORDER = [
  'var(--color-accent)',
  'var(--color-gold-bar-dark)',
  'var(--color-text-muted)',
  'var(--color-green-dark)',
] as const;

/** The colour the nth line of a shared panel takes; past four the colours repeat. */
export function sharedColour(index: number): string {
  return SHARED_ORDER[index % SHARED_ORDER.length];
}

/** What a chip's colour is, as one key: the class and the token together, so two entries share a colour only when both match. */
function colourKey(entry: SeriesEntry): string {
  return `${entry.tone ?? ''}|${entry.colour ?? ''}`;
}

/**
 * Entries that share a colour, grouped into one entry a colour in the order each colour first appears, their names
 * joined by a dot: sixteen cores in four colours read as four entries, "CPU1 · CPU5 · CPU9 · CPU13" first.
 */
export function groupByColour(entries: SeriesEntry[]): SeriesEntry[] {
  const groups = new Map<string, SeriesEntry[]>();
  for (const entry of entries) {
    // An open chip names a series nothing is drawn for: it shares no line, so it is never grouped with another.
    const key = entry.shape === 'open' ? `open ${entry.id}` : colourKey(entry);
    groups.set(key, [...(groups.get(key) ?? []), entry]);
  }
  return [...groups.values()].map((group) => ({
    ...group[0],
    id: group.map((e) => e.id).join(' '),
    name: group.map((e) => e.name).join(' · '),
    figure: undefined,
  }));
}

/** How many colours a list of entries uses. */
export function coloursOf(entries: SeriesEntry[]): number {
  return new Set(entries.map(colourKey)).size;
}

/**
 * The line under a key whose colours repeat: "16 cores share 4 colours, so a chip names its group of 4", both numbers
 * counted; null when every entry has a colour of its own.
 */
export function sharedNote(entries: SeriesEntry[], noun: string, group = false): string | null {
  const colours = coloursOf(entries);
  if (colours >= entries.length || colours === 0) return null;
  const size = Math.round(entries.length / colours);
  return `${entries.length} ${noun} share ${colours} colours, so a chip names its group${group ? ` of ${size}` : ''}`;
}
