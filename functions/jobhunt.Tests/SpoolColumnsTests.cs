using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A spool file whose header names its columns merges each field into its own tracker column; a file with the tracker's
/// own header, or none, merges by position exactly as it always has. Every name and company here is invented.
/// </summary>
public sealed class SpoolColumnsTests
{
    [Fact]
    public async Task The_two_reply_lane_shapes_merge_with_every_field_in_its_own_column()
    {
        using var s = new Scratch();
        s.Master("3788,NA,LinkedIn post,LinkedIn,11/19/2026,,x\r\n");
        s.Spool("20261119-142600Z-replies1119-closes.csv", TrackerMergerTests.Closes);
        s.Spool("20261119-145100Z-replies1119-realmanage.csv", TrackerMergerTests.RealManage);

        await s.RunAsync();

        List<string[]> rows = TrackerCsvText.Parse(s.Text(MergePaths.Master));
        Assert.Equal(4, rows.Count);
        Assert.Equal(
            new[]
            {
                "3789", "Dana Whitlow", "Larkspur Consulting", "Email", "11/19/2026", "",
                "Stamp: 20261119-142524Z; Lane: replies1119; Subject: RTR- Senior .NET Cloud Lead; RefCode: q7zk2m; Verified: SENT verified in Gmail Sent 14:25:24Z [TID:20261119-142600Z-replies1119-closes]",
            },
            rows[2]);
        Assert.Equal(
            new[]
            {
                "3790", "Corin Vale", "Fenwick Property Group", "Application", "11/19/2026", "",
                "PAYCOM APPLICATION 4471023; Stamp: 20261119-145100Z; Lane: replies1119 [TID:20261119-145100Z-replies1119-realmanage]",
            },
            rows[3]);
    }

    [Fact]
    public async Task Columns_named_in_any_order_land_in_the_trackers_order()
    {
        using var s = new Scratch();
        s.Master("5,Ann,Acme,Email,10/1/2026,,x\r\n");
        s.Spool("20261120-150000Z-lane-o.csv", "Notes,Email,Date,Communication,Company,Person\r\nmet at the fair,lee@oakhaven.test,11/20/2026,Phone,Oakhaven,Lee Marsh\r\n");

        await s.RunAsync();

        Assert.Equal(
            new[] { "6", "Lee Marsh", "Oakhaven", "Phone", "11/20/2026", "lee@oakhaven.test", "met at the fair [TID:20261120-150000Z-lane-o]" },
            TrackerCsvText.Parse(s.Text(MergePaths.Master))[2]);
    }

    [Fact]
    public async Task A_named_row_with_no_Date_and_no_Stamp_to_read_one_from_is_refused_and_the_master_is_untouched()
    {
        using var s = new Scratch();
        s.Master("5,Ann,Acme,Email,10/1/2026,,x\r\n");
        s.Spool("20261120-150100Z-lane-d.csv", "Person,Company,Channel,Notes\r\nTess Arden,Quarry Labs,Email,no day on this row\r\n");
        byte[] before = s.Bytes(MergePaths.Master);

        await s.RunAsync();

        Assert.Equal(before, s.Bytes(MergePaths.Master));
        Assert.True(s.Has("tracker-inbox/rejected/20261120-150100Z-lane-d.csv"));
        Assert.Contains("REJECTED 20261120-150100Z-lane-d.csv: row 1 has no Date and no Stamp (yyyyMMdd-HHmmssZ) to read the day from", s.Text(MergePaths.Log));
    }

    /// <summary>ParityTests' comma, seven-column and header-only spools, and one with the tracker's own header, as the merger has always written them.</summary>
    [Fact]
    public async Task A_file_with_the_trackers_own_header_or_none_merges_byte_for_byte_as_before()
    {
        using var s = new Scratch();
        s.Master("5,Ann,Acme,Email,10/1/2026,,x\r\n");
        s.Spool("20261022-150000Z-parity-a.csv", "Person,Company,Communication,Date,Phone/Email,Notes\r\nParity A,\"Comma, Inc\",Email,10/22/2026,a@x.com,\"quote \"\"q\"\" and\r\na new line\"\r\n");
        s.Spool("20261022-150100Z-parity-b.csv", "999,Parity B,Beta,LinkedIn,10/22/2026,,seven columns\r\nParity C,Gamma,Phone,10/22/2026,,\r\n");
        s.Spool("20261022-150200Z-parity-empty.csv", "Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        s.Spool("20261022-150300Z-parity-own.csv", Scratch.Header + "\r\n41,Parity D,Delta,Email,10/22/2026,d@x.com,own header,spare\r\nParity E,Echo,Email,10/22/2026,,six under seven\r\n");

        await s.RunAsync();

        Assert.Equal(
            Scratch.Header + "\r\n5,Ann,Acme,Email,10/1/2026,,x\r\n"
            + "6,Parity A,\"Comma, Inc\",Email,10/22/2026,a@x.com,\"quote \"\"q\"\" and\r\na new line [TID:20261022-150000Z-parity-a]\"\r\n"
            + "7,Parity B,Beta,LinkedIn,10/22/2026,,seven columns [TID:20261022-150100Z-parity-b]\r\n"
            + "8,Parity C,Gamma,Phone,10/22/2026,,[TID:20261022-150100Z-parity-b]\r\n"
            + "9,Parity D,Delta,Email,10/22/2026,d@x.com,own header [TID:20261022-150300Z-parity-own]\r\n"
            + "10,Parity E,Echo,Email,10/22/2026,,six under seven [TID:20261022-150300Z-parity-own]\r\n",
            s.Text(MergePaths.Master));
        Assert.True(s.Has("tracker-inbox/rejected-logged/20261022-150200Z-parity-empty.csv"));
    }

    [Fact]
    public void The_trackers_own_header_and_a_header_with_no_Company_are_read_by_position()
    {
        Assert.Null(SpoolColumns.Of(Scratch.Header.Split(',')));
        Assert.Null(SpoolColumns.Of(["Person", "Company", "Communication", "Date", "Phone/Email", "Notes"]));
        Assert.Null(SpoolColumns.Of(["Stamp", "Lane", "Person", "Channel", "Notes"]));
        Assert.Null(SpoolColumns.Of(["Dana Whitlow", "Larkspur Consulting", "Email", "11/19/2026", "", ""]));
        Assert.NotNull(SpoolColumns.Of(["Person", "Company", "Where"]));
    }

    [Fact]
    public void A_stamp_after_midnight_UTC_is_the_Central_day_before_and_anything_else_is_no_day()
    {
        Assert.Equal("11/19/2026", SpoolColumns.Day("20261120-030000Z"));
        Assert.Equal("11/20/2026", SpoolColumns.Day("20261120-070000Z"));
        Assert.Null(SpoolColumns.Day("2026-11-20"));
        Assert.Null(SpoolColumns.Day(""));
    }

    [Fact]
    public void A_header_of_two_header_words_is_still_dropped_and_its_unnamed_cells_are_carried_by_place()
    {
        SpoolColumns columns = SpoolColumns.Of(["Person", "Company", "", "Stamp"])!;

        string[]? cells = columns.Read(["Ivo Brandt", "Kestrel Works", "met twice", "20261121-160000Z", "spare"], out string? refused);

        Assert.Null(refused);
        Assert.Equal(new[] { "Ivo Brandt", "Kestrel Works", "", "11/21/2026", "", "Column 3: met twice; Stamp: 20261121-160000Z; Column 5: spare" }, cells);
        Assert.True(columns.IsEmpty(["", " ", "only a note", "20261121-160000Z"]));
    }
}
