# ADR: The Foreman gets a model

Status: accepted, 2026-12-01, at 1.0.5.223. Built in four rungs, one version each; this record grows a section a rung.

## Reading list

Read on 1 December 2026.

1. [ADR: The Foreman, a place to start](https://theyard.stevenstout.biz/?doc=adr-the-foreman-a-place-to-start): rung 0, the page this rung writes the cause on, and its decision 3, no cause with confidence under three agreeing sources, which this record keeps.
2. [ADR: Outcomes and reasons: the model proposes rows, code admits them](https://theyard.stevenstout.biz/?doc=adr-outcomes-and-reasons-the-model-proposes-rows-code-admits-them): decision 5, a line is admitted only when its quote is found in what it names and code sets the confidence. Its code lives in the job hunt's Function, a different process, so this record follows its shape and shares no file with it.
3. [ADR: Automated tests never touch a real database or permanent storage](https://theyard.stevenstout.biz/?doc=adr-automated-tests-never-touch-a-real-database-or-permanent-storage): why no test here calls the model, Azure or a price list.
4. Microsoft Agent Framework at tag dotnet-1.28.0 (github.com/microsoft/agent-framework): the samples Agent_With_AzureFoundryModel (an OpenAI client over a Foundry endpoint with a bearer token, then AsAIAgent) and Agent_Step05_Observability (AsBuilder().UseOpenTelemetry(sourceName) and AddSource on the tracer). Their own warning against DefaultAzureCredential in production is why the site's identity is named.
5. NuGet, read 1 December 2026: Microsoft.Agents.AI 1.28.0 and Microsoft.Agents.AI.OpenAI 1.28.0, both published 6 November 2026, bringing OpenAI 2.14.0 and Microsoft.Extensions.AI 10.11.0. Microsoft.Agents.AI.Foundry's newest stable is 1.5.0 of 8 May 2026; every release since is a preview.
6. The Azure Retail Prices API, read 30 November 2026 for the product "Azure OpenAI GPT5" in westus3: input $0.25, cached input $0.025 and output $2.00 a million tokens on Global Standard.

## In plain words

Every night at 02:00 Central the Foreman already reads every card on the Admin tab and computes a page: what happened, what moved, where to start. It never named a cause it could not prove, so most nights it said "No cause with confidence." This record gives it a model. An AI agent, built on Microsoft Agent Framework and running inside this site's own API, reads the same cards with four read-only tools and writes the likely cause a sentence at a time. Code then checks every sentence against the reading it cites and drops the ones that fail before anybody sees the page. It still suggests and never acts. The three things an interviewer asks about an agent, where it is hosted, how it is evaluated and how it is watched, are each a thing on the card that can be clicked.

## Context

The Foreman was rung 0 from 1.0.4.82: no model, a page computed from the readings. Hosting, evaluating and monitoring an agent is now asked for in most roles, and a page that says it can do it is worth less than one that shows it running. Three standing rulings bound the design: the Foreman suggests and nothing acts; the in-app adapter is Microsoft Agent Framework and never Semantic Kernel; one SQL database with one schema per area.

## Decision, rung 1: the model, the tools and the check

1. **The model is a Foundry deployment, declared in Bicep.** infra/foundry.bicep: one Microsoft.CognitiveServices account of kind AIServices, S0, in westus3, named foundry-theyard-ss; one deployment, foreman-mini, of gpt-5-mini 2025-08-07 on Global Standard at 50 thousand tokens a minute, with NoAutoUpgrade so a new model is a change to that file; local sign-in off, so no key exists. Exactly two role assignments at the account, both Cognitive Services OpenAI User: the site's identity id-theyard-ss for the night and the deploy identity gha-theyard-deploy for the eval. A $5 monthly budget on the resource alone emails at 80 and 100 per cent. It is deployed by hand by an owner, incremental mode, after a what-if, because the deploy identity can create neither the account nor a role assignment and is not given either power. ForemanBicepTests holds the two roles, the one role id, local sign-in off and the pinned model, reading the file and never Azure.
2. **The agent runs in the site's own process; the model is the deployment.** The port is IReasoner in Application. Its adapter, AgentReasoner in Infrastructure, is the framework's own sample shape: an OpenAI chat client over the deployment's /openai/v1/ endpoint with a bearer token from the managed identity (scope https://ai.azure.com/.default, the one the smoke proved), then AsAIAgent, then AsBuilder().UseOpenTelemetry(sourceName). The stable OpenAI adapter and not the Foundry package, because the Foundry package's stable line stopped at 1.5.0 in May and a production site does not run a preview; the OpenAI one speaks to the same deployment through the same role. The token-policy constructor is marked for evaluation in OpenAI 2.14.0 and is suppressed by name at the one call, as the sample calls it.
3. **Four read-only tools.** ReadCard(key), ReadFailures(window), ReadRecord(number) and ReadSource(path, region), each an AIFunction over one run's ForemanToolbox, which checks the argument, reads through the IForemanSources port, caps the answer at 6,000 characters and logs the call. The ninth call is refused with a sentence the model can read. No tool writes, and none hands out a key, a connection string or a visitor's row. ReadSource reads through the live samples' own reader, so the roots it may read are the one list the docs already keep, not a copy.
4. **The model proposes, code admits.** The model answers JSON: at most five sentences, each with citations of kind card, row, record or file, an id and a quote. ForemanCheck keeps a sentence only when a citation resolves (the card is in the night's readings, the row came back from a tool this run, the record or the file was read), each quote is found in what it names after spaces collapse, every number in it is in a source it cites or in the night's readings, and it holds no address, no "@", no markup and nothing out of the page's voice. A sentence that repeats four words in a row from a failure row is dropped too: a route or an exception message can be written by any visitor, so a sentence that copies one is the instruction in it speaking. Confidence is code's: high needs three or more distinct sources of two or more kinds, nothing dropped and the model's own high; medium needs three sources; under three it is low, and the box's first line stays rung 0's computed "No cause with confidence." with the kept sentences under it as leads. That is ADR-121's decision 3 kept.
5. **What the check cannot catch** is a wrong inference between two true readings: two quotes that are each where they say, joined by a "so" that does not hold. That is what grades and the golden set are for, rung 3 and rung 4.
6. **The store is schema foreman** in the one SQL database: Run (the night's date as the key, which is also the lease), Finding, Grade and Price; instants as milliseconds; a run's cost computed from its tokens and its prices when read and never kept rounded. SQL only, like the blog and the cost history; SQLite in development and the browser suite through its migration. Not Cosmos DB, where a new container is a new monthly charge (ADR-121).
7. **The smoke.** `foreman-smoke` in TheYard.Experiment is one model call that must answer one word. .github/workflows/foreman-eval.yml runs it on a push to eval/** and by hand, signed in through the gate environment as the deploy identity. It ran green before anything depended on the deployment, which proved the sign-in, the role, the endpoint and the model name.

## Decision, rung 2: the night runs and the card draws it

1. **One night, one row.** ForemanNightly, a hosted service in the process whose default store is SQL and that runs on App Service, wakes each minute on the injected clock. The night's key is the Central date of the newest 02:00 that has passed. The insert of that night's row in foreman.Run starts the run, so a second process or a second tick fails the insert and does nothing; a row left running more than ten minutes (a roll cut it off) or failed is taken again by one conditional update as the next attempt, three a night at most. A process that starts at any hour runs the newest night it finds missing ten minutes after it starts, so a roll at 02:00 loses nothing.
2. **What a night does.** Code computes rung 0's page, reads the price of the three meters, adds the month's cost from the kept nights and at $4.00 skips the model and says so, asks the agent with its four tools, reads any record it cited and did not open, admits what holds and keeps the page, every sentence (kept or dropped) and the tokens. The agent runs every night, the quiet ones too: on a quiet night it is asked for the count of cards that read fine and the one closest to its amber line. Nothing the night does writes outside schema foreman.
3. **The page is the night's page.** GET /api/admin/foreman and its markdown answer from the newest kept night, with each kept sentence carrying its finding's id and last night's trace read from the workspace by the run's trace id; with no kept night, or a store that does not answer, they compute rung 0's page as before. The wire gains night, agent, trace, proof and graded, each null until its rung.
4. **Monitored.** The agent's OpenTelemetry source, TheYard.Foreman, is added to the tracer, and the sampler that keeps one successful dependency call in three keeps every span of it. Names, times, token counts and each tool's argument are logged; prompts and answers are not. The trace table on the card is read back from the workspace, so it proves the telemetry arrived; until the workspace has ingested it, it says so in one sentence.
5. **The price** is read from the Azure Retail Prices API by the three meters' exact names (a filter on part of the name returns the priority tier, 1.8 times the price), once a night with three spaced tries, and the last good read is kept in foreman.Price; the page says so when it is older than a day.
6. **The operator's run.** POST /api/admin/foreman/run, behind the operator's key, runs tonight's night again inside its three attempts.
7. **Three modes.** Foreman:Mode is live in the site's settings and takes effect only on App Service with SQL as the default store; off everywhere else, where the night calls no model and no price list; recorded for the browser suite's servers and a local check, which replay one golden night (tests/foreman/golden/night-recorded.json) with no network and run it at once. Recorded on App Service throws at start.

## The caps and the stop

One run: at most 6 model turns, 8 tool calls, 120 seconds and 4,000 output tokens a turn, reasoning effort low. Prompts and answers are never logged; names, times and token counts are. Expected cost: about 2 cents a night. The $5 budget alert on the resource is the outer limit.

## What was left out

The draft pull request a model writes, a 30 minute investigation with a wider toolset, and the Foundry portal's own evaluations: each is a larger step than a page that is checked line by line, and none is needed to show an agent hosted, evaluated and monitored.

## What holds it

`ForemanCheckTests` (each rule of the check, the confidence, the answer's shape, a planted instruction), `ForemanToolboxTests` (each tool's refusal, the cap, the ninth call, the recorded replay, the four functions), `AgentReasonerTests` (the adapter over a hand-written transport: a tool call answered, turns and tokens added, a bearer token and never a key, low effort, a JSON answer and the cap), `ForemanBicepTests` (the declaration), `SchemaConformanceTests` (schema foreman held to the SQL project), `ForemanNightTests` (the lease, the retake inside three attempts, the $4.00 stop, a failed run, a night with no sentence held, the night's clock), `EfForemanStoreTests` (the lease and the retake on a SQLite file thrown away with the test) and `ForemanReadersTests` (the three meters, the spans as steps, the modes, the recorded night, the sampler).

## Consequences

- One new resource and one new monthly line on the bill, under a dollar a month at a night a day.
- The site's identity can call one deployment and nothing else on the resource; the deploy identity the same, for the eval.
- A new model version is a change to infra/foundry.bicep and a fresh eval, never an upgrade that happens by itself.

## Where it sits

The ports, the toolbox and the check are Application code in the Admin slice's Foreman folder, with no clock read and no I/O of their own, so each is tested on hand-written readings; the agent and its four functions are Infrastructure, the one ring that names the framework and the OpenAI client; the tables are the foreman schema in the SQL project with their EF model beside the blog's. It serves single responsibility (the model proposes, the check admits, the store keeps) and dependency inversion: Application names IReasoner and IForemanSources and never the framework, so the recorded reasoner and a test's transport stand in for the model without a branch in the code that uses it.

## Files

- [`infra/foundry.bicep`](https://github.com/SteveStout/TheYard/blob/main/infra/foundry.bicep) - the resource, the deployment, the two roles and the budget
- [`api/TheYard.Application/Features/Admin/Foreman/ForemanCheck.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Admin/Foreman/ForemanCheck.cs) - the model proposes, code admits
- [`api/TheYard.Application/Features/Admin/Foreman/ForemanToolbox.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Admin/Foreman/ForemanToolbox.cs) - the four tools' checks, caps and log
- [`api/TheYard.Application/Features/Admin/Foreman/ForemanInstructions.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Admin/Foreman/ForemanInstructions.cs) - what the agent is told
- [`api/TheYard.Infrastructure/Features/Admin/Foreman/AgentReasoner.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Infrastructure/Features/Admin/Foreman/AgentReasoner.cs) - the agent over the deployment
- [`api/TheYard.Infrastructure/Shared/Stores/ForemanModel.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Infrastructure/Shared/Stores/ForemanModel.cs) - schema foreman's model
- [`.github/workflows/foreman-eval.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/foreman-eval.yml) - the smoke, and the eval it grows into
- [`api/TheYard.Application/Features/Admin/Foreman/RunForemanNightHandler.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Admin/Foreman/RunForemanNightHandler.cs) - one night
- [`api/TheYard.Api/Features/Admin/Foreman/ForemanNightly.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Foreman/ForemanNightly.cs) - the clock and the lease
- [`src/components/admin/ForemanCard/ForemanCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/admin/ForemanCard/ForemanCard.tsx) - the card
