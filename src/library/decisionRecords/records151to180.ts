/**
 * Does:      Lists the decision records numbered 151 to 180, in number order, as data.
 * Does not:  Hold any other record or document, say which sidebar section shows a record, or draw anything.
 * Used by:   records.ts.
 */
// One run of the decision records, kept whole as written: a title, a sidebar label, the
// address the API serves it at, and its number. records.ts joins the runs back into one list
// in number order.
import type { RecordEntry } from '../records';

/** The decision records numbered 151 to 180, keyed by each one's name in code. */
export const RECORDS_151_TO_180 = {
  adrMovingToDotnet11InFourShips: {
    title: 'ADR: Moving to .NET 11 in four ships',
    menuLabel: 'ADR: Moving to .NET 11 in four ships',
    url: '/api/docs/adr-moving-to-dotnet-11-in-four-ships',
    kind: 'adr',
    number: '151',
  },
  adrCodingLanesRunInASandboxOnWickedAwsome: {
    title: 'ADR: Coding lanes run in a sandbox on WickedAwsome',
    menuLabel: 'ADR: Coding lanes run in a sandbox on WickedAwsome',
    url: '/api/docs/adr-coding-lanes-run-in-a-sandbox-on-wickedawsome',
    kind: 'adr',
    number: '152',
  },
  adrAFeedAndAPingForEveryPost: {
    title: 'ADR: A feed and a ping for every post',
    menuLabel: 'ADR: A feed and a ping for every post',
    url: '/api/docs/adr-a-feed-and-a-ping-for-every-post',
    kind: 'adr',
    number: '153',
  },
  adrTheReviewRoutesFirstScreenHoldsEveryDoor: {
    title: "ADR: The review route's first screen holds every door",
    menuLabel: "ADR: The review route's first screen holds every door",
    url: '/api/docs/adr-the-review-routes-first-screen-holds-every-door',
    kind: 'adr',
    number: '154',
  },
  adrSquareOnADesk: {
    title: 'ADR: Square on a desk',
    menuLabel: 'ADR: Square on a desk',
    url: '/api/docs/adr-square-on-a-desk',
    kind: 'adr',
    number: '155',
  },
  adrADecidedNoSendsItself: {
    title: 'ADR: A decided no sends itself',
    menuLabel: 'ADR: A decided no sends itself',
    url: '/api/docs/adr-a-decided-no-sends-itself',
    kind: 'adr',
    number: '156',
  },
  adrTheSiteSaysWhatItIsOnItsFirstScreen: {
    title: 'ADR: The site says what it is on its first screen',
    menuLabel: 'ADR: The site says what it is on its first screen',
    url: '/api/docs/adr-the-site-says-what-it-is-on-its-first-screen',
    kind: 'adr',
    number: '157',
  },
  adrTheShareAlertsOnALoopAndOnDownloads: {
    title: 'ADR: The share alerts on a loop and on downloads',
    menuLabel: 'ADR: The share alerts on a loop and on downloads',
    url: '/api/docs/adr-the-share-alerts-on-a-loop-and-on-downloads',
    kind: 'adr',
    number: '158',
  },
  adrABelowRangeReplyKeepsTheDoorOpen: {
    title: 'ADR: A below-range reply keeps the door open',
    menuLabel: 'ADR: A below-range reply keeps the door open',
    url: '/api/docs/adr-a-below-range-reply-keeps-the-door-open',
    kind: 'adr',
    number: '159',
  },
  adrOneLayoutOnEveryPage: {
    title: 'ADR: One layout on every page',
    menuLabel: 'ADR: One layout on every page',
    url: '/api/docs/adr-one-layout-on-every-page',
    kind: 'adr',
    number: '160',
  },
  adrPostsLiveAtBlogSlug: {
    title: 'ADR: Posts live at /blog/slug',
    menuLabel: 'ADR: Posts live at /blog/slug',
    url: '/api/docs/adr-posts-live-at-blog-slug',
    kind: 'adr',
    number: '161',
  },
  adrALaneIsPrivateUntilItIsMarkedPublic: {
    title: 'ADR: A lane is private until it is marked public',
    menuLabel: 'ADR: A lane is private until it is marked public',
    url: '/api/docs/adr-a-lane-is-private-until-it-is-marked-public',
    kind: 'adr',
    number: '162',
  },
  adrTheSoftwareFactoryIsAPageOfItsOwn: {
    title: 'ADR: The software factory is a page of its own',
    menuLabel: 'ADR: The software factory is a page of its own',
    url: '/api/docs/adr-the-software-factory-is-a-page-of-its-own',
    kind: 'adr',
    number: '163',
  },
  adrAPublicSignedProofForEachRelease: {
    title: 'ADR: A public signed proof for each release',
    menuLabel: 'ADR: A public signed proof for each release',
    url: '/api/docs/adr-a-public-signed-proof-for-each-release',
    kind: 'adr',
    number: '164',
  },
  adrTheFactoryPageLeadsWithTheGates: {
    title: 'ADR: The factory page leads with the gates',
    menuLabel: 'ADR: The factory page leads with the gates',
    url: '/api/docs/adr-the-factory-page-leads-with-the-gates',
    kind: 'adr',
    number: '@ADR@',
  },
} as const satisfies Record<string, RecordEntry>;
