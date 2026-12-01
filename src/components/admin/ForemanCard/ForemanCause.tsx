/**
 * Does:      The Foreman card's likely cause as a box: with the agent's answer, the meta row (who wrote it, code's
 *            confidence, the sources checked, the sentences dropped), rung 0's lead when confidence is low, each kept
 *            sentence with its chips and, for the operator, its three grade controls, then the line on what code
 *            checks; with no answer, the page's computed sentence alone in the same box.
 * Does not:  Decide what is kept or how confident it is (the API's check does), or show a grade control without the key.
 * Used by:   ForemanCard.
 */
import { useState } from 'react';
import { plural } from '../../../lib/foreman';
import { request } from '../../../lib/request';
import cardStyles from '../shared/card.module.css';
import type { ForemanAgent, ForemanClaim } from '../shared/types';
import fm from './ForemanCard.module.css';

type Verdict = 'agree' | 'wrong' | 'not_incident';

/** The three grade controls on one sentence, behind the operator's key. */
function Grade({ claim, adminKey }: { claim: ForemanClaim; adminKey: string }) {
  const [state, setState] = useState<'idle' | 'wrong' | 'busy' | 'done' | 'refused'>('idle');
  const [cause, setCause] = useState('');
  const send = (verdict: Verdict) => {
    setState('busy');
    const body = verdict === 'wrong' ? { verdict, real_cause: cause.trim() } : { verdict };
    void request(`/api/admin/foreman/findings/${claim.id}/grade`, {
      method: 'POST',
      headers: { 'X-Admin-Key': adminKey, 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    })
      .then((r) => setState(r.ok ? 'done' : 'refused'))
      .catch(() => setState('refused'));
  };
  if (state === 'done') return <p className={cardStyles.muted}>Graded.</p>;
  return (
    <div className={fm.grade} data-testid="foreman-grade">
      <button
        type="button"
        className={cardStyles.back}
        disabled={state === 'busy'}
        onClick={() => send('agree')}
      >
        Agree
      </button>
      <button
        type="button"
        className={cardStyles.back}
        disabled={state === 'busy'}
        onClick={() => setState('wrong')}
      >
        Wrong
      </button>
      <button
        type="button"
        className={cardStyles.back}
        disabled={state === 'busy'}
        onClick={() => send('not_incident')}
      >
        Not an incident
      </button>
      {state === 'wrong' ? (
        <>
          <input
            type="text"
            maxLength={400}
            value={cause}
            placeholder="The real cause"
            aria-label="The real cause"
            onChange={(event) => setCause(event.target.value)}
          />
          <button
            type="button"
            className={cardStyles.back}
            disabled={cause.trim() === ''}
            onClick={() => send('wrong')}
          >
            Save
          </button>
        </>
      ) : null}
      {state === 'refused' ? (
        <span className={cardStyles.muted}>The grade was not saved.</span>
      ) : null}
    </div>
  );
}

export function ForemanCause({
  agent,
  cause,
  adminKey,
}: {
  agent: ForemanAgent | null;
  cause: string;
  adminKey: string | null;
}) {
  if (agent === null) {
    return (
      <div className={fm.model} data-testid="foreman-cause">
        <p>{cause}</p>
      </div>
    );
  }
  return (
    <div className={fm.model} data-testid="foreman-cause">
      <div className={fm.meta}>
        <span className={`${fm.pill} ${fm.blue}`}>written by the agent</span>
        <span>Confidence: {agent.confidence}</span>
        <span>{plural(agent.sources_checked, 'source')} checked</span>
        {agent.dropped > 0 ? <span>{plural(agent.dropped, 'sentence')} dropped</span> : null}
      </div>
      {agent.lead === null ? null : <p>{agent.lead}</p>}
      <ol className={fm.claims} aria-label="What the agent wrote, a sentence at a time">
        {agent.claims.map((claim) => (
          <li key={claim.id} data-testid="foreman-claim">
            <p>{claim.text}</p>
            <ul className={fm.cite} aria-label="The sources this sentence cites">
              {claim.citations.map((cite) => (
                <li key={`${cite.kind}:${cite.label}`} data-testid="foreman-cite">
                  {cite.kind}: {cite.label}
                </li>
              ))}
            </ul>
            {adminKey === null || adminKey === '' ? null : (
              <Grade claim={claim} adminKey={adminKey} />
            )}
          </li>
        ))}
      </ol>
      <p className={`${fm.quiet} ${cardStyles.muted}`}>
        Code checks each sentence: the reading it names must exist and hold the figure it quotes. A
        sentence that fails is dropped before the page is shown.
      </p>
    </div>
  );
}
