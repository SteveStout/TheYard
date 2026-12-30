/**
 * Does:      Draws one panel of a card's chart (ADR: One frame for every resource, the addendum on how a card draws
 *            time): its own amber and red lines labelled in the left margin, light day lines, each roll's span shaded
 *            at an hour or a day, Azure's events and (at an hour or a day) each roll at full height, the peak band at
 *            seven and thirty days, and the series last and heaviest, so the reading is the darkest thing on it. A
 *            series in a unit (a temperature in °C) reads in it on the same 0 to 100 scale, its red line named max;
 *            two labels too close to print both move apart, and a young history says inside the frame when it starts.
 * Does not:  Decide which panels a chart has, which marks are lines or where a label goes (src/lib/cloudChart.ts
 *            and src/lib/cloudPanelNotes.ts do), or draw the time axis and the legend (CloudChart.tsx does).
 * Used by:   src/components/admin/CloudChart/CloudChart.tsx.
 */
import type { CSSProperties } from 'react';
import { driveColour } from '../../../lib/box/boxDisks';
import { linePath, yOf } from '../../../lib/cloud';
import { sharedColour } from '../../../lib/seriesKey';
import {
  bandsShown,
  fullLines,
  isWide,
  lineLabel,
  midnights,
  peakBand,
  type Chart,
  type Panel,
} from '../../../lib/cloudChart';
import { historyNote, labelPush } from '../../../lib/cloudPanelNotes';
import styles from './CloudChart.module.css';

export const LEFT = 58;
export const RIGHT = 8;
const TOP = 6;
const BOTTOM = 4;

/** The class a series is drawn in, by its place in the chart: teal first, dark green second, then the quieter two. */
const SERIES = ['first', 'second', 'third', 'fourth'] as const;

/**
 * How a series is drawn: the class for its place in the chart; lines that share one panel, the colours furthest apart
 * first (teal, gold, grey, dark green, src/lib/seriesKey.ts); a drive's history, its drive's one colour (the list in
 * src/lib/box/boxDisks.ts the live tiles read); a series with a shade of its own (a temperature), that class, its part's
 * load colour. The panel's chip and key read this same answer, so they cannot drift.
 */
export function seriesLook(
  chart: Chart,
  series: Panel['series'][number],
  panel?: Panel
): { tone?: string; colour?: string } {
  if (series.drive != null) return { colour: driveColour(series.drive) };
  const shade = SERIES.find((name) => name === series.shade);
  if (shade !== undefined) return { tone: styles[shade] };
  if (panel !== undefined && panel.series.length > 1)
    return { colour: sharedColour(panel.series.indexOf(series)) };
  return { tone: styles[SERIES[Math.max(0, chart.series.indexOf(series)) % SERIES.length]] };
}

export function CloudPanel({
  chart,
  panel,
  window,
  width,
  height,
  x,
  endMs,
}: {
  chart: Chart;
  panel: Panel;
  window: string;
  width: number;
  height: number;
  x: (atMs: number) => number;
  endMs: number;
}) {
  // A history-only panel (a drive's space) draws no rolls and no events: a deploy does not move it.
  const marked = panel.series.some((s) => s.marks !== false);
  const plot = height - TOP - BOTTOM;
  const y = (percent: number) => TOP + yOf(percent, plot);
  const wide = isWide(window);
  // A panel of one series in a unit (a temperature) reads in it; every other panel in percent.
  const unit = panel.series.length === 1 ? (panel.series[0].unit ?? null) : null;
  const lines = [
    ...(panel.amber === null ? [] : [{ kind: 'amber' as const, level: panel.amber }]),
    ...(panel.red === null ? [] : [{ kind: 'red' as const, level: panel.red }]),
  ].filter((line) => line.level <= 100);
  // Two labels closer than they print (the GPUs' 75 and 80) each move away from the other; the lines stay.
  const push =
    panel.amber === null || panel.red === null ? 0 : labelPush(y(panel.amber), y(panel.red));
  const note = historyNote(panel.series, x, LEFT);
  return (
    <svg
      className={styles.panel}
      width={width}
      height={height}
      viewBox={`0 0 ${width} ${height}`}
      role="img"
      aria-label={`${panel.name}${lines.map((l) => `, ${lineLabel(l.kind, l.level, unit)} ${unit ?? '%'}`).join('')}`}
      data-testid="cloud-panel"
    >
      <rect className={styles.frame} x={LEFT} y={TOP} width={width - LEFT - RIGHT} height={plot} />
      {midnights(chart.start_ms, endMs).map((at) => (
        <line key={at} className={styles.grid} x1={x(at)} x2={x(at)} y1={TOP} y2={TOP + plot} />
      ))}
      <text className={styles.axis} x={LEFT - 6} y={TOP + plot} textAnchor="end">
        {`0 ${unit ?? '%'}`}
      </text>
      {note !== null && (
        <text
          className={styles.axis}
          x={LEFT + 8}
          y={TOP + plot / 2 + 3}
          data-mock="history-starts"
        >
          {note}
        </text>
      )}
      {/* #region deploy-bands */}
      {/* Each roll shaded behind the lines at an hour or a day, so a spike inside one reads as the deploy it was. */}
      {marked &&
        bandsShown(window) &&
        chart.bands.map((band) => (
          <rect
            key={`${band.start_ms}-${band.title}`}
            className={styles.band}
            x={x(band.start_ms)}
            y={TOP}
            width={Math.max(2, x(band.end_ms) - x(band.start_ms))}
            height={plot}
            data-testid="cloud-band"
          >
            <title>{band.title}</title>
          </rect>
        ))}
      {/* #endregion deploy-bands */}
      {lines.map((line) => (
        <g key={line.kind} data-testid="cloud-line-label">
          <line
            className={line.kind === 'red' ? styles.redLine : styles.amberLine}
            x1={LEFT}
            x2={width - RIGHT}
            y1={y(line.level)}
            y2={y(line.level)}
          />
          <text
            className={line.kind === 'red' ? styles.redText : styles.amberText}
            x={LEFT - 6}
            y={y(line.level) + 3 + (line.kind === 'red' ? -push : push)}
            textAnchor="end"
          >
            {lineLabel(line.kind, line.level, unit)}
          </text>
        </g>
      ))}
      {/* #region plan-markers */}
      {/* What Azure did as a red dotted line at full height; a roll as a gold line with a triangle, at an hour or a day. */}
      {(marked ? fullLines(chart.marks, window) : []).map((mark) =>
        mark.kind === 'deploy' ? (
          <g key={`${mark.at_ms}-${mark.title}`} className={styles.deploy}>
            <line x1={x(mark.at_ms)} x2={x(mark.at_ms)} y1={TOP} y2={TOP + plot} />
            <path
              d={`M ${x(mark.at_ms) - 3.5} ${TOP} L ${x(mark.at_ms) + 3.5} ${TOP} L ${x(mark.at_ms)} ${TOP + 6} Z`}
            />
            <title>{mark.title}</title>
          </g>
        ) : (
          <line
            key={`${mark.at_ms}-${mark.title}`}
            className={styles.event}
            x1={x(mark.at_ms)}
            x2={x(mark.at_ms)}
            y1={TOP}
            y2={TOP + plot}
            data-testid="cloud-event"
          >
            <title>{mark.title}</title>
          </line>
        )
      )}
      {/* #endregion plan-markers */}
      {panel.series.map((series) => {
        const look = seriesLook(chart, series, panel);
        const tone = look.tone ?? '';
        const own =
          look.colour === undefined
            ? undefined
            : ({ '--series-colour': look.colour } as CSSProperties);
        return (
          <g key={series.name}>
            {wide && (
              <path
                className={`${styles.peakBand} ${tone}`}
                style={own}
                d={peakBand(series.points, x, y)}
              />
            )}
            <path
              className={`${styles.line} ${tone}`}
              style={own}
              data-series={series.drive ?? series.name}
              d={linePath(
                series.points.map((p) => ({
                  x: x(p.at_ms),
                  y: p.value === null ? null : y(p.value),
                }))
              )}
            >
              <title>{series.name}</title>
            </path>
          </g>
        );
      })}
    </svg>
  );
}
