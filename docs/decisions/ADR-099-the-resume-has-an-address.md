# ADR: The resume has an address

Status: accepted, 2026-10-15 (1.0.3.133). The resume is served at `/resume`, the locked file byte for byte, inline in the browser under his name and the lock's date. A link may name the door it was handed out through, `?src=linkedin`, and the activity card counts the opens by door without ever recording the query.

## In plain words

Steve sends a link to his resume now instead of attaching the file. A link has to be short enough to read aloud and stable enough to print, and it should tell him which of his channels recruiters actually open it from. `/resume` is that link. `https://theyard.stevenstout.biz/resume?src=linkedin` opens the same PDF the site has always served, and the visit is counted as a LinkedIn open.

What that is worth: one address in every signature, profile and form field, and a count of which door works, from a site that already counts its visitors without knowing who they are.

## Context

Until this record the resume was reachable at `/api/docs/resume`, which reads like an API call, and at `/docs/resume.pdf`. On 14 October Steve ruled that messages under his name carry a link, not an attachment. The activity card already walks every visitor-day through four steps to the resume, and on 14 October it counted 112 visitor-days that reached the resume in 30 days, with no way to say where they came from: the referring host is recorded, but a link opened from an email or a PDF carries none.

## Decision

**The address is an API route, not an edge redirect.** `GET /resume` answers 200 with the PDF, so the address bar keeps `/resume` and one open counts once. A Netlify redirect to `/api/docs/resume` would cost an edge deploy and count every open twice. The handler serves the same file as `/api/docs/resume` with `Content-Disposition: inline` and the filename `StevenStoutResume_2026-09-29.pdf`, his own naming for the file he sends, and the pipeline's no-cache header, so a new lock is what the next open gets.

```live path=api/TheYard.Api/Features/Docs/DocumentationEndpoints.cs region=resume-address
```

**The door is one word from a short list, recorded as a path.** `src` may be linkedin, application, email, signature or post; anything else is other. The handler leaves `/resume/<door>` on the request and the activity hook records that instead of the path, so the row stays a path with nothing about the visitor in it and the query string is never recorded at all (ADR-071). No schema changes on either store, and the funnel's resume step counts everything under `/resume/`.

```live path=api/TheYard.Api/Shared/Instance/ResumeDoor.cs region=resume-door
```

**The served file is held to the lock.** `wwwroot/docs/resume.sha256` carries the locked resume's hash, and `ResumeAddressTests` hashes what `/resume` serves against it, so a new resume that forgets the copy fails the gate. The same tests hold the inline header and the filename, the same bytes as `/api/docs/resume`, every door word, and a visit with an email address in its query that reaches the request ring as `/resume/linkedin` with no at sign anywhere.

```live path=api/TheYard.Tests/ResumeAddressTests.cs region=resume-address
```

## What was considered

A Door column on the activity row is just as correct and costs a day across both stores, the EF model, the Cosmos document and the DACPAC; the path carries the same word for nothing. A wrapper page with a download button adds a click and a second request to what a phone already does with a PDF. Both stay available if the bare PDF shows a blank frame on a phone.

## Addendum, 2026-10-15 (1.0.3.134): the opens by door, on the activity card

The door is only worth recording if somebody reads it. The activity report now carries `doors`, one entry per door and one for the site itself (the resume opened from the page's own links, with no door), each with the visitor-days and the requests that opened it, people only so a scanner walking the links does not count as interest. The Site activity card draws them as bars beside the path to the resume, which answers the question the address was made for: which of Steve's channels recruiters actually open the resume from.

```live path=api/TheYard.Api/Features/Admin/Operations/ActivityWho.cs region=doors
```

## Where it sits

The API layer only: one route in `Endpoints/`, one small static class beside it, and two one-line hooks in the activity path. Single responsibility: `ResumeDoor` decides what a door is, the endpoint serves the file, and the activity code counts paths as it always has. What would change it is a second document that wants the same treatment, at which point the door list belongs to the link rather than to the resume.

## Files

- [`api/TheYard.Api/Shared/Instance/ResumeDoor.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Instance/ResumeDoor.cs): the doors, the path a door is recorded as, and the filename.
- [`api/TheYard.Api/Features/Docs/DocumentationEndpoints.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Docs/DocumentationEndpoints.cs): the route and its handler.
- [`api/TheYard.Api/Shared/Wiring/ObservabilityRegistration.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Wiring/ObservabilityRegistration.cs): the activity hook reads the door's path when the handler left one.
- [`api/TheYard.Api/Features/Admin/Operations/ActivityWho.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Operations/ActivityWho.cs): the resume step counts everything under `/resume/`.
- [`api/TheYard.Tests/ResumeAddressTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/ResumeAddressTests.cs) and [`tests/e2e/resume.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/resume.spec.ts): the address, the bytes, the doors and the query that never lands.

## Addendum, 2026-10-16 (1.0.3.142): in the API document

The address shipped excluded from the API document, the way `/about` is, because it serves a file rather than JSON. ADR-075's rule is wider than that: every public endpoint is in the document with its name, a sentence and its responses, and `ApiDocumentTests` holds the document to the routing table. `/resume` is now described there: GetResumeAtItsAddress (GetResume is `/api/docs/resume`, the same file under `/api`), under Documents, answering `application/pdf`, with `src` explained as a door that is counted and never stored. `/about` stays out: it is a page for search engines, not an endpoint a tool calls.

## Addendum, 2026-10-24 (1.0.4.65): the resume of 2026-10-24

Steve approved a new resume of record on 24 October (13:52 "Make changes to 1 & 4 and show me the changes", 13:55 "Give me the print"), with text-only changes from the 2026-09-29 file: the six date ranges read "Jun 2024 - Present" rather than "Jun 2024 to Present", because parsers that count years of experience expect a hyphen; "ASP.NET Core / Web API"; "Infrastructure as Code (IaC: Azure Bicep, ..."; and "CI/CD (Continuous Integration / Delivery)". The address serves it from this version. `ResumeDoor.LockDate` moves to 2026-10-24, so a browser saves it as `StevenStoutResume_2026-10-24.pdf`, the name he sends it under; `wwwroot/docs/resume.pdf` and the sample's copy carry the new bytes, and `resume.sha256` carries their hash, c00ee5e0bdb019e2d531edfdec242e9229ca54b953bd83f39bdefe8dca7e4d13, which `ResumeAddressTests` holds what `/resume` serves to. The door path is unchanged, so a link already sent with a door or a tagged code opens the new file. A copy tailored to one posting (the headline set to the posting's title) is never served here: the address is the plain resume of record.

## Addendum, 2026-11-05 (1.0.4.146): the resume of 2026-11-05, its tests run read from the suite

Steve approved, on 5 November (12:51, "1 yes okay"), that the resume's one sentence counting the tests should say the suite's real numbers: it said 502 xUnit, 110 Vitest and 66 Playwright tests while this site's own test summary read 1,806, 593 and 203. The resume of record of 2026-11-05 is the 29 October file with that one run changed, to the numbers `/api/tests/summary` served at 14:17 CST that day (1,881 xUnit, 602 Vitest and 203 Playwright tests); every other part of the document is byte for byte the 29 October file, which this address never served (it served the 24 October file until this version). `ResumeDoor.LockDate` moves to 2026-11-05, so a browser saves it as `StevenStoutResume_2026-11-05.pdf`; `wwwroot/docs/resume.pdf` and the sample's copy carry the new bytes, and `resume.sha256` and the promote script carry their hash, 368de1abbd726207c11c78d1442919434a5837025a898a4dc34280587a3dd184. The numbers move again only through a new lock: on Sundays the job hunt's 4 AM lane rebuilds the resume of record when the suite's numbers moved and queues the same swap as its own version here, so the served copy can lag the suite by a week and never claims a number the suite did not have. `ResumeAddressTests` holds the name and the bytes.

## Addendum, 2026-11-07 (1.0.4.151): the address is a door

What stopped being true: /resume answered the PDF to every caller. On 6 November 104 people opened the resume in seven days and 2 went on into the app (GET /api/admin/activity?window=7d, who.people.path, read 13:42 CST), 65 of them through the email door; the address was a dead end for the readers who reached it most.

From this version a request whose Accept header lists `text/html`, which a browser sends, gets a page: one band, "The resume is below. The system it describes is running, and you can check it in ten minutes.", with a link to the review route that carries the link's code when it is one (`/review?r=<code>`), and the same PDF embedded below it. Under 640 pixels the embed is hidden and the PDF's own link is the primary pill, because a phone draws an embedded PDF badly or not at all. The page is `noindex`: search should list /about, not the door.

`?pdf=1` asks for the PDF itself whatever the caller accepts, and every caller that does not ask for a page (HttpClient, curl, the page sweep, a scanner sending `*/*`) gets the PDF as before. Paste /resume?pdf=1 into a field that wants a document file; the door is for people in browsers.

What did not change: the bytes, the hash, the file name, the lock and `?src=`. The door word is recorded the same way on both requests, and the embed's address carries no code, so a tagged open is counted once, on the door's own request. The review route's last stop now opens `/resume?pdf=1`, so a reader who walked the route is not sent back to it.

`ResumeDoorPageTests` holds the door, the PDF query, a value that is not a code and the embed; `resume.spec.ts` the band, the phone and the route link; `axe.spec.ts` the door at both widths. The five tests of `ResumeAddressTests` stand as they were.

## Addendum, 2026-11-12 (1.0.5.41): the resume of 2026-11-10

What stopped being true: the addendum of 1.0.4.146, which made the 5 November file the one /resume serves. Steve approved the resume of 10 November on that day: Cass Information Systems is labelled a contract, the project showcase's hosting line says App Service, and Storee's platform is .NET 10 in the summary and the first Storee bullet. /resume now serves that file, `StevenStoutResume_2026-11-10.pdf`, 63,956 bytes, SHA-256 a1bf893cdfa93c8bf1aa7a678d3d852058f827ff475bf45d3ee630a9d399c05a, byte for byte the send copy named in the lock, in both copies the build carries. `ResumeDoor.LockDate` names the same day, `resume.sha256` and promote.sh hold the hash, and /about's summary says .NET 10 with the resume, which a new test holds.

## Addendum, 2026-11-12 (1.0.5.44): the door on a phone says only what is there

What stopped being true: the door's band opened "The resume is below." on every screen, and under 640 pixels the embedded resume is hidden, so a phone read that sentence over an empty screen. The sentence now shows only where the resume is drawn below it; on a phone the band says the system is running and can be checked in ten minutes, beside the PDF and the review route, both on the first screen. resume.spec.ts holds it at 390 by 844.

## Addendum, 2026-11-22 (1.0.5.146): the resume of 2026-11-22

What stopped being true: the addendum of 1.0.5.41, which made the 10 November file the one /resume serves. Steve approved the resume of 22 November on that day: the summary opens on requirements through production and says he builds with AI coding agents behind his own review and test gates; Conway gains the shared-database bullet; Hunter's one bullet became two, SharePoint to ASP.NET MVC / Web API under Git and TFS, and the move from Waterfall to Agile; the Yard's store benchmark bullet left so the file holds two pages; and the tests run reads 2,655 xUnit, 832 Vitest and 343 Playwright tests. The PDF is also drawn differently: it is rendered by Chrome in the design of his 90-day page, printer friendly (his words of 06:03 to 06:13 that morning, kept in RESUME-LOCK-2026-11-22.md, THE DESIGN), then given more air and quarter-inch margins (06:21 to 06:38, the lock's POLISH paragraph). /resume now serves that file, `StevenStoutResume_2026-11-22.pdf`, 132,323 bytes, SHA-256 587b64b63da07188d989c21136b7fd70a72d09cae097a1a61e132f5dd6b7e4c6, byte for byte the send copy named in the lock, in both copies the build carries. `ResumeDoor.LockDate` names the same day, `resume.sha256` and promote.sh hold the hash, and `ResumeAddressTests` holds the name and the bytes. /about's first sentence changed with it, to requirements through production, which `AboutSummaryTests` holds, and so did the review page's roles line, now "Open to remote Senior, Lead, Staff and Principal roles.", where ADR: The review route gives a reason before it asks quotes the words it had before.

## Addendum, 2026-11-26 (1.0.5.166): every link in the app uses /resume

What stopped being true: that the rail still wrote `/api/docs/resume`. `LINKS.resume` in src/library/sections.ts now points at `RESUME_ADDRESS` (`/resume?pdf=1`), the address the review route already used, so the rail, the phone header, the home hero and the home card all write the one address. `/api/docs/resume` still answers with the same file, so a link already sent keeps working; the author document keeps its own link. sections.test.ts holds the address, mobile.spec.ts the drawer's link.

## Addendum, 2026-12-01 (1.0.5.240): the resume of 1 December, with its words as letters

What stopped being true: the addendum of 1.0.5.146, which made the 22 November file the one /resume serves. Steve approved the resume of 1 December that day (RESUME-LOCK-2026-12-01.md, lane strengths1201): the title "Staff .NET Engineer | AI-Assisted Development with Quality Gates", Conway's first three years, the releases line, the white-label isolation, Storee's blue-green releases, and The Yard on .NET 11. Its PDF was drawn again the same afternoon with one change to the CSS it is printed from: ligatures off, so Chrome writes "ff", "fi" and "fl" as two letters and the text an ATS or a search reads says "Staff" rather than "Sta\uFB00" (20 such words in the file this replaces, 24 in the first draw of the 1 December file, 0 now). Same words, same two pages, check_resume_design.py ALL CHECKS PASS. /resume serves that file, `StevenStoutResume_2026-12-01.pdf`, 104,822 bytes, SHA-256 6625f86befe88f283e8d3bd8018cb06e08b915e0fbb4039e0a8c141cc6ee9510, byte for byte the send copy the lock names, in both copies the build carries. `ResumeDoor.LockDate` names 1 December, `resume.sha256` and promote.sh hold the hash, `ResumeAddressTests` the name and the bytes, and `ResumeTextTests` the text: no character from U+FB00 to U+FB06, and the word "Staff". The PDF's Title is unchanged; Author, Subject and Keywords would need a PDF library the build does not have ([ADR: Search engines are told about every post](https://theyard.stevenstout.biz/?doc=adr-search-engines-are-told-about-every-post), the addendum of this version).

## Addendum, 2026-12-01 (1.0.5.243): the door page is gone, a browser goes to the review route

What stopped being true: the addenda of 1.0.4.151 and 1.0.5.44, which made and shaped the door page. Steve 18:04 CST: the door page had no value; a browser opening /resume goes straight to the review route, the PDF stays at /resume?pdf=1, the door word is still recorded. A request whose Accept header lists `text/html` and carries no `?pdf=` now answers 302 to `/?view=review`, with `&r=<code>` when the link's code is one and every other query dropped. The redirect is temporary, so a browser keeps nothing if the call changes again. The handler still leaves `/resume/<door>` on the request before it answers, and the activity hook records any status, so the activity card and the funnel count /resume/linkedin, /resume/email and the rest as before, and a tagged open is still one open (only an answer of 400 or more is never one). `?pdf=1`, and every caller that does not ask for a page, get the locked PDF inline under its file name, byte for byte as before; the review route's Resume (PDF) button already opened `/resume?pdf=1`. Every link already handed out (a signature, a sent message, a LinkedIn profile) lands on the review route through the same address, so no template changes. The page's class, its hook and its Where next entry in data/hooks.json are deleted, and the links labelled as the resume that pointed at bare `/resume` now open `/resume?pdf=1`. `ResumeRedirectTests` holds the redirect, the kept code, the PDF both ways and the recorded door, and fails if any served page or any code that draws one carries the deleted page's sentences, so a merge cannot bring it back; `resume.spec.ts` holds the landing on the review route's first screen at 390 and 1440 and the PDF.

## Addendum, 2026-12-08 (1.0.5.309): the resume of 9 December

What stopped being true: the addendum of 1.0.5.240, which made the 1 December file the one /resume serves. Steve approved the resume of 9 December (RESUME-LOCK-2026-12-09.md): the job dates are shown as years, the summary opens with the architecture, the team and the platform, The Yard is listed first under Experience, and the three earliest roles are one entry, Earlier Experience. /resume serves that file, `StevenStoutResume_2026-12-09.pdf`, SHA-256 1a369d3964b93413fe0e73b1705bd0c43ea9ecf4281a268218ee5d9713611882, byte for byte the send copy the lock names, in both copies the build carries. `ResumeDoor.LockDate` names 9 December, `resume.sha256` and promote.sh hold the hash, `ResumeAddressTests` the name and the bytes, and `ResumeTextTests` the text: no ligature character, the word "Staff", the heading "EARLIER EXPERIENCE", and no "PROJECT SHOWCASE".

Revised 9 December 05:20 CST: the State of Missouri line shows its years only.

## Addendum, 2026-12-09 (1.0.5.314): the resume of 10 December

What stopped being true: the addendum of 1.0.5.309, which made the 9 December file the one /resume serves. Steve approved the resume of 10 December (RESUME-LOCK-2026-12-10.md): the line under the headline reads "12 Years Full Stack .NET | 7 Years in Lead and Staff Roles | 7 Years Fully Remote | US Citizen", the Technical Leadership line of Core Competencies opens "Technical Lead, Team Lead (4 Engineers Hired and Led)", and the PDF's Title reads "Steven Stout - Staff .NET Engineer". The headline is unchanged. /resume serves that file, `StevenStoutResume_2026-12-10.pdf`, SHA-256 179559c55a70138a0638d09c8ee6485ba8c22c1d15e099a36509978a70876ca5, byte for byte the send copy the lock names, in both copies the build carries. `ResumeDoor.LockDate` names 10 December, `resume.sha256` and promote.sh hold the hash, `ResumeAddressTests` and `resume.spec.ts` the name, and `ResumeTextTests` the text.

## Addendum, 2026-12-10 (1.0.5.322): the resume of 11 December

What stopped being true: the addendum of 1.0.5.314, which made the 10 December file the one /resume serves, and the addendum of 1.0.5.240, which listed "Storee's blue-green releases" among the lines of the 1 December file. Steve, 10 December 11:19 CST, on the resume's blue-green bullet: "this is at conway not storee", "make sure this is corrected everywhere". The blue-green releases with user sessions held in Redis outside both copies, about 5 seconds a flip, each verified on the standby site first, were at Conway Investment Research (2019 - 2024), never at Storee Construction. The resume of 11 December (RESUME-LOCK-2026-12-11.md, lane bluegreenconway1210) moves that one bullet, word for word, from Storee to Conway, after the releases line; no other word changes. /resume serves that file, `StevenStoutResume_2026-12-11.pdf`, SHA-256 dafe6f23da556a1c3ef86547f9224410df3dc6affd0862e7552d91ca5601d95d, byte for byte the send copy the lock names, in both copies the build carries. `ResumeDoor.LockDate` names 11 December, `resume.sha256` and promote.sh hold the hash, `ResumeAddressTests` and `resume.spec.ts` the name, and `ResumeTextTests` the text, now with the blue-green bullet read after the Conway heading. The strengths list on the first screen says "Blue-green releases at Conway" with it.

## Addendum, 2026-12-10 (1.0.5.329): the resume of 12 December

What stopped being true: the addendum of the resume of 11 December, which made that file the one /resume serves. Steve approved the resume of 12 December on 10 December at 16:24 CST (RESUME-LOCK-2026-12-12.md, lane seo1210), for ATS and search matching: two Core Competencies lines gained GitHub Actions, Application Insights, Azure Functions, Azure Key Vault, Linux and CQRS, each beside the practice it belongs to, and the PDF carries Author, Subject and Keywords. /resume serves that file, `StevenStoutResume_2026-12-12.pdf`, SHA-256 c4645976c8cd534ac26cb0dd44b799b584e4e2417e1d83086865577a381726f2, byte for byte the copy the lock names, in both copies the build carries. `ResumeDoor.LockDate` names 12 December, `resume.sha256` and promote.sh hold the hash, `ResumeAddressTests` and `resume.spec.ts` the name, and `ResumeTextTests` the text. The PDF reader moved to a file of its own, `PdfText.cs`, because a second test reads the resume now: `KnowsAboutResumeTests` holds every term the Person says he knows to the served text, so the six new terms reached the structured data only with this file.
