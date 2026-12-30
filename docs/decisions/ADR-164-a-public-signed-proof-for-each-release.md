# ADR: A public signed proof for each release

Status: accepted, 2026-12-30, at 1.0.5.440. Approved on 30 December 2026 with the factory's gate pages, which draw the proof as the third line of each release's "Check it yourself".

## Reading list

Read on 30 December 2026.

1. [ADR: The software factory is a page of its own](https://theyard.stevenstout.biz/?doc=adr-the-software-factory-is-a-page-of-its-own): the page whose releases will show the proof.
2. [ADR: One traffic cop for main](https://theyard.stevenstout.biz/?doc=adr-one-traffic-cop-for-main): how a ready branch becomes a release, and why its gate run carries the branch's name.
3. [ADR: A lane is private until it is marked public](https://theyard.stevenstout.biz/?doc=adr-a-lane-is-private-until-it-is-marked-public): why no branch name may go into a log that is kept for good.
4. [ADR: The five-minute gate](https://theyard.stevenstout.biz/?doc=adr-five-minute-gate): CI on main, which runs every suite again on the commit that shipped.

## In plain words

Each release already carries its test record, `data/test-results.json`, inside its own commit, and GitHub keeps the run's page for at most 90 days. Both are this pipeline's word about itself. From this version GitHub also signs the record, so somebody who trusts nothing here can check it with one command.

## Decision

1. **From the version that adds it, CI on main signs `data/test-results.json` for the commit it tested.** A last job in `.github/workflows/ci.yml`, `attest`, runs on a push to main only and needs every suite job in the file. It uses `actions/attest@v4` with the record as its subject. GitHub keeps the signature in a public log that nobody here can edit.
2. **What it proves:** GitHub signed that CI on main passed for this commit and that this is the record in it. The signing certificate names the repository, the workflow file, the ref `refs/heads/main` and the commit.
3. **What it does not prove:** it does not prove the tests are good tests. It says nothing about a release from before this version, about the gate's own run, or about what the site serves after the roll.
4. **It signs from CI on main, never from the gate.** A ready branch carries its own `gate.yml`, so a branch could sign with a workflow it changed, and the certificate would name `ready/<branch>` and the branch's commit, not the release, in a log that is never deleted. On main the ref is main, the commit is the release, and the run is named `CI <commit>` with no branch in it. A run started by hand or a pull request signs nothing.
5. **It is not a gate.** A failure to sign never turns a build red: the job and its step both carry `continue-on-error: true`, because a red CI on main holds the next promote (the line-stop).
6. **No old release is signed.** A record signed today would claim a run that did not sign it. A release from before this version says "Not made for this release. It cannot be added afterwards."
7. **The job's permissions are its own and the fewest the action asks for:** `contents: read`, `id-token: write` to mint the signing certificate, and `attestations: write` to store the attestation. The action's `artifact-metadata: write` is for a storage record, which it makes only for an image pushed to a registry from an organization's repository, so it is not asked for. Every other job keeps the workflow's read-only token.

With the release checked out, one command checks the proof:

```text
gh attestation verify data/test-results.json --repo SteveStout/TheYard --signer-workflow SteveStout/TheYard/.github/workflows/ci.yml --source-ref refs/heads/main
```

## Not chosen

- **Signing from the gate.** A lane's branch supplies the gate workflow, and its name would go into the public log for good.
- **Signed commits.** GitHub marks them Unverified today, so a reader who checked would find the opposite of the claim.
- **Signing old records.** The signature would be made by a run that never tested them.

## What it costs

Nothing on a public repository: no Azure resource, no new secret, and one short job after the suites.

## Where it sits

It touches no ring of the onion: it is one job in the CI workflow, after every suite, and no code, port or store changes. Single Responsibility at the pipeline's level: the gate decides what ships and CI on main signs what shipped. It would change if the repository went private (the action then signs with GitHub's private instance, which a stranger cannot read) or if the gate ever ran a workflow a branch cannot change.

## Files

- [`.github/workflows/ci.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/ci.yml): the `attest` job.
- [`api/TheYard.Tests/CiSignedProofTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/CiSignedProofTests.cs): what holds it: a push to main only, after every suite, with its own permissions, and never able to turn the run red.
- [`data/test-results.json`](https://github.com/SteveStout/TheYard/blob/main/data/test-results.json): the record it signs.
