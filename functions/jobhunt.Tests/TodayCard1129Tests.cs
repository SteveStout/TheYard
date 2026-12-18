using System.Text.Json;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Five faults of the Sun 11/29 07:30 card, each held by its own lines from that card or the files it read: the OnBoard
/// call's must-answers matched by its attendee's domain and the tracker's company (CalendarCall, TodayCardSource.MustAnswers),
/// a no-link STOP only on a call (CalendarWeek.Calls), the reply drafts under their own heading, dated, answered and folded
/// (TodayDrafts, ReplySender), a job board's name off a hiring-signal company (HiringSignal.Surges), and a lane's pasted
/// DONE-note block kept off Left for you (TodayParts.Left). The Timon event's description is not on record; the one here is
/// written so the old reader listed the event, as the card did. Everything else is copied as the card or the file had it.
/// </summary>
public sealed class TodayCard1129Tests
{
    private static readonly DateTime Sunday = new(2026, 11, 29, 7, 30, 0);

    // Count 3951 as the tracker holds it: his own reply to Emily O'Connell, 17:04 CST 11/28 (TID 23:05Z).
    private static readonly string[] Count3951 = ["3951", "Emily O'Connell", "OnBoard", "Email", "11/28/2026", "eoconnell@onboardmeetings.com",
        "Email sent: booking reply with 90-day page. Sent 5:04 PM CST 11/28 from WickedAwsome's Chrome on Steve's 'Send it', Gmail message 1a224670773f5748 in thread 1a20eed30efbfce7. [TID:20261128-230500Z-chat1128-onboard-booking-reply]"];

    // Count 3872, trimmed: his 7:34 AM send to Megan Coleman, logged at 08:12 (TID 14:12Z), before her 7:45 AM answer to it.
    private static readonly string[] Count3872 = ["3872", "Megan Coleman", "Avance Consulting", "Email", "11/24/2026", "megan.coleman@avanceservices.com",
        "EMAIL SENT 7:34 AM CST 11/24 from Steve's Gmail (stevenstout11@gmail.com), found by the 08:00 records run's Sent reconciliation. [TID:20261124-141219Z-bookkeeping-sentrecon]"];

    private const string Onboard = "> RULES FIRST\n\n# NOTES-ONBOARD.md - OnBoard (Passageways, Inc.), Principal Software Engineer - AI\n\n## Must-answers (RULE 71), none in writing yet\nrange and what sets it; remote/in-person and travel; who decides; next rounds and who sits in them.\n";

    private static readonly List<(string, string)> Notes = [("NOTES-OGLETREE.md", "# Ogletree\n"), ("NOTES-ONBOARD.md", Onboard), ("NOTES-MAPLARGE.md", "# MapLarge\nUNANSWERED IN WRITING: the range\n")];

    private const string EmilyCall = "Tue 12/1 11:30 AM Central, Steven Stout and Emily O’Connell: https://teams.microsoft.com/meet/2927389725221665?p=cAIJFsuk0TAiQ2xcBS (Google Calendar)";

    [Fact]
    public void The_OnBoard_call_finds_NOTES_ONBOARD_by_its_attendee_s_domain_and_by_the_tracker_s_company()
    {
        Assert.StartsWith("Must-answers: no NOTES file", TodayCardSource.MustAnswers(EmilyCall, Notes), StringComparison.Ordinal);
        Assert.Equal("Must-answers: NOTES-ONBOARD.md holds no UNANSWERED IN WRITING card; read it before the call.",
            TodayCardSource.MustAnswers(EmilyCall, Notes, ["eoconnell@onboardmeetings.com"], []));
        // The thread's company: an address whose domain names nothing, on a tracker row that says MapLarge.
        string[] kelli = ["3100", "Kelli Ray", "MapLarge", "Email", "10/7/2026", "kelli@talentfirm.io", "INBOUND"];
        Assert.Equal("Must-answers: UNANSWERED IN WRITING: the range (NOTES-MAPLARGE.md)",
            TodayCardSource.MustAnswers("Tue 10/13 10:00 AM Central, Steven Stout and Kelli Ray: zoom (Google Calendar)", Notes, ["kelli@talentfirm.io"], [kelli]));
        // A personal address names no company.
        Assert.StartsWith("Must-answers: no NOTES file", TodayCardSource.MustAnswers("Coffee chat: zoom", Notes, ["onboard.fan@gmail.com"], []), StringComparison.Ordinal);
    }

    [Fact]
    public void The_calendar_keeps_who_else_is_on_the_event_and_a_STOP_is_only_for_a_call()
    {
        using var events = JsonDocument.Parse("""
            {"items":[
              {"summary":"Check in with Timon Feldmann (LinkedIn) - offer to trade leads","description":"LinkedIn chat with Timon Feldmann, a recruiter: offer to trade leads.","start":{"dateTime":"2026-12-01T15:00:00Z"},"organizer":{"email":"stevenstout11@gmail.com","self":true}},
              {"summary":"Steven Stout and Emily O’Connell","description":"Event Name Recruiter Teams Video Interview: Onboard","start":{"dateTime":"2026-12-01T17:30:00Z"},"organizer":{"email":"eoconnell@onboardmeetings.com"},
               "attendees":[{"email":"eoconnell@onboardmeetings.com","organizer":true},{"email":"stevenstout11@gmail.com","self":true}],
               "conferenceData":{"entryPoints":[{"uri":"https://teams.microsoft.com/meet/2927389725221665?p=cAIJFsuk0TAiQ2xcBS"}]}},
              {"summary":"Chat with Dana","start":{"dateTime":"2026-12-01T19:00:00Z"},"attendees":[{"email":"dana@globex.com"},{"email":"stevenstout11@gmail.com","self":true}]},
              {"summary":"Phone screen, Initech","start":{"dateTime":"2026-12-01T20:00:00Z"}}
            ]}
            """);
        var calls = CalendarWeek.Calls(events.RootElement);

        Assert.Equal("Tue 12/1 9:00 AM Central, Check in with Timon Feldmann (LinkedIn) - offer to trade leads: not a call, so no join link is needed", calls[0].Line);
        Assert.Empty(calls[0].Attendees);
        Assert.Equal("Tue 12/1 11:30 AM Central, Steven Stout and Emily O’Connell: https://teams.microsoft.com/meet/2927389725221665?p=cAIJFsuk0TAiQ2xcBS", calls[1].Line);
        Assert.Equal(["eoconnell@onboardmeetings.com"], calls[1].Attendees);
        Assert.Equal("STOP: Tue 12/1 1:00 PM Central, Chat with Dana: no join link or number on the event", calls[2].Line);
        Assert.Equal("STOP: Tue 12/1 2:00 PM Central, Phone screen, Initech: no join link or number on the event", calls[3].Line);
    }

    // The MeridianLink event of Thu 12/10 as events.list answers it: a recruiter's own title with no hiring word, the Teams
    // link only in the description, and a timeZone field that disagrees with the dateTime's own offset.
    private const string BenNote = "Hi Steven, excited to catch up to discuss the Sr Software Engineering opportunity with an emphasis on AI initiatives during this call. Talk soon, Ben\n"
        + "________________________________________________________________________________\nMicrosoft Teams meeting\n"
        + "Join: https://teams.microsoft.com/meet/2829410613628668?p=RYTzM4ZjJ3ZMyvcQwh\nMeeting ID: 282 941 061 362 866 8\n"
        + "________________________________\nDial in by phone\n+1 408-889-1627,,660292962# United States, San Jose\nPhone conference ID: 660 292 962#\n"
        + "________________________________________________________________________________\n"
        + "CONFIDENTIALITY NOTICE: This email and any attachments are confidential and intended solely for the addressee. If you received it in error, notify the sender and delete it.";

    private static string Meridian(bool people)
    {
        var item = new Dictionary<string, object>
        {
            ["summary"] = "Meet w/ Ben @Meridianlink - Sr Software Engineering - Team Lead",
            ["description"] = BenNote,
            ["start"] = new { dateTime = "2026-12-10T12:00:00-06:00", timeZone = "America/Los_Angeles" },
            ["end"] = new { dateTime = "2026-12-10T12:30:00-06:00", timeZone = "America/Los_Angeles" },
        };
        if (people)
        {
            item["organizer"] = new { email = "ben.nagrani@meridianlink.com", displayName = "Ben Nagrani" };
            item["attendees"] = new object[]
            {
                new { email = "stevenstout11@gmail.com", self = true, responseStatus = "accepted" },
                new { email = "ben.nagrani@meridianlink.com", displayName = "Ben Nagrani", organizer = true, responseStatus = "accepted" },
            };
        }
        return JsonSerializer.Serialize(item);
    }

    [Fact]
    public void A_recruiter_s_own_invite_with_no_hiring_word_is_a_call_because_a_person_from_a_company_is_on_it()
    {
        const string drew = """{"summary":"DREW!!!!","start":{"date":"2026-12-13"},"end":{"date":"2026-12-14"},"organizer":{"email":"stevenstout11@gmail.com","self":true}}""";
        using var events = JsonDocument.Parse("{\"items\":[" + Meridian(people: true) + "," + drew + "]}");
        var calls = CalendarWeek.Calls(events.RootElement);

        var call = Assert.Single(calls);
        Assert.Equal("Thu 12/10 12:00 PM Central, Meet w/ Ben @Meridianlink - Sr Software Engineering - Team Lead: https://teams.microsoft.com/meet/2829410613628668?p=RYTzM4ZjJ3ZMyvcQwh", call.Line);
        Assert.StartsWith("Thu 12/10 12:00 PM Central, ", call.Line, StringComparison.Ordinal);
        Assert.DoesNotContain(" 10:00 AM", call.Line, StringComparison.Ordinal); // the Los_Angeles timeZone field read as the wall clock
        Assert.DoesNotContain(" 2:00 PM", call.Line, StringComparison.Ordinal);  // the offset counted twice
        Assert.DoesNotContain("STOP", call.Line, StringComparison.Ordinal);
        Assert.Equal(["ben.nagrani@meridianlink.com"], call.Attendees);

        // The same event with nobody else on it and no hiring word is no call: the fix is not "print everything".
        using var alone = JsonDocument.Parse("{\"items\":[" + Meridian(people: false) + "]}");
        Assert.Empty(CalendarWeek.Calls(alone.RootElement));
    }

    private const string Reads = "## Rejection reads\n\n"
        + "- REPLY DRAFT 2026-11-12 13:45: ADEDIRAN SUNDAY ADEKUNLE <adediransundayadekunle.ecs@gmail.com>, \"Re: Re: Re: Steven, open to a fully remote Staff .NET Engineering role?\": dry run, the draft is in the DONE note\n"
        + "- REPLY DRAFT 2026-11-16 05:59: ZipRecruiter <seekerteam@ziprecruiter.com>, \"Got the job? Share your win 🎉\": dry run, the draft is in the DONE note\n"
        + "- ENGAGE1120 MEASURE (idea 5 first run, 10:0x CST 11/20): comments posted 0, DMs sent 0, replies 0.\n"
        + "- REPLY DRAFT 2026-11-23 04:11: Phil @ ZipRecruiter <phil@ziprecruiter.com>, \"STEVEN, I think this job might be right for you!\": a draft waits in that Gmail thread for your send\n"
        + "- REPLY DRAFT 2026-11-23 12:28: Vamsi Paidikonda <vamsi.paidikonda@avanceservices.com>, \"Job Opportunity - Senior AWS Principal Developer Position at Remote\": a draft waits in that Gmail thread for your send\n"
        + "- REPLY DRAFT 2026-11-24 07:45: megan.coleman@avanceservices.com, \"Re: Exciting opportunity in Adrian | Technical Release Manager\": a draft waits in that Gmail thread for your send\n"
        + "- REPLY DRAFT 2026-11-25 08:51: Emily O'Connell <eoconnell@onboardmeetings.com>, \"Re: Onboard: Principal Software Engineer - AI Interview Request\": a draft waits in that Gmail thread for your send\n"
        + "- REPLY DRAFT 2026-11-27 06:35: Aman Manethiya <aman.manethiya@crossinghurdles.com>, \"$70 Remote | Rust Architects & Backend Developers | Micro1\": a draft waits in that Gmail thread for your send\n"
        + "- REPLY DRAFT 2026-11-28 16:43: Emily O'Connell <eoconnell@onboardmeetings.com>, \"Steven Stout and Emily O’Connell\": a draft waits in that Gmail thread for your send\n";

    private static TodayInputs Card(string previous, string left = "") =>
        new(Sunday, null, "", new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(), "", left, "", "", "", null, "", previous, [])
        { Tracker = [Count3951, Count3872] };

    private static string Section(string card, string heading)
    {
        int at = card.IndexOf(heading + "\n", StringComparison.Ordinal);
        Assert.True(at >= 0, $"no {heading}");
        int next = card.IndexOf("\n## ", at + heading.Length, StringComparison.Ordinal);
        return next < 0 ? card[at..] : card[at..next];
    }

    [Fact]
    public void Reply_drafts_have_their_own_heading_and_an_old_answered_or_machine_one_is_not_listed()
    {
        string card = TodayCard.Render(Card(Reads));

        string drafts = Section(card, TodayDrafts.Heading);
        Assert.Contains("REPLY DRAFT 2026-11-23 12:28: Vamsi Paidikonda", drafts, StringComparison.Ordinal);
        Assert.Contains("REPLY DRAFT 2026-11-27 06:35: Aman Manethiya", drafts, StringComparison.Ordinal);
        Assert.Contains("REPLY DRAFT 2026-11-24 07:45: megan.coleman@avanceservices.com", drafts, StringComparison.Ordinal); // his send was 7:34, before it
        Assert.DoesNotContain("2026-11-12 13:45", card, StringComparison.Ordinal);          // older than 7 days
        Assert.DoesNotContain("seekerteam@ziprecruiter.com", card, StringComparison.Ordinal); // older, and a job board
        Assert.DoesNotContain("phil@ziprecruiter.com", card, StringComparison.Ordinal);       // a job board's marketing
        Assert.DoesNotContain("eoconnell@onboardmeetings.com", card, StringComparison.Ordinal); // his 17:04 send is later than both
        string reads = Section(card, TodayDraw.QuietReads);
        Assert.DoesNotContain("REPLY DRAFT", reads, StringComparison.Ordinal);
        Assert.Contains("ENGAGE1120 MEASURE", reads, StringComparison.Ordinal);
        Assert.True(card.IndexOf(TodayDrafts.Heading, StringComparison.Ordinal) < card.IndexOf(TodayDraw.QuietReads, StringComparison.Ordinal));

        // The next card reads this one back and lists the same drafts once, under the same heading.
        string again = TodayCard.Render(Card(card));
        Assert.Equal(drafts, Section(again, TodayDrafts.Heading));
    }

    [Fact]
    public void Over_the_cap_the_drafts_fold_to_a_count_and_the_newest_five_and_the_header_says_only_what_folded()
    {
        string many = string.Concat(Enumerable.Range(0, 9).Select(n => $"- REPLY DRAFT 2026-11-2{n % 7 + 2} 1{n}:00: Person {n} <person{n}@acme{n}.com>, \"Role {n}\": a draft waits in that Gmail thread for your send\n"));
        string longRead = "- Hooli, rejection 11/20: CRITICAL feedback ask, " + string.Join(' ', Enumerable.Repeat("word", 3200)) + "\n";
        string card = TodayCard.Render(Card("## Rejection reads\n\n" + longRead + many));

        string drafts = Section(card, TodayDrafts.Heading);
        Assert.Contains("- 9 reply drafts from the last 7 days; the newest 5 are below", drafts, StringComparison.Ordinal);
        Assert.Equal(5, drafts.Split('\n').Count(l => l.StartsWith(TodayDrafts.Prefix, StringComparison.Ordinal)));
        Assert.Contains("Person 6 <person6@acme6.com>", drafts, StringComparison.Ordinal);   // 11/28 16:00, the newest
        Assert.Contains("Person 2 <person2@acme2.com>", drafts, StringComparison.Ordinal);   // 11/24 12:00, the fifth newest
        Assert.DoesNotContain("Person 8 <", drafts, StringComparison.Ordinal);                // 11/23 18:00, written last but older
        Assert.Contains("the reply drafts folded to stay near the 15-minute cap", card, StringComparison.Ordinal);
        Assert.DoesNotContain("the held replies", card, StringComparison.Ordinal);           // there were none to fold
    }

    [Theory]
    [InlineData("seekerteam@ziprecruiter.com", "Got the job? Share your win 🎉")]
    [InlineData("phil@ziprecruiter.com", "STEVEN, I think this job might be right for you!")]
    [InlineData("linkedin@em.linkedin.com", "4 job search filters that give you an edge.")]
    [InlineData("systemmessage@paycomonline.com", "Password Reset Request")]
    [InlineData("scheduling@ats.rippling.com", "Please provide your interview availability - Work Truck Solutions, Inc.")]
    public void An_ATS_marketing_or_system_sender_gets_no_reply_draft(string address, string subject) =>
        Assert.NotNull(ReplySender.Of(address, subject));

    [Theory]
    [InlineData("eoconnell@onboardmeetings.com", "Steven Stout and Emily O’Connell")]
    [InlineData("rahul.chauhan1@pyramidci.com", "RE: RTR- Senior/Manager .NET Cloud Lead-EYJP00011432-Remote")]
    [InlineData("hit-reply@linkedin.com", "Message replied: 130-185k Remote Senior .NET Role - High Ownership!")]
    [InlineData("trevor.miller@worktrucksolutions.com", "Re: Please provide your interview availability - Work Truck Solutions, Inc.")]
    [InlineData("ralvine@teksystems.com", "Ryan Alvine (TEKsystems) Follow Up")]
    public void A_person_still_gets_a_reply_draft(string address, string subject) =>
        Assert.Null(ReplySender.Of(address, subject));

    [Fact]
    public void A_job_board_s_name_is_taken_off_the_company_before_its_seats_are_counted()
    {
        var surges = HiringSignal.Surges([
            ("Stone - Linkedin", "Senior Software Engineer"), ("Stone - Linkedin", "Staff Software Engineer"),
            ("Stone - LinkedIn", "Principal Architect"), ("Stone", "Software Engineer II"),
            ("Acme | Indeed", "Senior Software Engineer"), ("Acme", "Staff Software Engineer"), ("Acme via Glassdoor", "Principal Architect"),
        ]);
        Assert.Equal([("Stone", 4), ("Acme", 3)], surges);
    }

    // A closed lane's section of dispatch/LEFT-FOR-STEVE.md as it stood at 07:30 11/29, its pasted RESULTS block cut to three lines.
    private const string Fixes1128 = "## fixes1128-lanes, closed Sat 11/28 15:10 CST\n\n## LEFT FOR STEVE\n- none\n\n"
        + "```\nVersion landed: none (J: only; no TheYard code changed).\n"
        + "Tests: test_leaders 27 -> 48, test_leads_worklist 5 -> 11, all green with python3 -I; each new test red first but the one guard of the old order.\n"
        + "Left: none for Steve. Proposed: LEVELS misses \"SVP\" (J:\\dispatch\\proposed\\fixes1128-lanes-levels-svp.md, owner a planning session or triage).\n```\n\nSTOPPED: done\n\n"
        + "## homeface1127, closed Sat 11/28 20:20 CST\n\n## LEFT FOR STEVE\n1. **GitHub profile link (answer 15, approved by you 11/27 21:21).** One tap.\n\n```\nnot an item\n```\n";

    [Fact]
    public void Left_for_you_prints_a_lane_s_items_and_never_its_pasted_DONE_note_block()
    {
        var sections = TodayParts.Left(Fixes1128, Sunday);
        Assert.Empty(sections[0].Blocks);
        Assert.Equal(["1. **GitHub profile link (answer 15, approved by you 11/27 21:21).** One tap."], sections[1].Blocks);

        string left = Section(TodayCard.Render(Card("", Fixes1128)), "## Left for you by lanes that closed in the last 24 hours (dispatch/LEFT-FOR-STEVE.md)");
        Assert.DoesNotContain("```", left, StringComparison.Ordinal);
        Assert.DoesNotContain("Version landed", left, StringComparison.Ordinal);
        Assert.DoesNotContain("STOPPED", left, StringComparison.Ordinal);
        Assert.Contains("### homeface1127, closed Sat 11/28 20:20", left, StringComparison.Ordinal);
    }
}
