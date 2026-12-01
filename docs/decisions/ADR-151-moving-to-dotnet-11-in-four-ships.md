# ADR: Moving to .NET 11 in four ships

Status: accepted, 2026-12-01, at 1.0.5.231. The first of the move's versions: the guards, still on .NET 10. Each later ship adds a section here.

## Reading list

Read on 1 December 2026.

1. [ADR: Staying on .NET 10, and on xUnit v2 for now](https://theyard.stevenstout.biz/?doc=adr-dotnet-10): the October record that said no and named three conditions; its addendum of this version dates them.
2. [ADR: Technology versions](https://theyard.stevenstout.biz/?doc=adr-technology-versions): the table every project file is held to, and the two pins with a measured reason.
3. [ADR: A second store on Cosmos DB, and what it costs](https://theyard.stevenstout.biz/?doc=adr-second-store): the addendum on the version bump, where Azure.Identity 1.21.0 left the live site on files, which is why that pin stays until a live read moves it.
4. [ADR: One traffic cop for main](https://theyard.stevenstout.biz/?doc=adr-one-traffic-cop-for-main): one commit, one version, and a rollback that is an image swap.
5. Microsoft's release metadata (builds.dotnet.microsoft.com, release-metadata/11.0/releases.json): 11.0.0 and SDK 11.0.100 released 10 November 2026, standard-term, supported to 14 November 2028, the same day .NET 10 ends.
6. NuGet, read 1 December 2026 (api.nuget.org, each package's index and .nuspec): EF Core and ASP.NET Core 11.0.0 published 10 November with one dependency group, net11.0; Microsoft.EntityFrameworkCore.SqlServer 11.0.0 asks Microsoft.Data.SqlClient 7.1.1; every Microsoft.Data.SqlClient.Extensions.Azure from 7.0.2 to 7.1.2 asks Azure.Identity 1.18.0; Azure.Functions.Sdk 1.1.0 published 14 November.
7. `az functionapp list-flexconsumption-runtimes -l westus3 --runtime dotnet-isolated`, read 1 December: 11.0 listed, end of support 14 November 2028.

## In plain words

The site moves from .NET 10 to .NET 11, Microsoft's newest release. Most of a move like this either fails to build, which is loud and cheap, or builds and works. The expensive part is the handful of places where it builds, passes every test, ships green, and then does the wrong thing on the live site where nobody is looking. This record names those places for this site, puts a guard on each before anything moves, and then moves in steps small enough that going back is swapping one container image for the one before.

What that is worth: a developer gets a list of exactly what a runtime upgrade can break without a red build, each with the test that now goes red instead; the organization gets the newest runtime with nothing taken on trust and a rollback that was written down before it was needed.

## Context

ADR-090 kept the site on .NET 10 in October until three things were true: 11.0 final; EF Core 11, the Cosmos DB SDK and the other packages stable against it; and something in it the site needs. Its addendum of this version dates each. The move was planned on 1 December and the plan named what could break quietly; reading the packages and measuring the runtime that morning added two the plan did not have.

What can ship green and break, for this site:

- **SQL sign-in.** EF Core 11 brings SqlClient 7, which moved the Entra sign-in out of the driver into Microsoft.Data.SqlClient.Extensions.Azure. Both connection strings say Authentication=Active Directory Managed Identity. Without the package the string parses, every test passes, and the first open fails on the live site, which then comes up on SQLite; the deploy prints a warning and stays green.
- **The pin under it.** Every 7.x of that extension asks Azure.Identity 1.18.0. The site is pinned to 1.17.1 because 1.21.0 made the managed identity token miss SqlClient's wait (ADR-059). So EF Core 11 cannot arrive with the pin unchanged, and a pin is moved only by the measurement that set it: a live read that the site is on Azure SQL Database.
- **The image's OS.** The aspnet:11.0 image is Ubuntu 26.04; 10.0 was 24.04. The runtime stage installs curl with apt and runs as the image's own user. The gate builds the tree, not the image.
- **The OpenAPI version.** ASP.NET Core 11 writes OpenAPI 3.2 by default; the reference page reads 3.1.
- **A background loop that throws.** From .NET 11 a BackgroundService that faults ends the process with an error.
- **Rounding.** Measured on the box: the same 400,000 roundings on 10.0.15 and 11.0.0. No random double moved. 13,095 of 200,000 short decimals ending in 5 did, by a whole digit, not a last place: 2.675 to cents is 2.68 on 10 and 2.67 on 11, and 3 of 2000 as a percent to one place is 0.2 on 10 and 0.1 on 11. The cast to decimal moved with it. Whole-number rounding, which the auction's windows use: 0 of 300,000 moved.
- **The Function's runtime.** A net11.0 zip on a Flex app set to 10.0 does not start; the deploy only zips.

## Decision

1. **Four ships, and a fifth step only where a pin demands it.** Ship 1: the guards, on .NET 10 (this version). Ship 2: the SDK, the images and every project under api/, samples/ and server/ to net11.0, with the EF Core family held at 10.0.x, which runs on 11, because EF Core 11 moves the pin. Ship 2b: EF Core 11, SqlClient 7.1 with its Azure extension and Azure.Identity 1.18.0, the extension's floor, proven live on Azure SQL Database before PackagePinTests moves. Ship 3: the third-party packages, one family at a time. Ship 4: the job hunt Function, alone and last. Each ship starts only after the one before is live and CI on main is green.
2. **A guard before every quiet break, held by a test that goes red.**

| Guard | What would ship green and break | What holds it |
| --- | --- | --- |
| G1 SQL sign-in | the Entra provider missing from the process | `SqlSignInTests` in both test projects: the keyword the deploy writes, parsed, has a provider from `SqlAuthenticationProvider.GetProvider` |
| G2 Runtime on the wire | a roll onto the wrong runtime, read only from the commit | `framework` on /api/version (in the OpenAPI document) and on /api/merger/health; both deploys print it; `RuntimeOnTheWireTests`, `FunctionShapeTests` |
| G3 OpenAPI version | 3.2 by default under a reference page built for 3.1 | `ApiDocument.Configure` sets 3.1; `ApiDocumentTests` holds the served field |
| G4 Hosted services | one throwing store ends the process | `HostedServiceFaultTests`: a keeper and a visitors' store that throw on every call never end ActivityCollector's loop, and the booted host has no faulted loop |
| G5 Image | an image that will not build or start on its new OS | `scripts/image_check.sh` builds, runs and reads /healthz, /readyz and /api/version on the box before every push of ships 2 to 4 |
| G6 Rounding | a cost or a percent on the Admin tab one digit off | `PrintedNumber.Round` at every site whose input is a short decimal; `RoundingTests` holds the measured values, the sites and whole-number rounding |
| G7 Function shape | a build that exposes fewer functions than Azure runs | deploy-function.yml compares the publish's functions.metadata with Azure's list before the zip; `FunctionShapeTests` holds one trigger per function and the step's place |

3. **G6 rounds the number as it prints.** A site applies when its input can be a short decimal: money, a price times a count, a percent of two counts. Those round through `PrintedNumber.Round`, which rounds the shortest text that reads back as the same double, so the answer is a person's and the same on every runtime (800,000 results identical bit for bit on 10.0.15 and 11.0.0). NightlySlots is compiled into the Function as well and keeps to itself, so it rounds whole tenths of a per cent instead. Measurements (bytes, milliseconds, request units, CPU) and whole-number roundings do not apply.
4. **G5 is on the box, not in the gate.** The gate's longest job, a browser shard, ran 9.1 minutes on 1.0.5.229; the image build alone is longer than that on a runner, so a gate job would lengthen every version to guard four. The box runs the script before each of those pushes and the lane's notes keep its minutes.
5. **Rollback is written before ship 2 is pushed.** The last .NET 10 image tag and commit; the web app pointed back at that tag with the same `az webapp config set` the deploy uses; a revert through the cop with `Fixes-main`; the Function redeployed by hand at the last .NET 10 commit, whose runtime follows its project. Any live gate line red fifteen minutes after a roll means roll back first.

## Consequences

- What stops being true: that a runtime move is proven by a green gate. Each break above now turns a test red, or stops the deploy before it acts.
- What stays true: no schema, migration or stored shape changes, so every ship rolls back as an image swap.
- The cost: five versions instead of one, and a Function that runs .NET 10 for the days between ships 2 and 4, which the home page's tech stack table flags in the warning colour, as it was built to.
- Not here: xUnit v3, Central Package Management, coverlet 10 and Node 26 are a lane of their own, and C# 15's union results another.

## Where it sits

Under every ring: the runtime, the SDK and the packages every project builds on, and the two deploys that roll them. It serves the open-closed principle at the edge of the system: the rings do not change, only what they run on. It cost one version of guards before any version moved; a .NET 11 patch that changes any guarded behaviour, or a pin re-measured live, is what would change it.

## Files

- [`api/TheYard.Tests/SqlSignInTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/SqlSignInTests.cs) and [`functions/jobhunt.Tests/SqlSignInTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/SqlSignInTests.cs): G1
- [`api/TheYard.Api/Shared/Wire/Replies.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Wire/Replies.cs), [`functions/jobhunt/MergerWatch.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt/MergerWatch.cs) and [`api/TheYard.Tests/RuntimeOnTheWireTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/RuntimeOnTheWireTests.cs): G2
- [`api/TheYard.Api/Shared/Wire/ApiDocument.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Wire/ApiDocument.cs): G3
- [`api/TheYard.Tests/HostedServiceFaultTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/HostedServiceFaultTests.cs): G4
- [`scripts/image_check.sh`](https://github.com/SteveStout/TheYard/blob/main/scripts/image_check.sh): G5
- [`api/TheYard.Domain/Shared/Numbers/PrintedNumber.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Shared/Numbers/PrintedNumber.cs) and [`api/TheYard.Tests/RoundingTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/RoundingTests.cs): G6
- [`.github/workflows/deploy-function.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/deploy-function.yml) and [`functions/jobhunt.Tests/FunctionShapeTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/FunctionShapeTests.cs): G7
