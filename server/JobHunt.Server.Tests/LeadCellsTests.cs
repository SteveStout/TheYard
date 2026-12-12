namespace JobHunt.Server.Tests;

/// <summary>
/// From the leads lane's rewrite of 12/6 23:05 every LEADS.md line read "1. score 9, why ... (no band, received see
/// scored.tsv) link", with no cells, so the lead reader matched none of them: the leads scored 8 or more fed the apply
/// worklist nothing for days, and no note or card said so. A LEADS.md whose numbered lines all go unread is now one
/// left-out line in the apply lane's DONE note and on the card's apply line; the reader itself still needs the company
/// and the role, because the worklist row and the one-application-a-company gate read both.
/// </summary>
public sealed class LeadCellsTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(Morning.At.UtcDateTime);

    private const string NoCells =
        "# LEADS, ranked best first (rewritten 2026-12-07 22:52 Central)\n\n"
        + "1. score 9, Fully remote C# architect role in payments, matches his .NET architect target. (no band, received see scored.tsv) https://www.linkedin.com/jobs/view/4482125043/\n"
        + "2. score 8, Remote senior .NET Partner API role at an insurer; direct stack match. (no band, received see scored.tsv) https://www.linkedin.com/jobs/view/4481235730/\n";

    private const string Unread = "2 numbered lines, 0 read (no pipe cells)";

    [Fact]
    public void Numbered_lines_with_no_cells_give_the_one_line()
    {
        Assert.Equal(new Dropped(ApplyBoards.LeadsFile, Unread), ApplyBoards.Unread(NoCells));
        Assert.Empty(ApplyBoards.Scored(Fixture.Read("scored.tsv"), NoCells, new DateOnly(2026, 11, 2)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("# LEADS, ranked best first\n\nnone ranked this run\n")]
    public void A_file_with_no_numbered_line_gives_none(string leads)
    {
        Assert.Null(ApplyBoards.Unread(leads));
    }

    [Fact]
    public void The_shape_the_reader_takes_gives_none()
    {
        Assert.Null(ApplyBoards.Unread(Fixture.Read("leads.md")));
    }

    [Fact]
    public void Cells_in_another_shape_are_named_as_that()
    {
        Dropped? unread = ApplyBoards.Unread("1. Acme | Staff Engineer | remote | https://jobs.lever.co/acme/1 | fits\n");
        Assert.Equal("1 numbered lines, 0 read (not the Company, Role, ..., link shape)", unread?.Reason);
    }

    [Fact]
    public void A_line_the_reader_takes_keeps_the_file_off_the_left_out_list_even_beside_unread_ones()
    {
        string leads = NoCells + "3. Steneral Consulting | Domain Architect | remote | no band | received 2026-10-23 | 9: fits. | https://www.linkedin.com/jobs/view/4482125043/\n";
        Assert.Null(ApplyBoards.Unread(leads));
    }

    [Fact]
    public async Task The_apply_worklist_leaves_out_an_unread_leads_file_by_name()
    {
        Worklist list = await ApplyAsync(NoCells);
        Assert.Contains(new Dropped(ApplyBoards.LeadsFile, Unread), list.Dropped);
    }

    [Fact]
    public async Task The_apply_worklist_names_no_leads_file_when_its_lines_read()
    {
        Worklist list = await ApplyAsync(Fixture.Read("leads.md"));
        Assert.DoesNotContain(list.Dropped, dropped => dropped.What == ApplyBoards.LeadsFile);
    }

    [Fact]
    public void The_done_note_and_the_card_s_apply_line_say_it_in_one_line()
    {
        LaneReport report = Report(Lane.Apply, dry: false, [new Dropped("Acme, Staff Engineer", "one application a company a morning"), new Dropped(ApplyBoards.LeadsFile, Unread)]);
        Assert.Contains($"- LEADS.md: {Unread}\n", DoneNote.Render(report).ReplaceLineEndings("\n"), StringComparison.Ordinal);
        string apply = Assert.Single(RunCard.Render(Today, false, [report], []).Split('\n'), line => line.StartsWith("apply:", StringComparison.Ordinal));
        Assert.EndsWith($", 2 left out, LEADS.md: {Unread}", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("|", apply, StringComparison.Ordinal);
    }

    [Fact]
    public void A_dry_card_says_it_too_and_a_clean_file_adds_nothing()
    {
        Assert.Contains($"LEADS.md: {Unread}", RunCard.Render(Today, true, [Report(Lane.Apply, dry: true, [new Dropped(ApplyBoards.LeadsFile, Unread)])], []), StringComparison.Ordinal);
        Assert.DoesNotContain("LEADS.md", RunCard.Render(Today, false, [Report(Lane.Apply, dry: false, [new Dropped("Acme, Staff Engineer", "one application a company a morning")])], []), StringComparison.Ordinal);
    }

    private static async Task<Worklist> ApplyAsync(string leads)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        morning.Share.Files["nightly/LEADS.md"] = leads;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(Today, default);
        return await builder.ApplyAsync(reads, null, false, default);
    }

    private static LaneReport Report(Lane lane, bool dry, IReadOnlyList<Dropped> dropped)
    {
        var at = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        return new(lane, "claude-sonnet-5-5", dry, at, at.AddMinutes(9), new OutreachCounts(3, 0, 0, 0), [], dropped, new LaneResult([], null, "none", null, null), [], [], null);
    }
}
