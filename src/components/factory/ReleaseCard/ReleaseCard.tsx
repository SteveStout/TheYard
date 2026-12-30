/**
 * Does:      Draws one release's whole gate report card (ADR: The factory page leads with the gates): its chips, its
 *            summary with the link to its run on GitHub, a line a check from data/gates.json's card order judged from
 *            its card, and Check it yourself under them. A release's page and a public lane's page draw this; a lane's
 *            page reads its release's card for itself (ReleaseReport).
 * Does not:  Judge or word a line (reportWords.ts does) or read anything.
 * Used by:   FactoryRelease, FactoryLane.
 */
import { useReleases } from '../../../hooks/useReleases';
import type { Gate, GateCard } from '../../../lib/gates';
import { chipsOf, REPO, reportLines, summaryOf } from '../../../lib/reportWords';
import { ProofPanel } from '../ProofPanel';
import { ReportCard } from '../ReportCard';

/** A release's whole card: its lines, its summary with the run's link, and Check it yourself. */
export function ReleaseCard({
  card,
  gates,
  nowMs,
}: {
  card: GateCard;
  gates: readonly Gate[];
  nowMs: number;
}) {
  const rows = reportLines(gates, card).map((line) => ({
    key: String(line.item.at),
    mark: line.mark,
    name: line.item.name,
    note: line.note,
    value: line.value,
    seconds: line.seconds,
  }));
  return (
    <ReportCard
      chips={chipsOf(card)}
      rows={rows}
      summary={
        <>
          {summaryOf(card)}{' '}
          {card.run_id !== null && (
            <a href={`${REPO}/actions/runs/${card.run_id}`} target="_blank" rel="noreferrer">
              The run on GitHub →
            </a>
          )}
        </>
      }
    >
      <ProofPanel card={card} nowMs={nowMs} />
    </ReportCard>
  );
}

/** The card of one release, read once a visit; nothing while the read is out or when no card is kept for it. */
export function ReleaseReport({ version, nowMs }: { version: string; nowMs: number }) {
  const answer = useReleases({ release: version });
  return answer?.release ? (
    <ReleaseCard card={answer.release} gates={answer.gates} nowMs={nowMs} />
  ) : null;
}
