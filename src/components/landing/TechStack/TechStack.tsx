/**
 * The Tech stack panel: one table of what TheYard runs on, where it runs, its AWS twin, the version as
 * built and the file that proves it, drawn only from the generated table in src/lib/techStack.ts.
 * A dark band with the gold bar and four headline chips, then Layer, What we use, Where it runs, On AWS,
 * Version and Proof where the panel has room; narrower, each layer is a bar over its rows; on a phone each
 * row stacks under its layer. The stack page draws it whole, under the shared section head with its number (ADR: One
 * layout on every page); the home page draws its summary, the band and
 * its chips with a link to the stack page, and no element of the table (ADR: The stack has a page of its own).
 * The On AWS column is a mapping, never a claim that AWS was run: the band says "Mapped, not yet run on AWS"
 * and on a phone every AWS cell carries its own "On AWS, mapped" label.
 */
import { MENUS } from '../../../library/sections';
import { SectionHead } from '../../shared/SectionHead';
import { STACK, rowSpan } from '../../../lib/techStack';
import summary from './TechStackSummary.module.css';
import styles from './TechStack.module.css';
import aws from './TechStackAws.module.css';

/** The band: what the panel says above its table, and the one line the summary closes on. */
function Band({ more = false }: { more?: boolean }) {
  const link = MENUS.stack.links?.[0];
  return (
    <div className={styles.band}>
      <p className={styles.eyebrow}>Read from the build, never typed by hand</p>
      <h3 className={styles.title}>What TheYard runs on</h3>
      <p className={styles.lede} data-mock="stack-lede">
        What we use, where it runs, its AWS twin, the version as built, and the file that proves it.
      </p>
      <p className={aws.awsNote} data-mock="stack-aws-note">
        Cloud patterns, not one vendor: every Azure piece in this stack has a named AWS twin.
        Mapped, not yet run on AWS.
      </p>
      <ul className={styles.chips} aria-label="The headline facts">
        {STACK.chips.map((chip) => (
          <li key={chip.figure} className={styles.chip}>
            <strong>{chip.figure}</strong>
            <span>{chip.words}</span>
          </li>
        ))}
      </ul>
      {more && link && (
        <a className={summary.more} href={link.href} data-testid="landing-stack-link">
          {link.label} <span aria-hidden="true">→</span>
        </a>
      )}
    </div>
  );
}

/** The home page's summary: the band and its chips, then the way to the whole table on its own page. */
export function TechStackSummary() {
  return (
    <div className={`${summary.summary} op-glass op-tile`} data-testid="landing-stack-summary">
      <Band more />
    </div>
  );
}

export function TechStack({ number }: { number: string }) {
  return (
    <section className={styles.stack} aria-labelledby="landing-stack" data-testid="landing-stack">
      <SectionHead id="landing-stack" title="Tech stack" number={number} />
      <div className="op-glass op-tile">
        <Band />
        <table className={styles.table} data-testid="landing-stack-table">
          <thead>
            <tr>
              <th scope="col" className={styles.layerHead}>
                Layer
              </th>
              <th scope="col">What we use</th>
              <th scope="col">Where it runs</th>
              <th scope="col" data-mock="stack-aws-head">
                On AWS
              </th>
              <th scope="col">Version</th>
              <th scope="col">Proof</th>
            </tr>
          </thead>
          {STACK.layers.map((layer) => (
            <tbody
              key={layer.key}
              className={styles[layer.tone]}
              data-testid={`stack-${layer.key}`}
            >
              {/* The layer as a bar over its rows, where the panel is too narrow for its own column. */}
              <tr className={styles.layerBar}>
                <th scope="rowgroup" colSpan={6}>
                  {layer.label}
                  {layer.sub !== '' && <small>{layer.sub}</small>}
                </th>
              </tr>
              {layer.rows.map((row, index) => (
                <tr key={row.tech} className={index % 2 === 1 ? styles.alt : undefined}>
                  {index === 0 && (
                    <th scope="rowgroup" rowSpan={rowSpan(layer)} className={styles.layer}>
                      {layer.label}
                      {layer.sub !== '' && <small>{layer.sub}</small>}
                    </th>
                  )}
                  <td className={styles.tech}>
                    {row.tech}
                    {row.note !== null && <em> ({row.note})</em>}
                  </td>
                  <td className={styles.where}>{row.where}</td>
                  <td
                    className={aws.aws}
                    data-mock="stack-aws"
                    data-twin={row.aws.pill ? 'aws' : 'same'}
                  >
                    <span className={aws.awsLabel} data-mock="stack-aws-label">
                      On AWS, mapped
                    </span>
                    {row.aws.pill && (
                      <span className={aws.awsPill} data-mock="stack-aws-pill">
                        AWS
                      </span>
                    )}
                    <span className={aws.awsTwin} data-mock="stack-aws-twin">
                      {row.aws.text}
                    </span>
                  </td>
                  <td>
                    <span className={styles[row.style]} data-testid="stack-version">
                      {row.version}
                    </span>
                  </td>
                  <td className={`${styles.proof} ${styles.mono}`}>
                    <a href={row.proof.href} target="_blank" rel="noreferrer">
                      {row.proof.label}
                    </a>
                  </td>
                </tr>
              ))}
            </tbody>
          ))}
        </table>
        <p className={styles.foot}>
          <span className={styles.dot} aria-hidden="true" />
          <span className={aws.footText}>
            <b>Generated, not typed.</b> A build step reads the project files, package.json, the
            Dockerfiles, the Bicep and the workflows; a test fails CI when this table drifts from
            the repository.
            <span className={aws.awsFoot} data-mock="stack-aws-foot">
              {' '}
              The On AWS column is the one column written by hand: a mapping kept beside each row in
              stackLayers.json, and a test fails CI when a row has none.
            </span>
          </span>
        </p>
      </div>
    </section>
  );
}
