using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The reply screen's checks, in order, each with its logged reason: a BLACKLIST.md row naming the address, the person
/// or the company; a verdict the tracker already holds (RED FLAG: RED, F3 DECLINED, CANDIDATE-PAID, 180 days), lifted by
/// a newer SCREEN-ALLOW row; and a first contact's flags, one point each, two to screen, never on a thread Steve wrote
/// in. Companies, people and addresses are invented.
/// </summary>
public sealed class ReplyScreenTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 16, 0, 0, TimeSpan.Zero);

    private const string List = """
        | Added | Person | Address | Company | Steve's words | Why |
        |---|---|---|---|---|---|
        | 2026-09-29 15:11 CDT | Vic Example | vic@quarryhire.test, phone 555-0100 | Quarry Hire LLC | "x" | y |
        | 2026-11-09 13:13 CST | ALL OF BRAMBLE PETS (company-wide; includes Bramble Vet) | any @bramblepets.test address | Bramble Pets | "x" | y |
        """;

    private static readonly string[][] Tracker =
    [
        ["3649", "Rae Blast", "Hurdle Works (Gigco)", "Email", "11/15/2026", "rae@hurdleworks.test", "INBOUND. RED FLAG: RED, 6 flags: a bulk blast"],
        ["3650", "Ana Cole", "Tidewater Systems", "Email", "11/20/2026", "ana@tidewater.test", "INBOUND, a call booked"],
        ["3651", "Firm Paid", "Polish Partners", "Email", "11/1/2026", "lee@polishpartners.test", "CANDIDATE-PAID resume rewrite, Count 3600"],
        ["3652", "Old Red", "Faded Co", "Email", "1/2/2026", "old@faded.test", "RED FLAG: RED, long ago"],
        ["3653", "Kai Nord", "Northwind Talent", "Email", "11/10/2026", "kai.nord@gmail.com", "F3 DECLINED Count 3500"],
        ["3654", "Kai Nord", "Northwind Talent", "Email", "11/20/2026", "kai.nord@gmail.com", "SCREEN-ALLOW: Steve wants this one back"],
    ];

    private static ScreenFiles Files(IReadOnlyList<SeenContact>? seen = null) => new(Blacklist.Read(List), Tracker, seen ?? []);

    private static ScreenMessage Msg(string address, string subject = "Hello", string text = "Do you have time this week?", string name = "", bool job = true, bool steve = false, params string[] labels) =>
        new(address, name, subject, text, At, job, steve, labels);

    [Theory]
    [InlineData("vic@quarryhire.test", "", "BLACKLISTED, no reply (blacklisted: 2026-09-29)")]
    [InlineData("someone@other.test", "Vic Example", "BLACKLISTED, no reply (blacklisted: 2026-09-29)")]
    [InlineData("pat@bramblepets.test", "", "BLACKLISTED, no reply (blacklisted: 2026-11-09)")]
    public void Check_1_the_blacklist_holds_an_address_a_person_or_a_company_on_any_thread(string address, string name, string reason)
    {
        var v = ReplyScreen.Judge(Msg(address, name: name, job: false), Files());
        Assert.Equal(("blacklist", reason), (v.Check, v.Reason));
    }

    [Theory]
    [InlineData("rae@hurdleworks.test", "red: carried from Count 3649")]
    [InlineData("new.person@hurdleworks.test", "red: carried from Count 3649")]
    [InlineData("lee@polishpartners.test", "red: carried from Count 3651")]
    public void Check_2_a_verdict_the_tracker_holds_on_the_address_or_the_company_is_carried(string address, string reason)
    {
        var v = ReplyScreen.Judge(Msg(address), Files());
        Assert.Equal(("carried", reason), (v.Check, v.Reason));
    }

    [Fact]
    public void Check_2_reads_180_days_and_a_newer_allow_row_lifts_it()
    {
        Assert.False(ReplyScreen.Judge(Msg("old@faded.test"), Files()).Screened);
        Assert.False(ReplyScreen.Judge(Msg("kai.nord@gmail.com", "Northwind Talent: a role"), Files()).Screened);
        var withoutAllow = new ScreenFiles(Blacklist.None, [.. Tracker.Where(r => r[0] != "3654")], []);
        Assert.Equal("red: carried from Count 3653", ReplyScreen.Judge(Msg("kai.nord@gmail.com"), withoutAllow).Reason);
    }

    [Fact]
    public void A_known_sender_with_a_call_on_the_tracker_passes()
    {
        var v = ReplyScreen.Judge(Msg("ana@tidewater.test", "Next steps"), Files());
        Assert.False(v.Screened);
        Assert.Empty(v.Flags);
        Assert.Equal("Tidewater Systems", v.Company);
    }

    [Fact]
    public void A_relay_s_address_is_no_one_s_so_a_verdict_on_another_person_behind_the_same_relay_is_not_carried()
    {
        string[][] tracker =
        [
            ["3758", "Sam Away", "Faraway Staffing", "LinkedIn", "11/17/2026", "invitations@linkedin.com notice", "RED FLAG: RED, 5 flags"],
            ["3760", "Ana Cole", "Tidewater Systems", "LinkedIn", "11/18/2026", "hit-reply@linkedin.com", "INBOUND, a call booked"],
            ["3761", "Lee Gone", "Gone Talent", "LinkedIn", "11/18/2026", "hit-reply@linkedin.com", "RED FLAG: RED, 6 flags"],
        ];
        var files = new ScreenFiles(Blacklist.None, tracker, []);
        var ana = ReplyScreen.Judge(Msg("hit-reply@linkedin.com", name: "Ana Cole via LinkedIn"), files);
        Assert.False(ana.Screened);
        Assert.Equal("Tidewater Systems", ana.Company);
        Assert.Equal("red: carried from Count 3761", ReplyScreen.Judge(Msg("hit-reply@linkedin.com", name: "Lee Gone"), files).Reason);
        Assert.Equal("", ReplyScreen.WorkKey("hit-reply@linkedin.com"));
        Assert.Equal((ReconnectGuards.RedFlagDays, ReconnectGuards.RedVerdict), (ReplyScreen.VerdictDays, ReplyScreen.RedVerdict));
    }

    public static TheoryData<string, ScreenMessage> OneFlag => new()
    {
        { "F1", Msg("jo.recruit@gmail.com", "Opportunity", "Hi Steve.\n\nJo\nSenior Recruiter, Brightline Staffing LLC") },
        { "F2", Msg("jo@brightline.test", labels: "SPAM") },
        { "F5", Msg("jo@brightline.test", "Quick step", "Please send the last 4 of your SSN and your date of birth to continue.") },
        { "G1", Msg("jo@brightline.test", "Project", "Our voice recording project pays 4 to 10 dollars an hour.") },
        { "G1", Msg("jo@brightline.test", "Project", "Join as an AI trainer, $25/hr.") },
    };

    [Fact]
    public void A_job_board_s_address_is_no_personal_address_so_it_is_no_F1()
    {
        var board = Msg("phil@ziprecruiter.com", "Jobs for you", "Apply today.\n\nZipRecruiter Inc.");
        Assert.Empty(ReplyScreen.Judge(board, Files()).Flags);
        Assert.NotEqual(FirstContact.Seen(Msg("hit-reply@linkedin.com", name: "Ana Cole")).Key, FirstContact.Seen(Msg("hit-reply@linkedin.com", name: "Lee Gone")).Key);
    }

    [Theory]
    [MemberData(nameof(OneFlag))]
    public void Check_3_one_flag_alone_passes_with_the_flag_for_the_drafter(string flag, ScreenMessage m)
    {
        var v = ReplyScreen.Judge(m, Files());
        Assert.False(v.Screened);
        Assert.Equal([flag], v.Flags);
    }

    [Fact]
    public void Check_3_the_same_subject_from_one_company_a_third_time_in_14_days_is_a_blast()
    {
        var m = Msg("jo@brightline.test", "Re: Paid study");
        var key = FirstContact.Seen(m);
        Assert.Equal(("brightline.test", "paid study"), (key.Key, key.Subject));
        Assert.Empty(ReplyScreen.Judge(m, Files([key with { At = At.AddDays(-3) }])).Flags);
        Assert.Equal(["G2"], ReplyScreen.Judge(m, Files([key with { At = At.AddDays(-3) }, key with { At = At.AddDays(-1) }])).Flags);
        Assert.Empty(ReplyScreen.Judge(m, Files([key with { At = At.AddDays(-30) }, key with { At = At.AddDays(-20) }])).Flags);
    }

    [Fact]
    public void Check_3_two_flags_screen_a_first_contact_and_never_a_thread_Steve_wrote_in()
    {
        var gig = Msg("jo.recruit@gmail.com", "Voice recording project", "Paid at $8 per hour.\n\nJo\nBrightline Staffing");
        var v = ReplyScreen.Judge(gig, Files());
        Assert.Equal(("first contact", "red: first contact F1 G1"), (v.Check, v.Reason));
        Assert.False(ReplyScreen.Judge(gig with { SteveWrote = true }, Files()).Screened);
        Assert.False(ReplyScreen.Judge(gig with { JobThread = false }, Files()).Screened);
    }

    [Fact]
    public void An_identity_ask_from_a_known_firm_that_names_a_role_is_no_flag_and_is_drafted()
    {
        var v = ReplyScreen.Judge(Msg("ana@tidewater.test", "Senior Software Engineer", "Before we submit you, please complete the ID.me check and send your date of birth."), Files());
        Assert.False(v.Screened);
        Assert.Empty(v.Flags);
    }

    [Theory]
    [InlineData("Pay is $45/hr", 45)]
    [InlineData("$20 - $28 per hour", 28)]
    [InlineData("4 to 10 dollars an hour", 10)]
    [InlineData("a $180,000 base", null)]
    public void The_hourly_figure_read_is_the_highest_one_named(string text, int? figure) =>
        Assert.Equal(figure, FirstContact.Hourly(text) is { } d ? (int)d : null);

    [Fact]
    public void The_switch_is_on_only_when_it_says_on()
    {
        Assert.Equal("shadow", ReplyScreen.Mode(null));
        Assert.Equal("shadow", ReplyScreen.Mode("off"));
        Assert.Equal("on", ReplyScreen.Mode(" On "));
    }

    [Fact]
    public void The_card_line_names_each_company_and_reason_once_with_its_count()
    {
        string file = "2026-11-30 10:00\tm1\ta@x.test\tHurdle Works\tcarried\tred: carried from Count 3649\tarchived\n"
            + "2026-11-30 10:05\tm2\tb@x.test\tHurdle Works\tcarried\tred: carried from Count 3649\tarchived\n"
            + "2026-11-30 11:00\tm3\tc@y.test\tQuarry Hire LLC\tblacklist\tBLACKLISTED, no reply (blacklisted: 2026-09-29)\tarchived\n";
        Assert.Equal("Screened out (3): Hurdle Works red: carried from Count 3649 (x2), Quarry Hire LLC BLACKLISTED, no reply (blacklisted: 2026-09-29)", TodayScreened.Line(file));
        Assert.Null(TodayScreened.Line(""));
        Assert.Equal(ReplyScreen.ScreenedPath(new DateOnly(2026, 11, 30)), TodayScreened.Path(new DateOnly(2026, 11, 30)));
    }
}
