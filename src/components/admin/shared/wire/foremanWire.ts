/**
 * The Foreman's page, as its card draws it: what happened, the readings, the
 * likely cause, where to start and what it could not read, and from the model
 * rung the night it is for, what the agent wrote as code admitted it, last
 * night's trace, the three proofs and the grades. Each of the last five is null
 * until its rung, and the card draws a section only when its field is there.
 * Types only. Its own file because the card has its own endpoint.
 */

/** One card the Foreman read. Sent by GET /api/admin/foreman. */
export type ForemanCardReading = {
  key: string;
  title: string;
  tone: 'fine' | 'amber' | 'red' | 'unread';
  headline: string | null;
  note: string | null;
};

/** Where to start on a card that moved. Sent by GET /api/admin/foreman. */
export type ForemanStart = { card: string; record: string; file: string; test: string };

/** One source a kept sentence cites: a chip reading "kind: label". */
export type ForemanCite = { kind: 'card' | 'row' | 'record' | 'file'; label: string };

/** One sentence the check kept; its id is what a grade names. */
export type ForemanClaim = { id: number; text: string; citations: ForemanCite[] };

/** What the agent wrote, as code admitted it. Confidence is code's. */
export type ForemanAgent = {
  confidence: 'high' | 'medium' | 'low';
  sources_checked: number;
  dropped: number;
  /** Rung 0's computed sentence when confidence is low, so the kept sentences read as leads. */
  lead: string | null;
  claims: ForemanClaim[];
};

/** One span of last night's run. Tokens only on a model turn. */
export type ForemanTraceStep = { name: string; ms: number; tokens: number | null };

/** Last night's trace, read back from the workspace by its trace id. */
export type ForemanTrace = {
  trace_id: string;
  available: boolean;
  note: string | null;
  steps: ForemanTraceStep[];
};

/** A proof tile's tone. */
export type ForemanTone = 'fine' | 'amber' | 'red';

/** The three proofs, all three or none. */
export type ForemanProof = {
  hosted: {
    model: string;
    account: string;
    deployment: string;
    site_roles: number;
    tone: ForemanTone;
  };
  evaluated: {
    passed: number;
    total: number;
    floor: number;
    run_id: number;
    run_url: string;
    date: string;
    tone: ForemanTone;
  };
  monitored: {
    seconds: number;
    cost: number;
    tokens: number;
    tool_calls: number;
    retries: number;
    /** Cost per night, oldest first, the last 30 at most. */
    nights: number[];
    tone: ForemanTone;
  };
};

/** What a person graded. */
export type ForemanGraded = {
  total: number;
  agreed: number;
  wrong: number;
  not_incident: number;
  golden: number;
};

/** The page. Sent by GET /api/admin/foreman. */
export type ForemanPage = {
  as_of_ms: number;
  version: string;
  what: string;
  readings: ForemanCardReading[];
  cause: string;
  start: ForemanStart[];
  could_not_read: string[];
  markdown: string;
  /** The night the page is for, yyyy-MM-dd, or null while no night is stored. */
  night: string | null;
  agent: ForemanAgent | null;
  trace: ForemanTrace | null;
  proof: ForemanProof | null;
  graded: ForemanGraded | null;
};
