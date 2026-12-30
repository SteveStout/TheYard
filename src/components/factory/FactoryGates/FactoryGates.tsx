/**
 * Does:      Draws the factory's Gates tab at ?view=factory&tab=gates (ADR: The factory page leads with the gates): the
 *            three tabs, the four figures, what each gate checks and stopped, every release and what proves it, the
 *            stopped runs and CodeRabbit week by week, the fifteen numbers, the latest stopped runs and Keep going,
 *            from the releases answer read once a visit. While it is out the tab says so and draws no empty value.
 * Does not:  Count or word anything (gateTab.ts does) or read on its own beyond that one read.
 * Used by:   FactoryPage.
 */
import { useReleases } from '../../../hooks/useReleases';
import { factoryTabs } from '../../../lib/factory';
import { figuresOf } from '../../../lib/gateTab';
import { FactoryKeep } from '../FactoryKeep';
import type { FactoryMoves } from '../FactoryLive';
import { FactoryTabs } from '../FactoryTabs';
import { GateCharts } from '../GateCharts';
import { GateList } from '../GateList';
import { ProofWall } from '../ProofWall';
import { RatchetTable } from '../RatchetTable';
import { StopList } from '../StopList';
import styles from './FactoryGates.module.css';

export function FactoryGates({ moves }: { moves: FactoryMoves }) {
  const answer = useReleases();
  return (
    <div className={styles.gates} data-mock="gates-body">
      <FactoryTabs
        label="The factory's views"
        mock="factory-tabs"
        tabs={factoryTabs('gates')}
        onMove={moves.onMove}
      />
      {answer === null ? (
        <p className={styles.hold}>Reading the gate…</p>
      ) : (
        <>
          <div className={styles.figures} data-mock="gates-figures">
            {figuresOf(answer).map(([figure, words]) => (
              <div
                key={words}
                className={`op-glass op-tile ${styles.figure}`}
                data-mock="gates-figure"
              >
                <b>{figure}</b>
                <span>{words}</span>
              </div>
            ))}
          </div>
          <GateList answer={answer} onOpenDoc={moves.onOpenDoc} />
          <ProofWall
            answer={answer}
            onOpenRelease={(version) => moves.onMove(`release=${version}`)}
          />
          <GateCharts answer={answer} />
          <RatchetTable answer={answer} onOpenDoc={moves.onOpenDoc} />
          <StopList
            gates={answer.gates}
            stops={answer.stops.latest}
            onOpenRun={(run) => moves.onMove(`run=${run}`)}
          />
        </>
      )}
      <FactoryKeep
        onOpenReview={moves.onOpenReview}
        onOpenGate={() => moves.onOpenDoc('quality')}
        gate={{ words: 'The fifteen numbers →', doc: 'quality' }}
        onBook={moves.onBook}
      />
    </div>
  );
}
