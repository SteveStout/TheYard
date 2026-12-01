/**
 * Does:      The Foreman card's three proof tiles, Hosted, Evaluated and Monitored, each a figure, a pill and the lines
 *            under it, with the shared ring on Evaluated and the cost line on Monitored. Every number is the API's.
 * Does not:  Decide a tone or read anything (the API sends the proof whole, or no proof), or draw when there is no proof.
 * Used by:   ForemanCard.
 */
import { dollars, percentOf, plural, shortDay, sparkPoints, thousands } from '../../../lib/foreman';
import { Ring } from '../../shared/Ring';
import type { ForemanProof as Proof, ForemanTone } from '../shared/types';
import fm from './ForemanCard.module.css';

const BICEP = 'https://github.com/SteveStout/TheYard/blob/main/infra/foundry.bicep';

function Pill({ tone }: { tone: ForemanTone }) {
  const shade = tone === 'red' ? fm.red : tone === 'amber' ? fm.amber : '';
  return <span className={`${fm.pill} ${shade}`.trim()}>{tone}</span>;
}

export function ForemanProof({ proof }: { proof: Proof }) {
  const { hosted, evaluated, monitored } = proof;
  const nights = monitored.nights.length;
  return (
    <ul className={fm.proof} data-testid="foreman-proof">
      <li className={`${fm.tile} op-glass op-tile`} data-testid="foreman-hosted">
        <h4>Hosted</h4>
        <div className={fm.big}>
          <b>{hosted.model}</b>
          <Pill tone={hosted.tone} />
        </div>
        <p>
          Foundry deployment{' '}
          <span className={fm.mono}>
            {hosted.account} / {hosted.deployment}
          </span>
          , declared in <a href={BICEP}>infra/foundry.bicep</a>
        </p>
        <p className={fm.quiet}>
          No key exists. The site&apos;s identity holds{' '}
          {hosted.site_roles === 1 ? 'one role' : plural(hosted.site_roles, 'role')} on it, read
          from Azure this hour.
        </p>
      </li>
      <li className={`${fm.tile} op-glass op-tile`} data-testid="foreman-evaluated">
        <h4>Evaluated</h4>
        <div className={fm.big}>
          <b>
            {evaluated.passed} of {evaluated.total}
          </b>
          <Ring
            value={evaluated.passed}
            max={Math.max(evaluated.total, 1)}
            inside={`${percentOf(evaluated.passed, evaluated.total)}%`}
            label={null}
          />
        </div>
        <p>
          Golden cases passed on the last change to the agent,{' '}
          <a href={evaluated.run_url}>CI run {evaluated.run_id}</a>, {shortDay(evaluated.date)}
        </p>
        <p className={fm.quiet}>
          Floor {evaluated.floor} of {evaluated.total}, graded by code. A change that scores under
          it fails the build.
        </p>
      </li>
      <li className={`${fm.tile} op-glass op-tile`} data-testid="foreman-monitored">
        <h4>Monitored</h4>
        <div className={fm.big}>
          <b className={fm.mono}>
            {Math.round(monitored.seconds)} s · ${dollars(monitored.cost)}
          </b>
          <Pill tone={monitored.tone} />
        </div>
        <p className={fm.mono}>
          Last night: {thousands(monitored.tokens)} tokens in{' '}
          {plural(monitored.tool_calls, 'tool call')}.
          {monitored.retries > 0 ? ` ${plural(monitored.retries, 'model turn')} retried.` : ''}
        </p>
        <svg
          className={fm.spark}
          viewBox="0 0 100 24"
          preserveAspectRatio="none"
          aria-hidden="true"
        >
          <polyline points={sparkPoints(monitored.nights)} />
        </svg>
        <p className={fm.quiet}>
          Cost per night, last {plural(nights, 'night')}. Each run is a trace in Application
          Insights, and <a href="#foreman-trace">last night&apos;s is below</a>.
        </p>
      </li>
    </ul>
  );
}
