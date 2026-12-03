using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A row whose Communication is a sentence that opens with a channel word reaches the master as that channel word, the
/// whole sentence kept at the front of its Notes, so the Sheet mirror is not stopped behind it. The fixture is the OnBoard
/// booking reply that held the mirror at "STOPPED at 3951" from its 17:07 pass (J:\sheet-mirror\mirror.log); the names
/// and the address here are made up. A fix-&lt;Count&gt; file is held to the same rule: the 16 fix files of 11/30 that set
/// Counts 4019 to 4034 to "Record, not a send" held the mirror at 4019 from its 12:37 pass.
/// </summary>
public sealed class SheetChannelMergeTests
{
    private const string Booking = "Person,Company,Communication,Date,Phone/Email,Notes\r\n"
        + "Emily Example,OnBoard,Email sent: booking reply with 90-day page,11/28/2026,emily@onboard.example,Recruiter screen booked\r\n";

    private static List<IReadOnlyList<string>> Sheet(params string[][] rows)
    {
        var grid = new List<IReadOnlyList<string>> { new[] { "Count", "Person", "Company", "Communication", "Date", "Phone/Email", "Notes" } };
        for (int i = 0; i < rows.Length; i++)
        {
            grid.Add([(i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), .. rows[i][1..]]);
        }
        return grid;
    }

    [Fact]
    public async Task A_sentence_that_opens_with_a_channel_is_merged_as_the_channel_and_the_mirror_takes_the_row()
    {
        using var s = new Scratch();
        s.Master("3950,Mike Example,Balto,Email,11/28/2026,mike@balto.example,campaign send\r\n");
        s.Spool("20261128-230500Z-chat1128-onboard-booking-reply.csv", Booking);

        await s.RunAsync();

        List<string[]> rows = TrackerCsvText.Parse(s.Text(MergePaths.Master));
        string[] row = rows[^1];
        Assert.Equal("3951", row[0]);
        Assert.Equal("Email", row[3]);
        Assert.Equal("Email sent: booking reply with 90-day page. Recruiter screen booked [TID:20261128-230500Z-chat1128-onboard-booking-reply]", row[6]);
        Assert.Contains("Count 3951's Communication 'Email sent: booking reply with 90-day page' is written as 'Email'", s.Text(MergePaths.Log));

        var plan = SheetPlan.Plan(rows.Skip(1).ToList(), Sheet(rows[1]));
        Assert.Null(plan.Reason);
        Assert.Equal(["3951"], plan.Counts);
    }

    [Fact]
    public async Task A_cell_with_no_channel_to_read_is_merged_as_written_and_still_stops_the_mirror()
    {
        using var s = new Scratch();
        s.Master("3816,Ann Example,Acme,Email,11/20/2026,,x\r\n");
        s.Spool("20261120-115856Z-demo-post.csv", "Person,Company,Communication,Date,Phone/Email,Notes\r\n"
            + "Bo Example,Beta,,11/20/2026,,a post\r\n"
            + "Cy Example,Gamma,SENT by Steve 7:50 AM CDT,11/20/2026,,a reply\r\n");

        await s.RunAsync();

        List<string[]> rows = TrackerCsvText.Parse(s.Text(MergePaths.Master));
        Assert.Equal("", rows[2][3]);
        Assert.Equal("SENT by Steve 7:50 AM CDT", rows[3][3]);
        Assert.DoesNotContain("is written as", s.Text(MergePaths.Log));
        Assert.Contains("not a channel name", SheetPlan.Plan(rows.Skip(1).ToList(), Sheet(rows[1])).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_fix_file_whose_Communication_reads_no_channel_is_rejected_and_the_master_row_is_left_as_it_was()
    {
        using var s = new Scratch();
        s.Master("4018,Ann Example,Acme,Email,11/30/2026,,x\r\n4019,Sam Example,Beta,LinkedIn,11/30/2026,,invite [TID:t1]\r\n");
        s.Spool("fix-4019-plow1130-sam-example.csv", "4019,Sam Example,Beta,\"Record, not a send\",11/30/2026,,invite verified [TID:t1]\r\n");

        await s.RunAsync();

        Assert.True(s.Has("tracker-inbox/rejected/fix-4019-plow1130-sam-example.csv"));
        List<string[]> rows = TrackerCsvText.Parse(s.Text(MergePaths.Master));
        Assert.Equal(["4019", "Sam Example", "Beta", "LinkedIn", "11/30/2026", "", "invite [TID:t1]"], rows[2]);
        Assert.Contains("REJECTED fix-4019-plow1130-sam-example.csv: Communication 'Record, not a send' is not a channel name", s.Text(MergePaths.Log));
        Assert.Null(SheetPlan.Plan(rows.Skip(1).ToList(), Sheet(rows[1])).Reason);
    }

    [Fact]
    public async Task A_fix_file_whose_Communication_opens_with_a_channel_is_fixed_as_the_channel_and_the_mirror_takes_the_row()
    {
        using var s = new Scratch();
        s.Master("4018,Ann Example,Acme,Email,11/30/2026,,x\r\n4019,Sam Example,Beta,LinkedIn,11/30/2026,,invite [TID:t1]\r\n");
        s.Spool("fix-4019-plow1130-sam-example.csv", "4019,Sam Example,Beta,LinkedIn invite sent: verified on the page,11/30/2026,,invite\r\n");

        await s.RunAsync();

        List<string[]> rows = TrackerCsvText.Parse(s.Text(MergePaths.Master));
        Assert.Equal("LinkedIn", rows[2][3]);
        Assert.Equal("LinkedIn invite sent: verified on the page. invite [FIX:fix-4019-plow1130-sam-example] [TID:t1]", rows[2][6]);
        Assert.Contains("FIXED Count 4019 in place from fix-4019-plow1130-sam-example.csv; Communication 'LinkedIn invite sent: verified on the page' is written as 'LinkedIn'", s.Text(MergePaths.Log));
        Assert.Equal(["4019"], SheetPlan.Plan(rows.Skip(1).ToList(), Sheet(rows[1])).Counts);
    }

    [Fact]
    public async Task A_fix_file_that_keeps_the_rows_own_Communication_is_applied_as_given()
    {
        using var s = new Scratch();
        s.Master("3816,Cy Example,Gamma,SENT by Steve 7:50 AM CDT,11/20/2026,,a reply\r\n");
        s.Spool("fix-3816-lane-notes.csv", "3816,Cy Example,Gamma,SENT by Steve 7:50 AM CDT,11/20/2026,,\"a reply, answered\"\r\n");

        await s.RunAsync();

        string[] row = TrackerCsvText.Parse(s.Text(MergePaths.Master))[1];
        Assert.Equal("SENT by Steve 7:50 AM CDT", row[3]);
        Assert.Equal("a reply, answered [FIX:fix-3816-lane-notes]", row[6]);
        Assert.True(s.Has("tracker-inbox/merged/fix-3816-lane-notes.csv"));
    }

    [Theory]
    [InlineData("Email sent: booking reply with 90-day page", "Email")]
    [InlineData("Email received: ATS rejection", "Email")]
    [InlineData("Email received + reply DRAFTED (not sent)", "Email")]
    [InlineData("LinkedIn message sent to the hiring manager after the call", "LinkedIn")]
    [InlineData("Company Website application submitted: confirmation page", "Company Website")]
    [InlineData("Email", null)]
    [InlineData("LinkedIn connection invite w/ note", null)]
    [InlineData("SENT by Steve 7:50 AM CDT (msg 1a2b)", null)]
    [InlineData("Manager, Software Development", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_channel_a_sentence_opens_with_is_read_and_a_channel_name_is_left_alone(string? cell, string? channel) =>
        Assert.Equal(channel, TrackerChannel.ChannelOf(cell));
}
