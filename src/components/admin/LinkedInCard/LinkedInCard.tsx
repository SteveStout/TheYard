/**
 * Does:      The Admin tab's LinkedIn posting card (ADR: LinkedIn posting through the self-serve API): whether posts go
 *            to LinkedIn by its API now, the 60-day clock in ten readings, the result strip after LinkedIn sends the
 *            operator back, and with the operator's key the Connect LinkedIn button or the Reconnect and calendar links.
 * Does not:  Word the state line, the readings or the note (GET /api/linkedin/status sends each one), or hold the token,
 *            which never reaches the page.
 * Used by:   AdminBenchCard, through cardChunks.ts.
 */
import { useState } from 'react';
import {
  linkedInReturn,
  returnStrip,
  type LinkedInFact,
  type LinkedInStatus,
} from '../../../lib/linkedin';
import { request } from '../../../lib/request';
import styles from '../shared/card.module.css';
import { About, failed, tonePill, TONE_WORDS, useRead } from '../shared/common';
import { CardState } from '../shared/CardState';
import { type Column, DataTable } from '../DataTable';

const columns: Column<LinkedInFact>[] = [
  { name: 'Reading', rowHeader: true, cell: (row) => row.reading },
  { name: 'Now', cell: (row) => row.now },
];

/** A link drawn as the site's own button. */
const linkLook = { textDecoration: 'none' } as const;

export default function LinkedInCard({
  tick,
  adminKey,
}: {
  tick: number;
  adminKey: string | null;
}) {
  const status = useRead<LinkedInStatus>('/api/linkedin/status', tick);
  const [busy, setBusy] = useState(false);
  const [refused, setRefused] = useState<string | null>(null);

  // The keyed connect: the key goes in the header, the route sets the pin cookie, and the page follows the address.
  const connect = (key: string) => {
    setBusy(true);
    setRefused(null);
    void request('/api/admin/linkedin/connect', { headers: { 'X-Admin-Key': key } })
      .then(async (r) => {
        const body = (await r.json().catch(() => ({}))) as {
          authorize_url?: string;
          detail?: string;
        };
        if (r.ok && body.authorize_url) {
          window.location.assign(body.authorize_url);
          return;
        }
        setRefused(body.detail ?? `LinkedIn could not be connected now (${r.status}).`);
      })
      .catch(() => setRefused('The server could not be reached.'))
      .finally(() => setBusy(false));
  };

  return (
    <article
      className={`${styles.wide} op-glass`}
      data-testid="linkedin-card"
      data-mock="linkedin-card"
    >
      <h2 className={styles.cardTitle}>LinkedIn posting</h2>
      <About>
        Posts go to LinkedIn through LinkedIn&apos;s own API. LinkedIn asks for a fresh yes every 60
        days and gives an app like this one no way around that. This card counts the days and holds
        the one link that renews it. If the yes lapses, posts go out by the browser until it is
        renewed, so nothing stops.
      </About>
      {status === null ? (
        <CardState state="loading" />
      ) : status === 'failed' ? (
        failed('the LinkedIn posting status')
      ) : (
        <Body status={status} adminKey={adminKey} busy={busy} refused={refused} connect={connect} />
      )}
    </article>
  );
}

function Body({
  status,
  adminKey,
  busy,
  refused,
  connect,
}: {
  status: LinkedInStatus;
  adminKey: string | null;
  busy: boolean;
  refused: string | null;
  connect: (key: string) => void;
}) {
  const strip = returnStrip(linkedInReturn(), status);
  const calendar = (
    <a className={styles.back} href={status.ics_url} data-mock="linkedin-ics" style={linkLook}>
      Add a reminder to my calendar
    </a>
  );
  const reconnect = (
    <a
      className={styles.back}
      href={status.reconnect_url}
      data-mock="linkedin-reconnect"
      style={linkLook}
    >
      Reconnect
    </a>
  );
  const live = status.state === 'connected' || status.state === 'expiring';
  return (
    <>
      {strip && (
        <>
          <p className={styles.statusRow} role="status" data-mock="linkedin-return">
            <span className={tonePill(strip.tone)} data-mock="linkedin-return-pill">
              {strip.word}
            </span>
            <span data-mock="linkedin-return-line">{strip.line}</span>
          </p>
          {strip.calendar && (
            <p className={styles.filterRow} data-mock="linkedin-return-actions">
              {calendar}
            </p>
          )}
        </>
      )}
      <p className={styles.statusRow} data-mock="linkedin-state">
        <span className={tonePill(status.tone)} data-mock="linkedin-pill">
          {TONE_WORDS[status.tone]}
        </span>
        <span data-mock="linkedin-line">{status.line}</span>
      </p>
      <DataTable
        label="LinkedIn posting, reading by reading"
        mock="linkedin-facts"
        rows={status.facts}
        rowKey={(row) => row.reading}
        columns={columns}
      />
      {adminKey === null ? (
        <p className={styles.muted} data-mock="linkedin-locked">
          Connecting and reconnecting are the operator&apos;s, behind the operator&apos;s key, which
          the Operator card takes.
        </p>
      ) : (
        <>
          {status.state !== 'not_set_up' && (
            <p className={styles.filterRow} data-mock="linkedin-actions">
              {status.state === 'not_connected' ? (
                <button
                  type="button"
                  className={styles.back}
                  data-mock="linkedin-connect"
                  disabled={busy}
                  onClick={() => connect(adminKey)}
                >
                  Connect LinkedIn
                </button>
              ) : (
                <>
                  {reconnect}
                  {live && calendar}
                </>
              )}
            </p>
          )}
          {refused && (
            <p className={styles.muted} role="alert" data-testid="linkedin-refused">
              {refused}
            </p>
          )}
          <p className={styles.muted} data-mock="linkedin-note">
            {status.operator_note}
          </p>
        </>
      )}
    </>
  );
}
