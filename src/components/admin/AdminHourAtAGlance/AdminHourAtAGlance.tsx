// The "This hour" panel some Admin cards show: two rings for response time and the hour's
// counts below them. It draws a summary already worked out in src/lib/bench.ts from the same
// data as the tiles, so the panel and the tiles always agree. It is its own file because the
// workbench places it either beside the open card or above it, and the panel is the same in both. The two rows
// that name the rings' arcs carry a chip of the arc's own colour (the series key, ADR-080's addendum on it).
import { Readout } from '../../shared/Readout';
import { Ring, RING_FILL } from '../../shared/Ring';
import { SeriesChip } from '../SeriesKey';
import type { HourGlance } from '../../../lib/bench';
import styles from '../AdminPanel/AdminPanel.module.css';

/** Which arc each row names: the typical answer is the inner (p50) arc, the ninety-fifth the outer. */
const ARC_OF: Record<string, string> = {
  'Typical answer': RING_FILL.second,
  'Ninety-fifth': RING_FILL.first,
};

/**
 * The "This hour" panel: two rings for response time (p95 outside, p50
 * inside, both against the same scale), the number in words in the middle,
 * and the hour's counts below.
 * It uses the same data as the tiles, so the two always agree.
 */
export function AdminHourAtAGlance({
  glance,
  beside,
}: {
  /** The hour's summary: ring values, the words inside and the rows of counts. */
  glance: HourGlance;
  /** True when the panel sits in a column beside the card, which draws the rings larger. */
  beside: boolean;
}) {
  return (
    <section
      className={`${beside ? styles.hourBeside : styles.hourAbove} op-glass`}
      aria-labelledby="bench-hour-title"
      data-testid="bench-hour"
    >
      <h2 className={styles.hourTitle} id="bench-hour-title">
        This hour
      </h2>
      {glance.stretch !== '' && (
        <p className={styles.hourStretch} data-testid="bench-hour-stretch">
          {glance.stretch}
        </p>
      )}
      <div className={styles.hourBody}>
        <Ring
          value={glance.ring?.p95 ?? 0}
          max={glance.ring?.max ?? 1}
          second={{ value: glance.ring?.p50 ?? 0, max: glance.ring?.max ?? 1 }}
          size={beside ? 'large' : 'page'}
          inside={glance.inside}
          label={glance.label}
          testId="bench-hour-ring"
          graduated
        />
        <Readout
          rows={glance.rows.map(([label, value]) => [
            label,
            value,
            ARC_OF[label] === undefined ? undefined : (
              <SeriesChip key="arc" entry={{ colour: ARC_OF[label] }} inline />
            ),
          ])}
          testId="bench-hour-readout"
        />
      </div>
    </section>
  );
}
