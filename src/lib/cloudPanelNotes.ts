/**
 * Does:      Places the two notes a chart panel may carry beyond its lines (ADR: The box reports itself, the addendum
 *            "the temperatures on dials and in the chart"): how far its amber and red labels move apart when the lines
 *            sit too close to print both (the GPUs' 75 and 80), and "history starts Tue 29" inside the frame while a
 *            history-only series is younger than the window. Plain functions over the server's chart.
 * Does not:  Move a line, draw anything (CloudPanel.tsx does), or decide when a history starts: the first point the
 *            server sends with a value is the answer. No React in here.
 * Used by:   src/components/admin/CloudChart/CloudPanel.tsx.
 */
import { WEEKDAYS, type ChartSeries } from './cloudChart';

/** The least gap, in pixels, kept between a panel's two line labels. */
export const LINE_LABEL_GAP = 9;

/** The narrowest span, in pixels, before a series' first reading that holds the history note without it sitting on the line. */
export const HISTORY_NOTE_PX = 130;

/**
 * How far each of a panel's two line labels moves away from the other: half the shortfall when the amber label sits
 * closer than the gap under the red one, else nothing. The lines themselves stay where their levels put them.
 */
export function labelPush(amberY: number, redY: number, gap: number = LINE_LABEL_GAP): number {
  return Math.max(0, (gap - (amberY - redY)) / 2);
}

/**
 * The note a single-series panel whose series says when its history starts (it carries `empty`) prints inside its frame
 * while its first reading falls inside the window: "history starts Tue 29", the UTC day of the first point with a value,
 * named as the axis names days. Null with nothing read (the head says so), with no `empty`, on a shared panel, or when
 * the span before the first reading is narrower than the note.
 */
export function historyNote(
  series: ChartSeries[],
  x: (atMs: number) => number,
  left: number
): string | null {
  const only = series.length === 1 ? series[0] : undefined;
  if (only?.empty == null) return null;
  const first = only.points.find((p) => p.value !== null);
  if (first === undefined || x(first.at_ms) - left < HISTORY_NOTE_PX) return null;
  const day = new Date(first.at_ms);
  return `history starts ${WEEKDAYS[day.getUTCDay()]} ${day.getUTCDate()}`;
}
