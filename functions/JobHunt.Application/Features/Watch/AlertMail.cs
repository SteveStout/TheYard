using System.Text;
using JobHunt.Application.Shared.Mail;
using JobHunt.Domain.Features.Watch;

namespace JobHunt.Application.Features.Watch;

/// <summary>
/// The box's alerts as mail to his own address (W20), on the watch's tick: each J:\dispatch\alerts\*.txt the box wrote
/// and sent\ does not hold yet goes as one mail through the watch's sender, the same sender and transport as the call
/// watch's mail (the no-email-day gate over Gmail, his own address passing it), and is then moved into sent\, which is
/// the record that it went: a name already in sent\ is never mailed again. A send that throws leaves its file for the
/// next tick. At most five a tick. The box's line is the words; nothing is added to it. The phone push stays the box's
/// first route; this is the second.
/// </summary>
/// <param name="store">The share.</param>
/// <param name="mail">The watch's sender (mode on with the Google settings); null mails nothing and every file waits.</param>
public sealed class AlertMail(IMergeStore store, IMailSender? mail)
{
    /// <summary>Where the box writes its alerts, one file an alert.</summary>
    public const string Folder = "dispatch/alerts";

    /// <summary>Where a mailed alert is moved.</summary>
    public const string SentFolder = Folder + "/sent";

    /// <summary>The most mails a tick sends; the rest wait for the next tick.</summary>
    public const int PerTick = 5;

    /// <summary>The longest subject, in characters.</summary>
    public const int SubjectMax = 150;

    /// <summary>The reading's test; W13 is the switches' and its failures go to the outside list.</summary>
    public const string Test = "W20";

    private const string Name = "box alerts mailed";
    private const string Source = "J:\\dispatch\\alerts";

    /// <summary>Mails what is waiting, up to five, and answers the reading.</summary>
    /// <param name="ct">Stops the pass.</param>
    public async Task<WatchResult> RunAsync(CancellationToken ct)
    {
        var files = (await store.ListFilesAsync(Folder, ct)).Where(f => f.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Name).Order(StringComparer.Ordinal).ToList();
        if (files.Count == 0 && !(await store.ListFoldersAsync("dispatch", ct)).Contains("alerts", StringComparer.OrdinalIgnoreCase))
        {
            return new WatchResult(Test, Name, true, "0 sent, 0 waiting; alerts folder absent", Source);
        }
        var sent = (await store.ListFilesAsync(SentFolder, ct)).Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var due = files.Where(name => !sent.Contains(name)).ToList();
        int mailed = 0;
        var threw = new List<string>();
        foreach (string name in mail is null ? [] : due.Take(PerTick))
        {
            try
            {
                string text = Text(await store.ReadAsync($"{Folder}/{name}", ct)).Trim();
                await mail!.SendAsync(new OutgoingMail(WatchHeal.Own, Subject(text), Body(text, name), $"<pre>{System.Net.WebUtility.HtmlEncode(Body(text, name))}</pre>"), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                threw.Add(ex.GetType().Name);
                continue;
            }
            await store.EnsureFolderAsync(SentFolder, ct);
            await store.MoveAsync($"{Folder}/{name}", $"{SentFolder}/{name}", ct);
            mailed++;
        }
        string number = $"{mailed} sent, {due.Count - mailed} waiting";
        if (threw.Count > 0)
        {
            number += $"; {threw.Count} send{(threw.Count == 1 ? "" : "s")} threw ({string.Join(", ", threw.Distinct())})";
        }
        if (mail is null && due.Count > 0)
        {
            number += "; no sender (WATCH is not on, or the Google settings are not set)";
        }
        return new WatchResult(Test, Name, threw.Count == 0, number, Source);
    }

    /// <summary>"Box alert: " and the alert's first line, cut to 150 characters.</summary>
    /// <param name="text">The alert file's text.</param>
    public static string Subject(string text)
    {
        string line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "the box wrote an empty alert";
        string subject = "Box alert: " + line;
        return subject.Length > SubjectMax ? subject[..SubjectMax] : subject;
    }

    /// <summary>The mail's text: the alert whole, the file's name and where it sits.</summary>
    /// <param name="text">The alert file's text.</param>
    /// <param name="name">The file's name.</param>
    public static string Body(string text, string name) => $"{text}\n\n{name}\nSource: {Source}\\{name}\n";

    /// <summary>The file's text in whichever encoding its byte order mark names, UTF-8 without one.</summary>
    private static string Text(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
