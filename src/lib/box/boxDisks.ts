/**
 * Does:      Types the parts of a card's answer only the box's card sends (its lead dials, its day tile, the rail's
 *            title, the hooks on a row and a cell, a history-only series) and lays the day tile out as one more live
 *            panel (ADR: The box reports itself, the addendum on the disks at the front). The server reads each drive
 *            once and owns every figure and word; these functions only place them.
 * Does not:  Read a route, decide a figure, a tone or a word, or draw anything. No React in here.
 * Used by:   src/lib/cloud.ts, src/components/admin/BoxCard/BoxLivePanels.tsx, src/components/admin/CloudRows/CloudRows.tsx.
 */
import { linePath, type CloudDial } from '../cloud';
import { LIVE_BOX, type LivePanel } from './boxLive';

/** A day of kept readings among the live panels, as GET /api/admin/cloud/box sends it (CloudWire.cs, CloudDayTile). */
export type CloudDayTile = {
  key: string;
  title: string;
  figures: string;
  lines: { name: string; values: (number | null)[] }[];
  span: string;
  legend: string;
  source: string;
};

/** A stable name on one cell of a row's table (CloudWire.cs, CloudCellHook). */
export type CloudCellHook = { row: number; column: number; hook: string };

/** The parts of a card's answer only the box's card fills: optional, so every other card and an older body still draw. */
export type LeadParts = {
  /** Dials drawn in a row above the two, each with its key: the box's two drives. */
  lead_dials?: CloudDial[];
  /** A day of each drive among the live panels. */
  day_tile?: CloudDayTile | null;
  /** What the rail's line says when pointed at. */
  rail_title?: string | null;
};

/** What a lead dial adds to a dial: its key, which its hooks are named for, and a low line drawn as one amber tick. */
export type DialMarks = {
  key?: string | null;
  low?: number | null;
};

/**
 * What a history-only series adds (CloudWire.cs, CloudSeries): a hook for its panel, no rolls or events on it, which of
 * the chart's four colours it is drawn in, and what its panel says in place of a figure while it has no reading.
 */
export type SeriesFlags = {
  hook?: string | null;
  marks?: boolean;
  colour?: number | null;
  empty?: string | null;
};

/** A day tile as one more live panel: every line on 0 to 100 %, oldest on the left, now at the right. */
export function dayPanel(tile: CloudDayTile): LivePanel & { span: string; legend: string } {
  const line = (values: (number | null)[]) =>
    linePath(
      values.map((value, i) => ({
        x: values.length < 2 ? 0 : (i / (values.length - 1)) * LIVE_BOX.width,
        y: value === null ? null : LIVE_BOX.height * (1 - Math.max(0, Math.min(100, value)) / 100),
      }))
    );
  return {
    key: tile.key,
    title: tile.title,
    figures: tile.figures,
    lines: tile.lines.map((l) => ({ name: l.name, path: line(l.values) })),
    top: '100 %',
    span: tile.span,
    legend: tile.legend,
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
