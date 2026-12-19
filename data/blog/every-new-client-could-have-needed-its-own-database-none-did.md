**I was the only engineer on a platform other firms sold under their own names. Each new client could have meant another database to run. I said no, and the reason was a business one.**

Some context first, in case you're new here. I'm a software architect with 12 years of building business software, most of it in C# and .NET on Microsoft's Azure cloud.

At a previous job, I spent my first three years as the only engineer on a live financial platform serving 200+ advisors, clients and staff, so every design choice was also a staffing choice. The platform was sold white-label. That means other firms offered it to their own customers under their own name and logo, the way a store brand sells a product someone else makes. Every firm that signed on was a new client for the business, and every new client landed on my desk.

This post is about one design decision on that platform, and why the business, more than the technology, made it for me.

## One quote worth keeping

**John Downs - Principal Software Engineer - Microsoft**

"Keep your architecture as simple as possible, while still meeting your requirements."

That line comes from Microsoft's own guidance on how to store data for many clients in one system ([Azure Architecture Center, updated August 21, 2026](https://learn.microsoft.com/en-us/azure/architecture/guide/multitenant/approaches/storage-data)). The same page says sharing one database across clients tends to cost the least of any approach, and it leaves one database to manage, back up and secure. It also names the catch: a busy client can slow down everyone else. Both halves of that showed up in my work.

## 1. Start with what the business is selling

The business wanted to keep adding white-label clients.

My job was to add those clients without adding infrastructure or people. On that platform, the people were me. Any design that needed more hands for each new client was a design the business couldn't afford, however good it looked on a whiteboard.

That turned the technical question into a business one: what does the next client cost us to run? Once I asked it that way, every option had a price tag I could compare. Every choice after that got judged by its answer.

## 2. Turn down the option that grows with every sale

The obvious choice was a separate database for each client. It's simple to picture and simple to sell, and plenty of teams go that way for good reasons.

For a team of one, it had a cost that grew with every sale. Each new client would have added another database to patch, back up, tune and watch. Ten clients would have meant ten of everything. Every time the business succeeded, my workload would have grown with it.

I turned it down. Each client got its own app, carrying its own brand, and every app shared one database.

Sharing a database only works if no client can ever see another client's data, so the separation lived in the data itself. The database carried the white labels. Each permission group was tied to one white label, and every user and every record below it was tied to that permission group. A user from one firm could only ever reach records under their own firm's group, so one firm's data never crossed into another's.

Adding a client meant one more app and one more white label on a database we already ran, already tuned and already watched. The business could keep selling, and running the platform still took one engineer.

## 3. Make the shared part boring, then watch it

A shared database only stays cheap if it stays fast for every client. The risk Microsoft names is real: one busy client can slow down the rest, and on a shared database, everyone feels it.

So I made the shared part as boring as I could. I kept the heavy lifting in the application, which gave the database simple, predictable work to do. Then I tuned and monitored the SQL closely, so I'd see a slow query before a client did.

The white-label clients ran without issues. Over my first three years there, the platform shipped more than 200 releases, and not one release took it down. One engineer ran all of it.

## What I'd take from it

A design choice is a business choice with a technical answer. The question that settled this one, "what does the next client cost us to run?", works on almost any system. If one option's cost grows with every sale and the other's stays flat, that difference often matters more than which one is technically cleaner.

The other half is honesty about the trade-off. A shared database is cheaper, and it puts every client in the same boat. That's why the tuning and the monitoring weren't extras. They were the price of the cheaper design, and I kept paying it.

If you're making a call like this, write down what the next client costs under each option before you pick one. If you hire engineers, ask a candidate that question about a system they built. The answer tells you whether they were building for the business or for themselves.

## A simple way to remember

- Every design → price the next client
- Database per client → a cost that grows with every sale
- One shared database → heavy lifting in the app
- Shared and boring → tuned and watched, so it stays cheap

Shared database or one per client: which would you have picked for a team of one? Tell me on LinkedIn.

## References

- [Architectural approaches for storage and data in multitenant solutions, Azure Architecture Center, Microsoft Learn, principal author John Downs, updated August 21, 2026](https://learn.microsoft.com/en-us/azure/architecture/guide/multitenant/approaches/storage-data)
