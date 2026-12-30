/**
 * Does:      Draws a lane's four stages as a list (Queued, Building, In the gate, Live), each with its mark (a tick when
 *            done, the gold ring for the one now, the red ring where the gate stopped it) and its one line. Stages,
 *            never a percent or a countdown.
 * Does not:  Decide a stage's mark or words (factoryWords.ts stagesOf does).
 * Used by:   FactoryLane.
 */
import type { FactoryStage } from '../../../lib/factoryWords';
import styles from './FactoryStages.module.css';

export function FactoryStages({ stages }: { stages: readonly FactoryStage[] }) {
  return (
    <section className={`op-glass ${styles.card}`} aria-labelledby="lane-stages-title">
      <h2 id="lane-stages-title" className={styles.title}>
        Stages
      </h2>
      <ol className={styles.stages} data-mock="lane-stages">
        {stages.map((stage, n) => (
          <li key={stage.name} className={styles[stage.mark]} data-mock="lane-stage">
            <i aria-hidden="true">{stage.mark === 'done' ? '✓' : n + 1}</i>
            <span>
              <strong>{stage.name}</strong>
              <small>{stage.note}</small>
            </span>
          </li>
        ))}
      </ol>
    </section>
  );
}
