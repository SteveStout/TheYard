using System.Globalization;
using JobHunt.Domain.Shared.Clock;

namespace JobHunt.Domain.Features.Watch;

/// <summary>
/// A heal item's fixed text, the header the dispatcher reads and the steps a heal lane follows, in the words
/// dispatch_heal.is_heal checks character for character, so a watch heal and a check_empty_runs.py heal are one kind of
/// item. Kept apart from <see cref="HealLadder"/>, which decides when an item opens; this only writes it.
/// </summary>
public static class HealItemText
{
    private const string Fixed = "# HEAL (fixed text, written by code; a model never writes or edits this item)";
    private const string RulesLine = "> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The item's text for one failing task.</summary>
    /// <param name="task">The task, "W12 Merger".</param>
    /// <param name="now">The tick's time.</param>
    /// <param name="sig">The failure's signature.</param>
    /// <param name="kind">code or data.</param>
    /// <param name="reason">The failing reading and its source.</param>
    /// <param name="fixture">The fixture's J: path.</param>
    /// <param name="scope">jobhunt or theyard.</param>
    public static string Of(string task, DateTimeOffset now, string sig, string kind, string reason, string fixture, string scope)
    {
        DateTime local = CentralClock.Local(now);
        string lane = $"heal-{HealLadder.Key(task)}-{local.ToString("yyyyMMdd", Inv)}";
        string ship = kind == "code"
            ? $"Ship it as one version through the cop (CLAUDE.md, Shipping; RULE 80): one commit on the origin/main you just fetched, push ready/{lane}-<sha8>, tests red first and mocks only (RULE 79). Add the fix's row to J:\\dispatch\\PLAYBOOK.md in the same change, so the next time it fixes itself at step 1."
            : "This is a data or lane-file heal: change only data or the lane's own file, with a backup beside it (_backup_<name>_pre-<lane>.<ext>), read back. Add the fix's row to J:\\dispatch\\PLAYBOOK.md.";
        (string, string)[] header =
        [
            ("Lane", lane), ("Heal", "true"), ("Now", "true"), ("Kind", kind), ("Signature", sig), ("Heal_for", HealLadder.Key(task)), ("Scope", scope),
            ("Model", kind == "code" ? "claude-opus-5-5" : "claude-sonnet-5-5"), ("Effort", "high"), ("Holds", "none"), ("Needs", "jdrive"),
            ("Stall_minutes", "45"), ("Max_hours", "2"), ("Fixture", fixture), ("Entered_by", $"watch {now.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv)}"),
            ("Approved_by", HealLadder.Approved), ("Done_note", $"J:\\dispatch\\done\\{lane}-DONE.md"),
        ];
        return string.Concat(header.Select(h => $"{h.Item1}: {h.Item2}\n")) + $"""

            {Fixed}

            {RulesLine}

            # Heal {task}: {reason}

            Approved by Steve's standing words for heals of scheduled tasks, 12:50 CST 11/19: "This should apply to all scheduled task
            and it should run without any questions from me". Nobody is asked anything: this lane fixes, or writes why it could not.

            ## What failed
            - Task: {task}
            - Signature: {sig}
            - The failing run, as the test fixture: {fixture}

            ## What ships
            1. Read the fixture and the DONE notes it names; take the failure to its cause.
            2. Write a test that reproduces the fixture and fails before the fix.
            3. Fix the cause. {ship}
            4. The DONE note says what was fixed, the test, the PLAYBOOK.md row and one line `Waiting on: <Ddd MM/DD HH:MM> CST`, the
               task's next real run; or, when the fix is outside self-heal, which letter below it falls under, and nothing is built.

            ## Outside self-heal (plan 7b; never built, logged in HEALED.md as outside self-heal, counted as one attempt):
            (a) a new or wider send: a new channel, recipient class or template, changed words under Steve's name, a raised ceiling or
                cap (the LinkedIn ceilings, RULE 25, RULE 50's 3 in 60 days, the campaign's cap and ramp, one email a company a month,
                the Hunter cap);
            (b) a change to one of his rule files: systemRules.md, targeting-criteria.md, FIT-NUMBERS.md, standard-answers.md,
                authorization.md, outreach-limits.md, BLACKLIST.md, and the ceilings in CONVENTIONS.md (the dispatcher puts back any
                of these this lane changes);
            (c) money: a purchase, a plan or tier, a new paid key or service, a new Azure resource or size;
            (d) his red line: a code, a sign-in, a password, a new account, a CAPTCHA, terms, a covenant, arbitration or a release,
                and any expired sign-in or token;
            (e) a send switch moved toward sending, except setting a wiped switch back to the value SWITCHES.md records;
            (f) a deletion: a heal moves and never deletes;
            (g) a gate made easier: a lowered ratchet, floor or ceiling, a deleted or skipped test; a heal branch that touches a path
                in data/heal-outside.json goes red in the gate.

            Done when: the test is green, the fix is live, and the task's next run does real work or gives a reason PLAYBOOK.md accepts.

            """;
    }
}
