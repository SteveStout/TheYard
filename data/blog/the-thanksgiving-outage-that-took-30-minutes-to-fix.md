**I spent Thanksgiving 2022 chasing a failure in an app we hadn't touched.**

At a previous job, I led development on a live financial platform serving 200+ advisors, clients and staff, so when it had a problem, real people felt it. It was built in C# and .NET on Azure, Microsoft's cloud.

The app kept its passwords and keys in [Azure Key Vault](https://learn.microsoft.com/en-us/azure/key-vault/general/overview), the Microsoft service built to hold them. That setup had run clean for years and followed Microsoft's published standards. Then, over the holiday weekend, Microsoft tightened Key Vault's security to close vulnerabilities on their side.

The problem still reached production. Once I was home, the team and I rolled out the fix in 30 minutes. This post covers the days in between and what they taught me, plus a habit I've kept ever since.

## One quote worth keeping

**Benjamin Treynor Sloss - Vice President of Engineering - Google**

"...the practiced on-call engineer armed with a playbook works much better."

He founded Google's Site Reliability Engineering team, and he wrote that line in the introduction to [Site Reliability Engineering](https://sre.google/sre-book/introduction/) (O'Reilly, 2016), right after the finding I come back to in lesson 3.

## 1. Nothing changed? Look a layer down

The trouble started on Thanksgiving Day, and our own code was exactly what it had been.

That's what made the cause slow to find. The first question in almost any outage is "what did we change?", and this time it had no answer. I still had to find out what was different, and reading our code one more time wasn't going to tell me.

So I stopped reading our code and looked a layer down, at what the platform under us had changed. An app like ours sits on top of services Microsoft runs, and on a normal day they stay out of your way.

It took me from Thursday to Sunday to find it. Microsoft had tightened Key Vault's security on their end, and that change was the cause.

## 2. Write the fix down before anyone asks

By Sunday, I had the cause and the fix, but only in my head.

That was no help to the team. They needed to see what I had seen, in words they could act on.

So I wrote up what was breaking and how to fix it, and I sent it to my manager and the team that day. Nobody had asked me for it yet.

Now the whole team had the diagnosis and the plan.

## 3. A plan shortens the outage it can't stop

On Monday, it spread to production while I was traveling.

My write-up didn't stop the outage, but it did shorten it.

When I got home, the team and I rolled out the fix in 30 minutes, because the diagnosis and the plan were already written down and everyone had read them. The diagnosis was done before we started, so the half hour went to the fix itself.

Google found the same pattern at a much larger scale. In the introduction to [Site Reliability Engineering](https://sre.google/sre-book/introduction/) (O'Reilly, 2016), Benjamin Treynor Sloss, Vice President of Engineering at Google, writes that recording the best response ahead of time in a playbook produces roughly a 3x improvement in mean time to repair, compared to working it out live.

## The habit I still keep

I still work this way. On [TheYard](https://theyard.stevenstout.biz/), my portfolio site, active monitoring and health checks flag a problem, I correct it, and I write up the root cause. On an async, distributed team, that write-up is how everyone else finds out.

Anything that stays red on the health dashboard for an hour gets a write-up. So does any day that costs more than twice the median of the seven days before it. The rule is in my [design notes](https://theyard.stevenstout.biz/?doc=adr-a-red-that-lasts-an-hour-gets-a-root-cause-analysis).

Every write-up on the [incidents page](https://theyard.stevenstout.biz/?doc=incidents) keeps the same eight sections in the same order, so they can be read side by side: Summary, Timeline, Impact, Root cause, Detection gap, What changed, What stays true and Follow-ups. A test, IncidentShapeTests, fails the build if a timeline row doesn't name its source. The first one, [the share that billed for looking](https://theyard.stevenstout.biz/?doc=inc-001-the-share-that-billed-for-looking), covers a storage bill that spiked for four days in October 2026 while no dashboard went red.

Platform changes will keep landing on holidays. My job is making sure nobody starts from a blank page when one does.

## A simple way to remember

- Nothing changed → look a layer down
- You found it → write it down before anyone asks
- It hits anyway → nobody starts from a blank page
- Back home → 30 minutes, because everyone had read it

It can feel like the worst outages wait for a holiday. Happy Thanksgiving to everyone on call this week. I hope it's a quiet one.

What's the holiday outage your team still talks about? Tell me on LinkedIn.

## References

- [Site Reliability Engineering, "Introduction", Benjamin Treynor Sloss, Vice President of Engineering, Google (O'Reilly, 2016)](https://sre.google/sre-book/introduction/)
- [About Azure Key Vault, Microsoft Learn](https://learn.microsoft.com/en-us/azure/key-vault/general/overview)
- [TheYard incidents page](https://theyard.stevenstout.biz/?doc=incidents)
- [ADR-120: A red that lasts an hour gets a root cause analysis](https://theyard.stevenstout.biz/?doc=adr-a-red-that-lasts-an-hour-gets-a-root-cause-analysis)
- [INC-001: The share that billed for looking](https://theyard.stevenstout.biz/?doc=inc-001-the-share-that-billed-for-looking)