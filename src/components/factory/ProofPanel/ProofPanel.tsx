/**
 * Does:      Draws "Check it yourself" under a release's report card (ADR: The factory page leads with the gates): the
 *            record inside the release's commit, its gate run on GitHub (deleted after 90 days at most) and the public
 *            signed proof, each with its mark, its sentence and its link, then the one command that prints or checks
 *            the record.
 * Does not:  Judge anything (reportWords.ts does) or read anything.
 * Used by:   ReleaseCard.
 */
import type { GateCard } from '../../../lib/gates';
import { MARK_SIGN } from '../../../lib/gateStations';
import { proofOf } from '../../../lib/reportWords';
import styles from './ProofPanel.module.css';

export function ProofPanel({ card, nowMs }: { card: GateCard; nowMs: number }) {
  const proof = proofOf(card, nowMs);
  return (
    <div className={styles.proof} data-mock="proof-panel">
      <h3 className={styles.title}>Check it yourself</h3>
      <ol className={styles.steps}>
        {proof.steps.map((step) => (
          <li key={step.name} className={styles.step} data-mark={step.mark} data-mock="proof-step">
            <span className={styles.mark} aria-hidden="true">
              {MARK_SIGN[step.mark]}
            </span>
            <span>
              <b>{step.name}</b>
              <span className={styles.words}>
                {step.words}{' '}
                {step.link && (
                  <a href={step.link.href} target="_blank" rel="noreferrer">
                    {step.link.words}
                  </a>
                )}
              </span>
            </span>
          </li>
        ))}
      </ol>
      {proof.command && (
        <>
          <p className={styles.words}>{proof.commandWords}</p>
          <code className={styles.command} data-mock="proof-command">
            {proof.command}
          </code>
        </>
      )}
    </div>
  );
}
