import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { ForemanAgent, ForemanGraded, ForemanProof, ForemanTrace } from '../shared/types';
import { ForemanCause } from './ForemanCause';
import { ForemanGradedBox, ForemanHow, ForemanTraceSection } from './ForemanNight';
import { ForemanProof as Proof } from './ForemanProof';

// The Foreman's model rung as the mockup draws it, from a sample night: every figure is the API's, every fixed
// sentence is the mockup's, and nothing reads an em dash, an exclamation point or "Let's".
const proof: ForemanProof = {
  hosted: {
    model: 'gpt-5-mini',
    account: 'foundry-theyard-ss',
    deployment: 'foreman-mini',
    site_roles: 1,
    tone: 'fine',
  },
  evaluated: {
    passed: 11,
    total: 12,
    floor: 10,
    run_id: 41872,
    run_url: 'https://github.com/SteveStout/TheYard/actions/runs/41872',
    date: '2026-11-28',
    tone: 'fine',
  },
  monitored: {
    seconds: 41.2,
    cost: 0.0123,
    tokens: 18240,
    tool_calls: 6,
    retries: 1,
    nights: [0.011, 0.012, 0.013],
    tone: 'amber',
  },
};

const agent: ForemanAgent = {
  confidence: 'medium',
  sources_checked: 5,
  dropped: 1,
  lead: null,
  claims: [
    {
      id: 7,
      text: 'The share read 30,448 transactions in the day.',
      citations: [
        { kind: 'card', label: 'The job-hunt share, 30,448' },
        { kind: 'row', label: '01:00 9,120' },
      ],
    },
    {
      id: 8,
      text: 'Ruled out: the site itself.',
      citations: [{ kind: 'card', label: 'The blob service, 25 MB' }],
    },
  ],
};

const trace: ForemanTrace = {
  trace_id: '7c1e52a0f00d',
  available: true,
  note: null,
  steps: [
    { name: 'Model turn', ms: 5900, tokens: 2410 },
    { name: 'Tool: ReadCard share', ms: 200, tokens: null },
  ],
};

const text = (html: string) =>
  html
    .replace(/<[^>]+>/g, ' ')
    .replace(/&#x27;/g, "'")
    .replace(/&amp;/g, '&')
    .replace(/\s+/g, ' ')
    .trim();

const render = (element: Parameters<typeof renderToStaticMarkup>[0]) =>
  renderToStaticMarkup(element);

describe('the three proof tiles', () => {
  const html = render(createElement(Proof, { proof }));
  const words = text(html);

  it('name the deployment, link its Bicep file and say no key exists', () => {
    expect(words).toContain(
      'Foundry deployment foundry-theyard-ss / foreman-mini , declared in infra/foundry.bicep'
    );
    expect(html).toContain(
      'href="https://github.com/SteveStout/TheYard/blob/main/infra/foundry.bicep"'
    );
    expect(words).toContain("No key exists. The site's identity holds one role on it");
  });

  it('give the score, the run that made it and the floor', () => {
    expect(words).toContain('11 of 12');
    expect(words).toContain('92%');
    expect(words).toContain('CI run 41872 , 28 Nov');
    expect(words).toContain('Floor 10 of 12, graded by code.');
  });

  it('give last night in seconds, dollars, tokens and tool calls, with one cost line', () => {
    expect(words).toMatch(/41 s · \$0\.012/);
    expect(words).toContain('Last night: 18,240 tokens in 6 tool calls. 1 model turn retried.');
    expect(html.match(/<polyline /g)).toHaveLength(1);
    expect(html).toContain('href="#foreman-trace"');
    expect(words).toContain('Cost per night, last 3 nights.');
    expect(words).toContain('amber');
  });

  it('say how many roles when it is not one, and leave retries out at zero', () => {
    const other = text(
      render(
        createElement(Proof, {
          proof: {
            ...proof,
            hosted: { ...proof.hosted, site_roles: 2 },
            monitored: { ...proof.monitored, retries: 0 },
          },
        })
      )
    );
    expect(other).toContain('holds 2 roles on it');
    expect(other).not.toContain('retried');
  });
});

describe('the likely cause', () => {
  it('is written by the agent, with code confidence, sources, drops and a chip a source', () => {
    const html = render(createElement(ForemanCause, { agent, cause: 'unused', adminKey: null }));
    const words = text(html);
    expect(words).toContain(
      'written by the agent Confidence: medium 5 sources checked 1 sentence dropped'
    );
    expect(html.match(/data-testid="foreman-claim"/g)).toHaveLength(2);
    expect(html.match(/data-testid="foreman-cite"/g)).toHaveLength(3);
    expect(words).toContain('card: The job-hunt share, 30,448');
    expect(words).toContain('Code checks each sentence');
    expect(html).not.toContain('foreman-grade');
  });

  it('leaves the drops out at zero, opens with the lead when there is one and grades with the key', () => {
    const html = render(
      createElement(ForemanCause, {
        agent: { ...agent, dropped: 0, sources_checked: 1, lead: 'No cause with confidence.' },
        cause: 'unused',
        adminKey: 'key',
      })
    );
    const words = text(html);
    expect(words).toContain('1 source checked');
    expect(words).not.toMatch(/sentences? dropped/);
    expect(words).toMatch(/^written by the agent .* No cause with confidence\. The share/);
    expect(html.match(/data-testid="foreman-grade"/g)).toHaveLength(2);
    expect(words).toContain('Agree Wrong Not an incident');
  });

  it('is the computed sentence alone in the same box when the agent wrote nothing', () => {
    const html = render(
      createElement(ForemanCause, {
        agent: null,
        cause: 'No cause with confidence.',
        adminKey: 'key',
      })
    );
    expect(html).toContain('data-testid="foreman-cause"');
    expect(text(html)).toBe('No cause with confidence.');
  });
});

describe('graded, how a night runs and the trace', () => {
  const graded: ForemanGraded = { total: 9, agreed: 7, wrong: 1, not_incident: 1, golden: 12 };

  it('counts the grades, and with none says what the golden set holds', () => {
    expect(text(render(createElement(ForemanGradedBox, { graded })))).toContain(
      '9 findings graded so far: 7 agreed, 1 wrong, 1 not an incident.'
    );
    expect(
      text(render(createElement(ForemanGradedBox, { graded: { ...graded, total: 0 } })))
    ).toContain('0 findings graded so far. The golden set holds 12 recorded nights.');
  });

  it('draws four steps in order', () => {
    const html = render(createElement(ForemanHow));
    expect([...html.matchAll(/<b>([^<]+)<\/b>/g)].map((match) => match[1])).toEqual([
      'Read',
      'Reason',
      'Check',
      'Grade',
    ]);
  });

  it('reads the steps with their seconds and tokens, and names the trace id', () => {
    const words = text(render(createElement(ForemanTraceSection, { trace })));
    expect(words).toContain('1. Model turn 5.9 s · 2,410 tokens');
    expect(words).toContain('2. Tool: ReadCard share 0.2 s');
    expect(words).toContain("Read back from Application Insights by the run's trace id, 7c1e52a0.");
  });

  it('says in one sentence why a trace is not there yet', () => {
    const html = render(
      createElement(ForemanTraceSection, {
        trace: { ...trace, available: false, steps: [], note: 'Not ingested yet.' },
      })
    );
    expect(text(html)).toBe('Not ingested yet.');
    expect(html).not.toContain('<table');
  });
});

describe('the card in the page voice', () => {
  it("holds no em dash, exclamation point or Let's", () => {
    const all = [
      render(createElement(Proof, { proof })),
      render(createElement(ForemanCause, { agent, cause: '', adminKey: 'key' })),
      render(createElement(ForemanHow)),
      render(createElement(ForemanTraceSection, { trace })),
    ]
      .map(text)
      .join(' ');
    expect(all).not.toMatch(/\u2014|!|Let's/);
  });
});
