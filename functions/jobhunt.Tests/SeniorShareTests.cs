using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The senior third's card line (SeniorShare): the applications the tracker dated in the seven days through the day
/// before the card, the Senior-titled ones counted from the title each row names, printed as one line under the funnel
/// line on the morning card and free of the words W14 counts.
/// </summary>
public sealed class SeniorShareTests
{
    private static readonly DateOnly Yesterday = new(2026, 12, 10);

    private static string[] Row(int count, string day, string notes) => [count.ToString(System.Globalization.CultureInfo.InvariantCulture), "NA", "Acme", "Ashby", day, "", notes];

    private static readonly string[][] Tracker =
    [
        Row(1, "12/10/2026", "APPLICATION SUBMITTED by Claude (server6am, the 6 AM timer, WickedAwsome Chrome) 06:16 Central. Verified. Title as read: Senior Software Engineer. Page https://x"),
        Row(2, "12/9/2026", "APPLICATION SUBMITTED by Claude (server6am) 13:42 Central. Verified. Title as read: Principal Software Development Engineer - Workload. Page https://x"),
        Row(3, "12/8/2026", "APPLICATION SUBMITTED by Claude (unblock1208b, Steve at the Laptop) 08:03 Central. CONFIRMED ON THE PAGE. Sr Software Engineer II, https://x"),
        Row(4, "12/4/2026", "APPLICATION SUBMITTED by Claude (chat lane) ~07:44 CST from Steve's Laptop Chrome. Senior Manager, Engineering, Greenhouse 1, USA Remote."),
        Row(5, "12/3/2026", "APPLICATION SUBMITTED by Claude (server6am) 06:15 Central. Verified. Title as read: Senior Software Engineer. Page https://x"),
        Row(6, "12/11/2026", "APPLICATION SUBMITTED by Claude (server6am) 06:15 Central. Verified. Title as read: Senior Software Engineer. Page https://x"),
        Row(7, "12/10/2026", "REJECTION, generic: Senior Software Engineer, applied 12/9/2026 (Count 2)."),
        Row(8, "12/10/2026", "MESSAGE SENT 08:27 CST, answering his ask: gave the Sr. Software Engineer II posting, said Steve applied 12/8."),
        Row(9, "12/10/2026", "Communication was \"Direct careers site\". APPLICATION SUBMITTED by Claude. Title as read: Staff Software Engineer. Page https://x"),
    ];

    [Fact]
    public void The_line_counts_the_seven_days_through_yesterday_and_reads_each_row_s_title()
    {
        Assert.Equal("SENIOR SHARE: 2 of 5 applications in 7 days (target a third)", SeniorShare.Line(Tracker, Yesterday));
        Assert.Equal("SENIOR SHARE: 0 of 0 applications in 7 days (target a third)", SeniorShare.Line([], Yesterday));
    }

    [Theory]
    [InlineData("Verified. Title as read: Staff Software Engineer, Zo. Page https://x", "Staff Software Engineer, Zo")]
    [InlineData("Verified. Title: Lead Engineer.", "Lead Engineer")]
    [InlineData("Sent from the Laptop. Senior Software Engineer, Web Platform, Greenhouse 8350725.", "Senior Software Engineer, Web Platform, Greenhouse 8350725.")]
    [InlineData("Sent from the Laptop, nothing named.", "")]
    public void A_row_s_title_comes_from_its_title_words_else_the_first_sentence_naming_a_seat(string notes, string title) =>
        Assert.Equal(title, SeniorShare.Title(notes));

    [Fact]
    public async Task The_morning_card_prints_the_line_under_the_funnel_line_with_no_W14_words()
    {
        using var scratch = new Scratch();
        scratch.Write(MergePaths.Master, "Count,Person,Company,Communication,Date,Contact,Notes\n"
            + string.Concat(Tracker.Select(r => string.Join(',', r.Select(c => "\"" + c.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"")) + "\n")));
        var time = new NetworkFakes.FixedTime(new DateTimeOffset(2026, 12, 11, 13, 30, 0, TimeSpan.Zero));

        string card = TodayCard.Render(await new TodayCardSource(scratch.Store, new NoHttp(), time).ReadAsync(CancellationToken.None));

        Assert.Contains("\n\nSENIOR SHARE: 2 of 5 applications in 7 days (target a third)\n", card, StringComparison.Ordinal);
        Assert.True(card.IndexOf(FunnelWeek.Opening, StringComparison.Ordinal) < card.IndexOf(SeniorShare.Opening, StringComparison.Ordinal));
        Assert.DoesNotContain("queue it", SeniorShare.Line(Tracker, Yesterday), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("EMPTY RUN", SeniorShare.Line(Tracker, Yesterday), StringComparison.OrdinalIgnoreCase);
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no network in this test");
    }
}
