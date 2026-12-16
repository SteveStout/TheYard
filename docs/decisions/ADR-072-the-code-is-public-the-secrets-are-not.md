# ADR: The code is public and the secrets are not

Status: accepted, 2026-09-13, shipped as 1.0.0.117. Steve's ruling, on the
day the visitor table went behind a key: "There should be no secret keys in
the code, it should all be managed in other ways", so that "anyone who has
the code doesn't have full access to the data", and then, on the key itself:
"do that as long as I can see the table from the deployed website."

## In plain words

The code is on GitHub for anyone to read, so it holds no passwords and no keys. Each secret is a name in the code, and its value lives in GitHub's secret store and in the site's Azure settings, where only the deploy and the running site can read it. Settings that change from one machine to the next work the same way: the code reads them from configuration, and each server fills in its own.

What that is worth: a developer can clone, build and run the whole project without being trusted with anything, and an organization can publish its code or hand it to a contractor without a key leaving with it. Changing a key means changing the secret and rolling the same build, never editing the code.

## Context

This repository is public and always has been. Anybody can read every line
and run it, and the site's own docs sidebar serves the
source of every decision back to the visitor. That is the point of a
portfolio, and it sets the one security question the project has to get
right: **what does a person who holds the whole repository not hold?** The
answer has to be "nothing that opens the live data", and it has to stay true
under a full clone, a fork, a search of the git history and a read of every
workflow log.

Until 1.0.0.114 the project had exactly one secret, the session signing key,
and one convention for it, written when it arrived (ADR: Three readers with
no memory of the project): a repository secret, filled into the container
manifest at roll time, never a value in a file. The Admin tab's visitor rows
(ADR: Site activity, and the line an address does not cross) added a second,
the operator's key that opens the per-visitor table, and with two of them the
convention deserved a record of its own, written as the security decision it
is rather than a paragraph inside a feature.

## Decision

**No secret is a value in this repository.** Not in code, not in
configuration, not in a manifest, not in a test, not in the history. A secret
is a name here and a value somewhere the code cannot read.

There are two secrets, and they travel one way. `YARD_AUTH_SIGNING_KEY` and
`ADMIN_KEY` are repository secrets on GitHub. The deploy workflow receives
each as an environment variable of one step, substitutes it into a copy of
the container manifest under `$RUNNER_TEMP` in python (never sed, because a
secret may carry a shell's syntax), and hands the copy to `az container
create`. The manifest in the repository carries the placeholders
`__YARD_AUTH_SIGNING_KEY__` and `__ADMIN_KEY__` as `secureValue` entries,
which Azure keeps out of `az container show` and out of the portal. GitHub
masks each secret in the workflow log, and the step's own echo never prints
them. The running process reads `Auth:SigningKey` and `Admin:Key` from
configuration, and the code knows only the names.

**Everything else authenticates as the machine, with no secret at all.** The
workflow signs in to Azure with OpenID Connect (`azure/login` with a client
id, a tenant id and a subscription id, all three repository variables and
none of them secret): GitHub proves to Entra ID that this workflow on this
branch is running, and Entra ID issues a token for the job. The container
reaches Azure SQL Database as its own managed identity: the connection string
is composed in the workflow from the server name, the database name and the
identity's client id, with `Authentication=Active Directory Managed
Identity` and no password, because there is none. The container reaches
Azure Cosmos DB the same way, `Cosmos__Credential: managed-identity`, so the
account's keys are never read, never copied and never in a place a leak
could start. Application Insights' connection string is read from Azure at
roll time and masked; it is an address rather than a credential, and it is not in
the repository either.

**A missing secret degrades, never crashes, and never opens anything.** The
substitution checks its own work: a placeholder left behind is detected in
the workflow, logged as a warning, and the container starts with the setting
reading as "no value". No signing key means the process invents one at
startup and sessions end on the next roll. No admin key means the endpoint
the key guards answers 404 to everybody, including the operator. A lost
secret makes the site smaller. It never makes it open.

**The keys in the tests are fixtures, and they unlock nothing.** `the-test-key`
in the xUnit suite and `e2e-admin-key` in the Playwright configuration are
plain strings in the repository on purpose. Each is handed to a throwaway host
the test itself starts, compared in constant time against the same string,
and discarded with the host. They are on the public side of the line because
they open nothing on the other side.

**What the repository holder does get.** The aggregate activity graph, the
metrics card, the proof card and the health page, because those are public
by design (ADR: Observability). The ability to run the whole system against
their own stores, which is the point. What they do not get is a session
signed as anybody else, a row from the live visitor table, or a byte from
either live database, because none of the values that would allow it exist
anywhere they can reach.

**Rotation is a two-minute operation with no code change.** Set the secret
to a new value on GitHub, roll. The signing key's rotation ends every
session, by design; the admin key's rotation changes the operator's URL and
nothing else.

## Alternatives

**Azure Key Vault, read by the container at startup.** The right answer at
the next size up, and not this one. Two secrets, both consumed by one
deploy step, do not earn a vault, a role assignment, a network rule and a
second thing to be unreadable at three in the morning. The GitHub secret
store is already the thing a roll trusts. If a third party ever needs a
secret this pipeline does not hand it, a vault is where it goes, and this
record gets an addendum.

**The admin key in the code, "obfuscated".** Rejected outright. A value in a
public repository is public whatever shape it is written in, and the history
keeps it after it is removed. His ruling is the whole reason this record
exists.

**A signed-in operator instead of a key.** The Admin tab could ask for the
owner's account and check a role. Rejected for now because an account here is a
bidder (ADR: Accounts and per-user bids) and carries no role to anchor a
check to; a key in a URL he keeps is the smaller surface. Reversible
in one record if the account model ever grows a role.

**A secret scanner in the gate.** Considered, and held back because it would
be a test asserting an absence it cannot define: the two fixture strings are
meant to be there, and a scanner that allows them by name is a list, and a list
proves nothing. What holds the line instead is the shape: no setting in the repository
carries a value that opens anything, and this record is the place a reviewer
checks that against.

## Consequences

- Two repository secrets, `YARD_AUTH_SIGNING_KEY` and `ADMIN_KEY`, are the
  whole secret inventory. Anything added to that list gets an addendum here
  before it ships. The email sender added the same evening added nothing to
  it: Azure Communication Services is reached as the containers' identity,
  and its endpoint and sender address are plain values in the manifests.
- The workflow's identity, the SQL identity and the Cosmos DB identity are all
  federated or managed; there is no password or account key to rotate, leak or
  find in a log.
- A fork runs, on the forker's own stores, with no secret copied from anyone.
- The operator's admin URL carries the key as a query parameter, so it is his
  to keep out of screenshots and bookmarks he shares. The page reads it once
  at load and drops it from the address bar on the first render.

## Where it sits

The only ring involved is the host Api, where the Composition steps read Admin:Key and Auth:SigningKey by name and hand them to AdminKey and TokenIssuer; the rest is the deploy workflow and the container manifests. No SOLID principle is at stake, because this rule governs where secret values live and says nothing about how classes depend on each other. A lost secret shrinks the site, and rotating the signing key signs every visitor out. A third consumer of secrets outside this one deploy step would justify Azure Key Vault and a role for the site's identity.

## Files

- [`.github/workflows/deploy.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/deploy.yml) and [`deploy-cosmos.yml`](https://github.com/SteveStout/TheYard/blob/22b3015/.github/workflows/deploy-cosmos.yml): the OIDC sign-in, the substitution, and the checks that a placeholder never ships unnoticed.
- [`infra/aci-theyard.yaml`](https://github.com/SteveStout/TheYard/blob/22b3015/infra/aci-theyard.yaml) and [`aci-theyard-cosmos.yaml`](https://github.com/SteveStout/TheYard/blob/22b3015/infra/aci-theyard-cosmos.yaml): the placeholders as `secureValue`, the identity settings as plain values, and the comment beside each saying which is which.
- [`api/TheYard.Api/Shared/Auth/AdminKey.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Auth/AdminKey.cs): the admin key compared in constant time, and 404 when there is none.
- [`api/TheYard.Api/Features/Accounts/Module.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Accounts/Module.cs) and [`api/TheYard.Api/Shared/Wiring/ActivityRegistration.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Wiring/ActivityRegistration.cs): the two settings read by name, `Auth:SigningKey` and `Admin:Key`.
- [`playwright.config.ts`](https://github.com/SteveStout/TheYard/blob/main/playwright.config.ts) and [`api/TheYard.Tests/ActivityTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/ActivityTests.cs): the two fixture keys, and why they are allowed to be in the open.

```live path=.github/workflows/deploy.yml region=secrets
```

## Addendum, 2026-12-16 (1.0.5.348): the vault

**What changed.** The vault this record named as the next size up arrived: one Azure Key Vault, `kv-theyard-ss` (infra/keyvault.bicep), in RG-THEYARD-SS, centralus, standard tier, Azure RBAC for data access and no access policies, soft delete kept 90 days, public network access on because neither app has a virtual network. Every app secret of the site and of the job hunt's Function is a secret there, and each app setting that carried one holds a reference instead, `@Microsoft.KeyVault(VaultName=kv-theyard-ss;SecretName=<name>)`, which App Service resolves as the app's own user-assigned identity (`keyVaultReferenceIdentity` on each app). Each identity holds Key Vault Secrets User on the vault and nothing wider.

**Why now.** The record's own trigger was a secret living outside the one deploy step, and that had been true several times over: the Function's Gmail client and refresh token, its dispatch token and its Hunter key were set by hand on the app, outside every template, so a redeploy of infra/jobhunt.bicep dropped them; its storage settings carried the account key three times; the Google search finder was about to add a SerpApi key. The owner asked for the vault before that key, and for the whole codebase rather than that one key.

**The secrets and where each went.**

- **The site:** `Auth__SigningKey`, `Admin__Key` and `Netlify__Token` are references to auth-signing-key, admin-key and netlify-token; `LinkedIn__ClientId` and `LinkedIn__ClientSecret` are references to linkedin-client-id and linkedin-client-secret, which do not exist until the LinkedIn hookup.
- **The Function's hand-set secrets:** the Gmail client id, secret and refresh token, the dispatch token and the Hunter key are references to gmail-client-id, gmail-client-secret, gmail-refresh-token, nightly-github-token and hunter-key, and are in the template now, so a redeploy keeps them.
- **The share:** `JOBHUNT_SHARE_CONNECTION` is a reference to jobhunt-storage-connection, which infra/keyvault-jobhunt.bicep writes from the account key at deploy time, because the SDK reaches Azure Files here by connection string.
- **The finder's key:** `SERPAPI_KEY` is a reference to serpapi-key, absent until the key is bought, so it reads as unset.
- **The host's storage:** `AzureWebJobsStorage` is gone. In its place are the account name, `managedidentity` as the credential and the identity's client id: the identity-based host connection Microsoft Learn documents ("App settings reference for Azure Functions"; "Create a function app that connects to Azure services using identities"). The identity holds the two roles those pages name on the account, Storage Blob Data Owner and Storage Table Data Contributor.
- **The deployment container:** `DEPLOYMENT_STORAGE_CONNECTION_STRING` is gone; the Flex Consumption deployment storage is reached as the user-assigned identity ("Create and manage function apps in a Flex Consumption plan"), under the same Blob Data Owner role.

Application Insights' connection string and the two database connection strings stay as they are: the first is an ingestion address, the other two name an identity and hold no password.

**An unresolved reference reads as unset.** App Service hands a setting whose reference it cannot resolve to the process as the reference's own text, and that text is in this public repository. Read as a value it would be an operator key anybody holds and a signing key anybody can sign with, the one outcome this record exists to prevent. So both hosts clear such a value before anything reads it: the site's `VaultReferences` lays an empty value over it in configuration, and the Function's clears the variable. A vault that cannot be read makes the site smaller, the same rule as a missing secret, and never opens it.

**What stays in GitHub.** The roll writes references, never values, and the roll step is handed no repository secret. YARD_AUTH_SIGNING_KEY is deleted from the repository once the site has run on the references through a full roll. ADMIN_KEY stays: blog-post.yml presents it as a client of the site, so it is the pipeline's credential as well as the site's. NETLIFY_TOKEN stays for the edge step. The nightly workflow's own run secrets (the Gmail client for its runs, the storage key, THEYARD_ADMIN_KEY) are credentials of the GitHub runs, not app settings, and stay. deploy.yml keeps the retired names declared and optional so the gate's call that still passes them stays valid.

**Rotation** is now a new secret version in the vault and a restart of the app, never a roll; a rotation that changes a value GitHub also holds (the admin key, the Netlify token) changes both. Purge protection is off: turning it on cannot be undone, so it is a later choice of its own.

**What holds it.** `VaultSecretsTests` reads every template and workflow: no app setting value is built from an account key or a secure parameter, no step that writes app settings is handed a repository secret, every secret on the list is a reference to its named secret, the vault is RBAC with soft delete and no purge protection, and each app names its identity for references. `VaultReferencesTests` and the Function's `VaultReferenceTests` hold the unset rule in each host.
