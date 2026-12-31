/**
 * Does:      Types the parts of a card's answer only the box's card sends (its lead dials, its temperature dials and
 *            the unit they read in, its day tile, the rail's title, the hooks on a row and a cell, a history-only series
 *            and a series' unit and shade) and lays the day tile out as one more live
 *            panel (ADR: The box reports itself, the addendum on the disks at the front). The server reads each drive
 *            once and owns every figure and word; these functions only place them.
 * Does not:  Read a route, decide a figure, a tone or a word, or draw anything. No React in here.
 * Used by:   src/lib/cloud.ts, src/components/admin/BoxCard/BoxLivePanels.tsx, src/components/admin/CloudRows/CloudRows.tsx.
 */
import { linePath, type CloudDial } from '../cloud';
import { NOT_DRAWN } from '../seriesKey';
import { LIVE_BOX, type LivePanel } from './boxLive';

/** One drive in the day tile (BoxWire.cs, CloudDayDrive): its short name and figure, its long label, why it is not drawn. */
export type CloudDayDrive = {
  key: string;
  short: string;
  label: string;
  figure: string;
  not_drawn: string | null;
};

/** A day of kept readings among the live panels, as GET /api/admin/cloud/box sends it (BoxWire.cs, CloudDayTile). */
export type CloudDayTile = {
  key: string;
  title: string;
  figures: string;
  lines: { name: string; values: (number | null)[] }[];
  span: string;
  legend: string;
  source: string;
  drives?: CloudDayDrive[];
};

/**
 * The one colour each drive is drawn in wherever the box's card draws it as a series: "/" teal and the media drive gold,
 * the live tiles' own tokens. The percent tile and the two history panels both read this list.
 */
export const DRIVE_COLOUR: Record<string, string> = {
  root: 'var(--color-series-1)',
  media: 'var(--color-series-2)',
};

/** A drive's colour by its key; a key the list does not name is drawn in the text colour, never a tone. */
export function driveColour(key: string): string {
  return DRIVE_COLOUR[key] ?? 'var(--color-text)';
}

/** A stable name on one cell of a row's table (CloudWire.cs, CloudCellHook). */
export type CloudCellHook = { row: number; column: number; hook: string };

/** The parts of a card's answer only the box's card fills: optional, so every other card and an older body still draw. */
export type LeadParts = {
  /** Dials drawn in a row above the two, each with its key: the box's two drives. */
  lead_dials?: CloudDial[];
  /** Dials in degrees drawn in a row under the two, each with its key: the box's processor and its two GPUs. */
  temp_dials?: CloudDial[];
  /** A day of each drive among the live panels. */
  day_tile?: CloudDayTile | null;
  /** What the rail's line says when pointed at. */
  rail_title?: string | null;
};

/**
 * What a lead or temperature dial adds to a dial: its key, which its hooks are named for, a low line drawn as one amber
 * tick, and the unit its reading, lines and peak are in ("°C"); no unit means percent.
 */
export type DialMarks = {
  key?: string | null;
  low?: number | null;
  unit?: string | null;
  /** A line in the dial's own words ("cap 10", "amber <50 %"), printed in place of "amber N %"; null means those. */
  amber_text?: string | null;
  red_text?: string | null;
};

/**
 * What a history-only series adds (CloudWire.cs, CloudSeries): a hook for its panel, no rolls or events on it, the
 * drive it is (so it is drawn in that drive's one colour), what its panel says in place of a figure while it has no
 * reading, the unit it reads in ("°C", no unit means percent) and the series colour it wears whatever its place.
 */
export type SeriesFlags = {
  hook?: string | null;
  marks?: boolean;
  drive?: string | null;
  empty?: string | null;
  unit?: string | null;
  shade?: string | null;
};

/**
 * A day tile as one more live panel: every line on 0 to 100 %, oldest on the left, now at the right, each drive's line in
 * its own colour with its figure ("/ 42.3 %") beside it, and the key one entry a drive by its long label, a drive not
 * drawn saying why.
 */
export function dayPanel(tile: CloudDayTile): LivePanel & { span: string; legend: string } {
  const line = (values: (number | null)[]) =>
    linePath(
      values.map((value, i) => ({
        x: values.length < 2 ? 0 : (i / (values.length - 1)) * LIVE_BOX.width,
        y: value === null ? null : LIVE_BOX.height * (1 - Math.max(0, Math.min(100, value)) / 100),
      }))
    );
  const drives = tile.drives ?? [];
  const drawn = drives.filter((d) => d.not_drawn === null);
  // A drive the tile draws carries its line's colour; one it does not draws an open grey chip, so no chip has a colour no line has.
  const look = (d: CloudDayDrive) =>
    d.not_drawn === null ? { colour: driveColour(d.key) } : NOT_DRAWN;
  return {
    key: tile.key,
    title: tile.title,
    figures: tile.figures,
    lines: tile.lines.map((l, i) => ({
      name: l.name,
      path: line(l.values),
      id: drawn[i]?.key,
      colour: drawn[i] === undefined ? undefined : driveColour(drawn[i].key),
    })),
    top: '100 %',
    span: tile.span,
    legend: tile.legend,
    figureEntries: drives.map((d) => ({
      id: d.key,
      name: `${d.short} ${d.figure}`,
      ...look(d),
    })),
    keyEntries: drives.map((d) => ({
      id: d.key,
      name: d.not_drawn ?? d.label,
      ...look(d),
    })),
  };
}

/** The hook on one cell of a row's table, or undefined. */
export function cellHook(
  hooks: CloudCellHook[] | undefined,
  row: number,
  column: number
): string | undefined {
  return hooks?.find((h) => h.row === row && h.column === column)?.hook;
}
