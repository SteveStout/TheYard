using JobHunt.Application.Features.Ats;
using JobHunt.Application.Features.Watch;
using JobHunt.Application.Shared.Mail;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The box's alert files mailed to Steve's own address on the watch's tick (W20): the share is a dictionary
/// (MemoryShare) and the sender a list, so no share, no Gmail and no setting is touched (RULE 79).
/// </summary>
public sealed class AlertMailTests
{
    private const string Line = "The box browser is down since 08:47 CST: run J:\\dispatch\\browser-restart.cmd on WickedAwsome.";

    [Fact]
    public async Task One_file_is_one_mail_to_his_own_address_and_the_file_moves_to_sent()
    {
        var share = new MemoryShare().Put("dispatch/alerts/20261203-0847-browser.txt", Line + "\r\n");
        var mail = new Sender();

        var reading = await new AlertMail(share, mail).RunAsync(default);

        var sent = Assert.Single(mail.Sent);
        Assert.Equal(HumanMail.Steve, sent.To);
        Assert.Equal("Box alert: " + Line, sent.Subject);
        Assert.Contains(Line, sent.Text, StringComparison.Ordinal);
        Assert.Contains("20261203-0847-browser.txt", sent.Text, StringComparison.Ordinal);
        Assert.Contains("Source: J:\\dispatch\\alerts\\20261203-0847-browser.txt", sent.Text, StringComparison.Ordinal);
        Assert.False(share.Files.ContainsKey("dispatch/alerts/20261203-0847-browser.txt"));
        Assert.Equal(Line + "\r\n", share.Text("dispatch/alerts/sent/20261203-0847-browser.txt"));
        Assert.Equal(("W20", "box alerts mailed", (bool?)true, "1 sent, 0 waiting"), (reading.Test, reading.Name, reading.Pass, reading.Number));
    }

    [Fact]
    public async Task A_second_tick_sends_nothing_and_a_copy_of_a_sent_file_is_never_mailed_again()
    {
        var share = new MemoryShare().Put("dispatch/alerts/a.txt", Line);
        var mail = new Sender();
        await new AlertMail(share, mail).RunAsync(default);

        var second = await new AlertMail(share, mail).RunAsync(default);
        share.Put("dispatch/alerts/a.txt", Line);
        var copy = await new AlertMail(share, mail).RunAsync(default);

        Assert.Single(mail.Sent);
        // MemoryShare lists no folders, so an emptied alerts folder reads as absent here; the real share lists it.
        Assert.StartsWith("0 sent, 0 waiting", second.Number, StringComparison.Ordinal);
        Assert.Equal((true, "0 sent, 0 waiting"), (copy.Pass, copy.Number));
        Assert.True(share.Files.ContainsKey("dispatch/alerts/a.txt"));
    }

    [Fact]
    public async Task Seven_files_send_five_then_two()
    {
        var share = new MemoryShare();
        for (int i = 1; i <= 7; i++)
        {
            share.Put($"dispatch/alerts/{i:00}.txt", $"alert {i}");
        }
        var mail = new Sender();

        var first = await new AlertMail(share, mail).RunAsync(default);
        Assert.Equal((5, "5 sent, 2 waiting"), (mail.Sent.Count, first.Number));
        Assert.Equal(["Box alert: alert 1", "Box alert: alert 2", "Box alert: alert 3", "Box alert: alert 4", "Box alert: alert 5"], mail.Sent.Select(m => m.Subject));

        var second = await new AlertMail(share, mail).RunAsync(default);
        Assert.Equal((7, "2 sent, 0 waiting"), (mail.Sent.Count, second.Number));
        Assert.Equal(7, share.Files.Keys.Count(k => k.StartsWith("dispatch/alerts/sent/", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_send_that_throws_leaves_the_file_for_the_next_tick_and_fails_the_reading()
    {
        var share = new MemoryShare().Put("dispatch/alerts/a.txt", Line);

        var reading = await new AlertMail(share, new Sender { Throws = true }).RunAsync(default);

        Assert.True(share.Files.ContainsKey("dispatch/alerts/a.txt"));
        Assert.False(share.Files.ContainsKey("dispatch/alerts/sent/a.txt"));
        Assert.Equal((false, "0 sent, 1 waiting; 1 send threw (HttpRequestException)"), (reading.Pass, reading.Number));

        var mail = new Sender();
        var next = await new AlertMail(share, mail).RunAsync(default);
        Assert.Equal((true, "1 sent, 0 waiting"), (next.Pass, next.Number));
        Assert.Single(mail.Sent);
    }

    [Fact]
    public async Task An_absent_folder_passes_with_nothing_sent_and_says_so()
    {
        var mail = new Sender();

        var reading = await new AlertMail(new MemoryShare(), mail).RunAsync(default);

        Assert.Empty(mail.Sent);
        Assert.Equal((true, "0 sent, 0 waiting; alerts folder absent"), (reading.Pass, reading.Number));
    }

    [Fact]
    public async Task Without_a_sender_nothing_is_mailed_or_moved_and_the_files_wait()
    {
        var share = new MemoryShare().Put("dispatch/alerts/a.txt", Line).Put("dispatch/alerts/notes.md", "not an alert");

        var reading = await new AlertMail(share, null).RunAsync(default);

        Assert.Equal((true, "0 sent, 1 waiting; no sender (WATCH is not on, or the Google settings are not set)"), (reading.Pass, reading.Number));
        Assert.True(share.Files.ContainsKey("dispatch/alerts/a.txt"));
    }

    [Fact]
    public void The_subject_is_the_box_s_first_line_cut_to_150_characters()
    {
        string subject = AlertMail.Subject(new string('x', 400) + "\nsecond line");

        Assert.Equal(150, subject.Length);
        Assert.StartsWith("Box alert: xxx", subject, StringComparison.Ordinal);
        Assert.Equal("Box alert: the box wrote an empty alert", AlertMail.Subject("  \r\n "));
    }

    private sealed class Sender : IMailSender
    {
        public bool Throws { get; init; }

        public List<OutgoingMail> Sent { get; } = [];

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            if (Throws)
            {
                throw new HttpRequestException("Gmail answered 503");
            }
            Sent.Add(mail);
            return Task.FromResult(new SentMail($"s{Sent.Count}", $"t{Sent.Count}", null));
        }
    }
}
