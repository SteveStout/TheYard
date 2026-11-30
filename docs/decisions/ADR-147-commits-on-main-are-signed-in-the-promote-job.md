# ADR: Commits on main are signed in the promote job

Status: accepted, 2026-11-29, at 1.0.5.202. The promote job signs the commit it lands on main with Steve's key from this version on, whenever the repository secret `COMMIT_SIGNING_KEY` exists; nothing on the site says so until GitHub shows those commits as Verified.

## In plain words

A commit on GitHub can carry a signature that ties it to one person's key. GitHub then marks it Verified, and that mark is one of the plainest proofs a stranger can check that the work on this site is the work of one account. The site's Verified section has a Code row ready to point at it. That row stays off until the mark is really there.

## Context

- No lane's machine makes the commit that lands on main. The cop (`scripts/cop.sh`) and the fill (`scripts/fill_version.sh`) amend and rebase a lane's commit on a GitHub runner, and `scripts/promote.sh` amends it once more, folding in the results, before it fast-forwards main. A signature made on a lane's machine is thrown away by the first amend.
- The 1,000-odd commits before this version are unsigned and stay unsigned. The Code row therefore says "Every new commit", never "every commit".
- GitHub shows an SSH-signed commit as Verified only once the key is on the committer's account as a signing key. Adding it changes a security setting on Steve's account, so it is his to do.

## Decision

- **Signing lives in one place**, the promote job of `.github/workflows/gate.yml`: one step before Promote. When the secret exists, it writes the key to a file under the runner's temp folder with mode 600 and sets `gpg.format ssh`, `user.signingkey` and `commit.gpgsign true` for the checkout. promote.sh's amend then signs, with the committer it already sets (the author's name and email). promote.sh itself is unchanged.
- **The secret is a private key made for this job alone** (ed25519, no passphrase, its public half kept on the operator's share for Steve to add). It is set as a repository secret from the file, never printed, never written to the share and never committed. The workflow reads it in an `env:` line only. The step's `if` reads a flag that says whether it exists, never its value.
- **A key that will not sign never stops a landing.** The step signs a probe before it turns signing on. A key that fails leaves signing off and prints one warning, and the step continues on error, so the version lands unsigned. Signing is proof on top of the gate, never a gate itself.
- **The page claims nothing yet.** `data/verified.json`'s `commitsSigned` stays false until a commit on main is read as Verified on GitHub. A separate lane turns it on after that read.

## Consequences

- Every version promoted from here on is signed with the same key. Until Steve adds the public half to his account, GitHub reads those signatures as unverified (an unknown key), which is expected and not a failure.
- A hand promote (CLAUDE.md, Shipping) runs promote.sh on a person's machine and is signed only if that machine is set up the same way. The Code row's wording, "Every new commit", is to be read against main after the switch is turned on.
- `CommitSigningWorkflowTests` holds the step's place, its `if`, the secret's two `env:` lines and the absence of any print. It runs the step's own script against a throwaway key in a scratch repository: a good key signs the amend (`%G?` reads G), and a bad one warns and lands unsigned.

## Where it sits

Outside the onion: it is the delivery pipeline, the promote job of the gate workflow, and touches no ring of the application. It serves single responsibility, one step owning signing and promote.sh untouched, and costs one repository secret and a second of the promote job's time.

## Files

- [`.github/workflows/gate.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/gate.yml) - the signing step in the promote job
- [`scripts/promote.sh`](https://github.com/SteveStout/TheYard/blob/main/scripts/promote.sh) - the amend that is signed
- [`api/TheYard.Tests/CommitSigningWorkflowTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/CommitSigningWorkflowTests.cs) - the step's tests and the throwaway-key proof
- [`data/verified.json`](https://github.com/SteveStout/TheYard/blob/main/data/verified.json) - the Code row's switch, still off
