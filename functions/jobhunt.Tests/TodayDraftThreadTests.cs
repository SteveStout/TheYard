using JobHunt.Domain.Features.Card;
using JobHunt.Infrastructure.Features.Card;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A LinkedIn reply draft leaves the card and the list kept beside it once the 6 AM network read shows Steve wrote in that
/// person's thread after the message the draft answers: the 12/17 card still listed Aashishh, Ben Baker and Lauren, each
/// already answered by hand on LinkedIn, because no tracker row records a hand reply there.
/// </summary>
public sealed class TodayDraftThreadTests
{
    private static readonly DateTime Thursday1217 = new(2026, 12, 17, 7, 30, 0);

    // Three lines of inbox-pass/reply-drafts/card-list.md as the 12/17 card kept them, trimmed after the subject.
    private const string Aashishh = "- REPLY DRAFT 2026-12-10 22:55: Aashishh Bhangalay <messaging-digest-noreply@linkedin.com>, \"Aashishh just messaged you\": offers a referral; the reply text is ready";
    private const string BenBaker = "- REPLY DRAFT 2026-12-10 09:05: Ben Baker, AAMS\u2122 <messaging-digest-noreply@linkedin.com>, \"Ben just messaged you\": the reply text is ready for LinkedIn";
    private const string Lauren = "- REPLY DRAFT 2026-12-15 10:34: Lauren Crews (Zingrich), CPA <messaging-digest-noreply@linkedin.com>, \"Lauren just messaged you\": draft confirms the call";
    private const string Kegan = "- REPLY DRAFT 2026-12-16 11:05: Kegan Smith <hit-reply@linkedin.com>, \"Message replied: Sr. Software Engineer\": the reply text is ready for LinkedIn";
    private const string Email = "- REPLY DRAFT 2026-12-16 09:00: Ann Lee <ann@acme.com>, \"Re: the role\": the reply text is ready";

    // Rows of networklog/linkedin-inbox/*.tsv as the 6 AM program wrote them (12/11 to 12/18), cut to their cells.
    private const string Head = "Person\tCompany\tProfileUrl\tThreadId\tLastInbound\tLastOutbound\tFirstTwoWay\n";
    private const string Read1211 = Head
        + "Aashishh Bhangalay\tAxon Vision\thttps://x/a\t2-a\t2026-12-11T07:58:00-06:00\t2026-12-11T08:28:00-06:00\t2026-12-10T22:39:00-06:00\n"
        + "Ben Baker\t\thttps://x/b\t2-b\t2026-12-11T11:21:00-06:00\t2026-12-11T06:56:00-06:00\t\n";
    private const string Read1215 = Head
        + "Lauren Crews (Zingrich)\t\thttps://x/l\t2-l\t2026-12-14T06:29:00-06:00\t2026-12-14T06:29:00-06:00\t\n";
    private const string Read1216 = Head
        + "Lauren Crews (Zingrich)\t\thttps://x/l\t2-l\t2026-12-15T10:13:00-06:00\t2026-12-15T14:29:00-06:00\t\n";

    private static TodayInputs Card(IReadOnlyList<string> threads) =>
        new(Thursday1217, "q", "", new Dictionary<string, string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal),
            new Dictionary<string, string>(StringComparer.Ordinal), "", "", "", "", "", null, "", "",
            [])
        {
            Listed = string.Join("\n", "## Reply drafts", "", Aashishh, BenBaker, Lauren, Kegan, Email) + "\n",
            LinkedInThreads = threads,
        };

    [Fact]
    public void A_LinkedIn_draft_Steve_answered_after_it_leaves_the_card_and_the_kept_list()
    {
        string kept = TodayDrafts.Kept(Card([Read1211, Read1215, Read1216]));
        string card = TodayCard.Render(Card([Read1211, Read1215, Read1216]));

        foreach (string gone in new[] { Aashishh, BenBaker, Lauren })
        {
            Assert.DoesNotContain(gone, kept, StringComparison.Ordinal);
            Assert.DoesNotContain(gone, card, StringComparison.Ordinal);
        }
        // Kegan's thread is not in any read, and an email draft is the tracker's to clear: both stay.
        Assert.Contains(Kegan, kept, StringComparison.Ordinal);
        Assert.Contains(Email, kept, StringComparison.Ordinal);
    }

    [Fact]
    public void A_message_of_Steves_before_the_draft_overtakes_nothing_and_no_read_changes_nothing()
    {
        // Lauren's 12/14 06:29 outbound is before the 12/15 10:34 message the draft answers.
        Assert.Contains(Lauren, TodayDrafts.Kept(Card([Read1215])), StringComparison.Ordinal);
        string none = TodayDrafts.Kept(Card([]));
        foreach (string line in new[] { Aashishh, BenBaker, Lauren, Kegan, Email })
        {
            Assert.Contains(line, none, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_newest_outbound_a_person_wins_and_a_name_matches_only_as_a_whole_name()
    {
        var last = TodayThreads.LastOutbound([Read1215, Read1216, Head + "Ben\t\tx\t2-z\t\t2026-12-17T08:00:00-06:00\t\n", "not a read\n"]);

        Assert.Equal(new DateTime(2026, 12, 15, 14, 29, 0), last["lauren crews (zingrich)"]);
        var ben = TodayDrafts.Read(BenBaker)!;
        Assert.False(TodayThreads.AnsweredAfter(ben, last), "\"Ben\" is not Ben Baker");
        Assert.True(TodayThreads.AnsweredAfter(TodayDrafts.Read(Lauren)!, last));
        Assert.False(TodayThreads.AnsweredAfter(TodayDrafts.Read(Email)!, TodayThreads.LastOutbound([Head + "Ann Lee\t\tx\t2-y\t\t2026-12-17T08:00:00-06:00\t\n"])),
            "an email draft is never cleared by a LinkedIn thread");
    }

    // Two lines lanes wrote by hand on 12/10 and 12/15: a minute written "5x", and no address but ", LinkedIn:".
    private const string AashishhByHand = "- REPLY DRAFT 2026-12-10 22:5x: Aashishh Bhangalay <messaging-digest-noreply@linkedin.com>, \"Aashishh just messaged you\": offers a referral";
    private const string LaurenByHand = "- REPLY DRAFT 2026-12-15 10:34: Lauren Crews (Zingrich), CPA, LinkedIn: she proposed 12/22 10am call; draft confirms it";

    [Fact]
    public void A_hand_written_LinkedIn_line_is_read_loosely_and_an_unknown_minute_is_the_hour_s_last()
    {
        var inputs = Card([Read1211, Read1216]) with { };
        string kept = TodayDrafts.Kept(inputs with { Listed = "## Reply drafts\n\n" + AashishhByHand + "\n" + LaurenByHand + "\n" });

        Assert.DoesNotContain("Aashishh", kept, StringComparison.Ordinal);
        Assert.DoesNotContain("12/22 10am", kept, StringComparison.Ordinal);
        // 22:5x reads as 22:59: a message of his at 22:58 that night answers nothing.
        string late = Head + "Aashishh Bhangalay\t\tx\t2-a\t\t2026-12-10T22:58:00-06:00\t\n";
        Assert.Contains(AashishhByHand, TodayDrafts.Kept(inputs with { Listed = "## Reply drafts\n\n" + AashishhByHand + "\n", LinkedInThreads = [late] }), StringComparison.Ordinal);
        // A hand line that names no LinkedIn is never read loosely.
        Assert.False(TodayThreads.AnsweredLoose("- REPLY DRAFT 2026-12-15 10:34: Lauren Crews (Zingrich), CPA, email: x", TodayThreads.LastOutbound([Read1216])));
    }

    [Fact]
    public async Task The_card_source_reads_every_conversation_read_in_both_folders()
    {
        using var scratch = new Scratch();
        scratch.Write("networklog/linkedin-inbox/20261218-124128Z-server6am.tsv", Read1216);
        scratch.Write("networklog/linkedin-inbox/done/20261211-124908Z-server6am.tsv", Read1211);
        scratch.Write("networklog/linkedin-inbox/last-read.txt", "not a read");
        var source = new TodayCardSource(scratch.Store, new NoHttp(), new NetworkFakes.FixedTime(new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.Zero)));

        var inputs = await source.ReadAsync(CancellationToken.None);

        Assert.Equal(2, inputs.LinkedInThreads.Count);
        Assert.Contains("aashishh bhangalay", TodayThreads.LastOutbound(inputs.LinkedInThreads).Keys);
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no network in this test");
    }
}
