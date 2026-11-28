# ADR: Tags and synonyms are data

Status: accepted, 2026-11-28, at 1.0.5.185. The table `blog.Tag`, the two new columns on `blog.SearchSynonym`, the starter pass, the five routes under `/api/admin/blog/tags` and `/api/admin/blog/synonyms`, and the Blog tags card on the Admin tab ship at 1.0.5.185.

## Reading list

1. [ADR: Every LinkedIn post is also a blog post](https://theyard.stevenstout.biz/?doc=adr-every-linkedin-post-is-also-a-blog-post): the blog, its read model, and the search this record changes the vocabulary of.
2. [ADR: Data first, and the database in source control](https://theyard.stevenstout.biz/?doc=adr-data-first): who writes the schema and who publishes it.
3. [ADR: Automated tests never touch a real database or permanent storage](https://theyard.stevenstout.biz/?doc=adr-automated-tests-never-touch-a-real-database-or-permanent-storage): why every test here runs on the memory store or SQLite in memory.

## In plain words

The blog's topics and keywords were two closed lists in the code. A tag saved on a post that the list did not know was dropped: "My dad's PC went three years without a patch" was saved with Infrastructure, DevOps and Security, and showed Security alone. Adding a tag, or a word a search should widen, took a release. Steve's rule, Saturday 28 November: "So all tags should be data driven not code driven and tags should be supplemented by enums on code updates by not necessary".

So the database is now the authority for which tags exist, what each is called, its order and how it is found, and the same for the search's synonyms. The lists in the code are a starter: on start, a row the data lacks is added from them, and a row the data has is never changed. A new tag never needs a release.

## Context

- `KeywordRules.cs` held Topics (10), Keywords (15), Synonyms (22 words) and the stand-ins ms and msft. A topic chip was a saved tag (`blog.PostTag`) that matched a topic; a keyword chip was worked out from the words and kept in `blog.PostKeyword`.
- `blog.SearchSynonym (Word, Term)` was rewritten whole from the code's list on every derivation pass, each word with its plural and itself as a term, so the code was its authority too.
- The page already drew whatever labels the list API sent, so nothing on the blog page has to change.

## Decision

1. **`blog.Tag` is the authority**: Key (the address's key, lower-case words joined by dashes, at most 40 characters), Label as typed, Kind (topic or keyword), SortOrder, Aliases (one word, or two words with one space, comma apart), Minimum (3 when blank), CaseMatters, Source (starter or data). Every rule that named a tag reads a `BlogVocabulary` built from the rows: the chips, their labels and order, the topic and keyword filters, the search's label weights and the keyword rule.
2. **A post's tags are what was saved on it and what its words name, together.** `blog.PostTag` keeps the saved keys, `blog.PostKeyword` the found ones; the vocabulary's kind decides whether each is a topic or a keyword chip, so a tag both saved and found shows once and either filter finds it.
3. **A save with a tag no row knows adds the row**: a topic, its label as typed (trimmed, 60 characters at most), its key from the label, placed after the last, Source data. A saved tag matches a row by key or label, case ignored. No tag is dropped for being new.
4. **`blog.SearchSynonym` is the authority for the search's widening**, one row a word and term, with StandInOnly and Source added. A row with no Source is the copy the old pass wrote; the starter pass drops those once. The word itself is no longer stored as a term: a word always finds itself unless it is a stand-in only, and a plural finds what its singular does, as before.
5. **The starter adds and never overwrites.** On start, each starter tag and word with no row is inserted with Source starter. A label, an order or an alias changed in the data outlives every release. Deleting the lists from the code leaves the site the same.
6. **The operator changes both with no release**: `POST /api/admin/blog/tags` and `DELETE /api/admin/blog/tags/{key}`, `POST /api/admin/blog/synonyms` and `DELETE /api/admin/blog/synonyms/{word}`, behind `X-Admin-Key` with the post save's answers. `GET /api/admin/blog/tags` needs no key and answers every row with every sentence the card shows. Any change marks every post stale (DerivedWith 0, never null, so the topics backfill is not read again) and works all of them out again before the route answers.
7. **Cached like the blog's answers**: one copy of the vocabulary a minute in the host, dropped on any change through it. `KeywordRules.Version` stays for a change to the rules' code only.
8. **The container serves the blog before the schema lands**: the availability probe does not read the new table or columns, and a database without them reads as no vocabulary, so the blog serves the starter until they are published.

## Who writes blog.Tag, and who reads it

```text
 writes                                        blog.Tag                         reads
 ------                                        --------                         -----
 the starter pass, on start  --(missing rows)-->  Key, Label, Kind,  --> BlogVocabularyCache (a minute)
   KeywordRules' lists, Source starter            SortOrder, Aliases,       |-> the chips, labels, order, counts (EfBlogList)
 a post save (SavePostHandler)  --(new tag)--->   Minimum, CaseMatters,     |-> the topic and keyword filters
   TagKeys.OfSave, Source data                    Source                    |-> the search's label weights (SearchRules)
 the operator's routes  --(add/change/remove)->                             |-> the keyword rule (TagWords) on every derive
   KeepTag, RemoveTag handlers, Source data                                 '-> the Blog tags card (GET /api/admin/blog/tags)
                                     |
                                     '--> any change: every post marked stale and derived again at once
```

`blog.SearchSynonym` has the same writers (the starter, the operator's two synonym routes) and is read the same way: `BlogVocabulary.Expand` widens a typed word, and the two-word terms with the tags' two-word aliases are the pairs a post keeps in `blog.PostWord`.

## Consequences

- Infrastructure, DevOps and Windows 11, and the synonyms win11 and windows, are not in the code. They went in as data after the release, through the routes, as the proof that a tag needs no release.
- A starter tag removed through the route comes back on the next start while it is still in the code's list, because the starter adds every missing entry. Removing one for good is removing it from the list too.
- The schema is published by the lane before the roll, with sqlpackage's deploy report first and `BlockOnPossibleDataLoss=true`, as the blog's read model was.

## Where it sits

In the Blog slice of the onion. The rules that read a vocabulary are in Domain (`BlogVocabulary`, `TagWords`, `TagKeys`, `TagOrder`, `TagCardLines`) and take it as an argument, so they stay pure; the use cases and the minute-long copy are in Application behind the blog's port (`IBlogStore`, `BlogVocabularyCache`); the rows are read and written only by the relational adapter (`EfBlogVocabulary`) and the memory store; the routes are the host's. It serves the open-closed principle (a tag is added without a change to the code) and single responsibility (the code holds the rules, the data holds the words). It costs one small table, two columns and one read a minute; a tag list that had to change on every post would push the cache shorter.

## Files

- [`api/TheYard.Domain/Features/Blog/BlogVocabulary.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Blog/BlogVocabulary.cs) - the tags and synonyms as rows, and Expand
- [`api/TheYard.Domain/Features/Blog/TagWords.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Blog/TagWords.cs) - the keyword rule over the data, one- and two-word aliases
- [`api/TheYard.Domain/Features/Blog/TagKeys.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Blog/TagKeys.cs) - a label's key, a save's new tags, the refusals
- [`api/TheYard.Domain/Features/Blog/TagOrder.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Blog/TagOrder.cs) - where a tag goes
- [`api/TheYard.Domain/Features/Blog/TagCardLines.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Blog/TagCardLines.cs) - the card's sentences
- [`api/TheYard.Domain/Features/Blog/KeywordRules.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Blog/KeywordRules.cs) - the starter lists
- [`api/TheYard.Application/Features/Blog/BlogVocabularyCache.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Blog/BlogVocabularyCache.cs) - the minute-long copy, and every post derived again
- [`api/TheYard.Application/Features/Blog/BlogTagHandlers.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Blog/BlogTagHandlers.cs) - the read and the four writes
- [`api/TheYard.Infrastructure/Features/Blog/EfBlogVocabulary.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Infrastructure/Features/Blog/EfBlogVocabulary.cs) - blog.Tag and blog.SearchSynonym on SQL
- [`api/TheYard.Database/Tables/Blog/Tag.sql`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Database/Tables/Blog/Tag.sql) - the table
- [`api/TheYard.Api/Features/Blog/BlogTagEndpoints.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/BlogTagEndpoints.cs) - the five routes
- [`src/components/admin/BlogTagsCard/BlogTagsCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/admin/BlogTagsCard/BlogTagsCard.tsx) - the card
- [`api/TheYard.Tests/BlogTagHandlerTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/BlogTagHandlerTests.cs) - the tests
