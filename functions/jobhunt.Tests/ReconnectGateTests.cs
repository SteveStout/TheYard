using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The reconnect's gates end to end on fakes with sending on: one a company a day, the newer exchange first; a hand
/// send that morning counts; a shared mailbox, a relay and a greeting that is no person's are held and closed; every
/// thread of the row is read; a red flag verdict closes the row; a personal address is held and stays open; a topic
/// with a contraction is not sent; and the day's held file names each row with every reason.
/// </summary>
public sealed class ReconnectGateTests : IDisposable
{
    private readonly ReconnectWorld _w = new();

    public void Dispose() => _w.Dispose();

    [Fact]
    public async Task A_second_contact_at_one_company_on_one_day_is_held_and_the_newer_exchange_goes()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1, daysAgo: 26));
        await _w.AddAsync(ReconnectWorld.Due("sam@acme.example.com", 2, first: "Sam", daysAgo: 24));

        var result = await _w.MondayAsync();

        Assert.Equal(1, result.Sent);
        Assert.Equal("sam@acme.example.com", Assert.Single(_w.Mail.Sent).To);
        Assert.Equal(1, result.Held["company today"]);
        Assert.Equal(ConversationState.Open, _w.Rows.Store["pat@acme.example.com"].State);
    }

    [Fact]
    public async Task A_hand_send_to_the_company_that_day_holds_the_row()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        // Steve wrote to a colleague at the same company by hand this morning; that row is not due itself.
        await _w.AddAsync(ReconnectWorld.Due("lee@acme.example.com", 2, first: "Lee", daysAgo: 3) with { LastOutboundAt = ReconnectWorld.Monday.AddHours(-1) });

        var result = await _w.MondayAsync();

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, result.Held["company today"]);
    }

    [Theory]
    [InlineData("hrconnect@shared.example.com", "HRConnect", "Platform role")]
    [InlineData("pat+noreply@acme.example.com", "Pat", "Platform role")]
    [InlineData("pat@ats.rippling.com", "Pat", "Platform role")]
    [InlineData("pat@acme.example.com", "Pat", "Case received ref:_00D1x._5001xyz:ref")]
    [InlineData("desk@acme.example.com", "Hello", "Platform role")]
    public async Task A_shared_mailbox_a_relay_a_ticket_or_a_greeting_that_is_no_person_is_held_and_the_row_closes(string address, string first, string subject)
    {
        await _w.AddAsync(ReconnectWorld.Due(address, 1, first: first), subject);

        var result = await _w.MondayAsync();

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, result.Held.Values.Sum());
        Assert.Equal((ConversationState.Closed, "shared inbox"), (_w.Rows.Store[address].State, _w.Rows.Store[address].CloseReason));
    }

    [Fact]
    public async Task A_reply_owed_in_the_row_s_second_thread_holds_it()
    {
        var row = await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1) with { ThreadIds = ["t-1", "t-9"] });
        _w.Add("t-9", new ThreadMessage("Pat Lee <pat@acme.example.com>", ReconnectWorld.Monday.AddDays(-22), false, false));

        var result = await _w.MondayAsync();

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, result.Held["reply owed"]);
        Assert.Equal(ConversationState.Open, _w.Rows.Store[row.PersonKey].State);
    }

    [Fact]
    public async Task A_thread_that_will_not_read_holds_the_row()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));
        await _w.Rows.UpsertAsync(_w.Rows.Store["pat@acme.example.com"] with { ThreadIds = ["t-1", "t-gone"] }, ReconnectWorld.Monday, CancellationToken.None);

        var result = await _w.MondayAsync();

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, result.Held["thread not read"]);
    }

    [Theory]
    [InlineData("pat@acme.example.com", "Other Co")]
    [InlineData("someone@else.example.org", "Acme")]
    public async Task A_tracker_row_with_a_red_verdict_for_the_address_or_the_company_holds_the_row_and_closes_it(string cellAddress, string cellCompany)
    {
        _w.Write(MergePaths.Master, "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n" +
            $"7,Pat Lee,{cellCompany},Email,11/20/2026,{cellAddress},\"RED FLAG: RED (free mail address, no posting)\"\r\n");
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));

        var result = await _w.MondayAsync();

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, result.Held["red flag"]);
        Assert.Equal((ConversationState.Closed, "red flag"), (_w.Rows.Store["pat@acme.example.com"].State, _w.Rows.Store["pat@acme.example.com"].CloseReason));
    }

    [Fact]
    public async Task A_personal_mail_address_holds_the_row_and_leaves_it_open()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat.lee@gmail.com", 1));

        var result = await _w.MondayAsync();

        Assert.Empty(_w.Mail.Sent);
        Assert.Equal(1, result.Held["personal address"]);
        Assert.Equal(ConversationState.Open, _w.Rows.Store["pat.lee@gmail.com"].State);
    }

    [Fact]
    public async Task A_topic_with_a_contraction_is_not_sent_and_is_listed_and_a_role_title_without_Remote_still_sends()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1) with { TopicLine = "the platform role that's open on the team" });
        await _w.AddAsync(ReconnectWorld.Due("sam@beta.example.org", 2, company: "Beta", first: "Sam") with { TopicLine = "the Senior Software Developer role at Beta" });

        var result = await _w.MondayAsync();

        Assert.Equal("sam@beta.example.org", Assert.Single(_w.Mail.Sent).To);
        Assert.Contains("pat@acme.example.com: topic: contraction", result.Failed);
        Assert.Equal(ConversationState.Open, _w.Rows.Store["pat@acme.example.com"].State);
        Assert.Contains("pat@acme.example.com\tPat Lee\tAcme\ttopic: contraction\tt-1", _w.Read("networklog/held/2026-11-23.tsv"), StringComparison.Ordinal);
        Assert.Contains("\tfix", NetworkFiles.TopicsNeededText([_w.Rows.Store["pat@acme.example.com"]], ReconnectWorld.Monday), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_held_file_names_each_held_row_with_every_reason()
    {
        await _w.AddAsync(ReconnectWorld.Due("hello@gmail.com", 1, first: "Hello"));
        _w.Add("t-1", new ThreadMessage("Hello Lee <hello@gmail.com>", ReconnectWorld.Monday.AddDays(-22), false, false));

        await _w.MondayAsync();

        Assert.Equal("hello@gmail.com\tHello Lee\tAcme\tshared inbox, personal address, reply owed\tt-1\n", _w.Read("networklog/held/2026-11-23.tsv"));
    }

    [Fact]
    public async Task The_sent_reconnect_carries_the_one_link_to_the_review_page_and_no_old_about_path()
    {
        await _w.AddAsync(ReconnectWorld.Due("pat@acme.example.com", 1));

        await _w.MondayAsync();

        var sent = Assert.Single(_w.Mail.Sent);
        Assert.DoesNotContain("/about", sent.Text + sent.Html, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sent.Text, "https?://"));
        Assert.Contains("view=review&r=", sent.Text, StringComparison.Ordinal);
        Assert.Contains("view=review&amp;r=", sent.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_shared_inbox_rule_leaves_a_person_whose_address_is_their_first_name_alone()
    {
        Assert.False(ReconnectGuards.SharedInbox(ReconnectWorld.Due("pat@acme.example.com", 1), ["Platform role"]));
        Assert.True(ReconnectGuards.SharedInbox(ReconnectWorld.Due("careers@acme.example.com", 1), []));
        Assert.True(ReconnectGuards.SharedInbox(ReconnectWorld.Due("microsoftexchange329e71ec88ae4615bbc36ab6ce41109e@acme.example.com", 1), []));
        Assert.True(ReconnectGuards.SharedInbox(ReconnectWorld.Due("pat@mail.greenhouse.io", 1), []));
        Assert.True(ReconnectGuards.SharedInbox(ReconnectWorld.Due("pat@acme.example.com", 1, first: "Acme"), []));
        Assert.Equal("contraction", TopicLineRule.Fails("the role we didn't get to", "Platform role"));
        Assert.Null(TopicLineRule.Fails("the platform consolidation on .NET 10", "Platform role"));
    }
}
