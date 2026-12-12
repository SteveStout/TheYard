using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Leads;

/// <summary>
/// The requisitions in a LinkedIn job alert (jobalerts-noreply@linkedin.com), read from its plain text:
/// each block between the dashed rules is the title, the company, the location and any tags, then
/// "View job:" and the link. The link is cut to its job id, so the tracking parameters never reach a file.
/// A block that does not read that way is skipped and counted, never guessed. The digest's own header ("Your job
/// alert for lead dotnet developer in United States") sits on the line above the first job with no link on it, and
/// is skipped and counted by <see cref="DigestHeaders"/>, never read as the job's first line. So are the other header
/// lines a digest carries: the opener ("Hi Steven," over "Cogency Global Inc. is hiring for a ... role. This is based on
/// your alert for ..."), "New jobs from your other alerts", and each other alert's own header, written with its markup
/// ("&lt;strong ...&gt;staff engineer&lt;/strong&gt; jobs in United States") under the last section's Edit alert link.
/// </summary>
public static partial class LinkedInAlert
{
    /// <summary>The alert's sender.</summary>
    public const string Sender = "jobalerts-noreply@linkedin.com";

    /// <summary>The requisitions in one alert's text, and how many blocks did not read as one.</summary>
    public static (IReadOnlyList<Lead> Leads, int Unread) Read(string text, string messageId)
    {
        var leads = new List<Lead>();
        int unread = 0;
        foreach (string block in Rule().Split(text ?? string.Empty))
        {
            var view = View().Match(block);
            if (!view.Success)
            {
                continue;
            }
            var lines = block[..view.Index].Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            // The alert's own header sits above the first job in the first block; the job is the last lines before View job.
            int start = lines.FindLastIndex(l => l.Contains("http", StringComparison.Ordinal) || l.EndsWith(':')) + 1;
            start = Math.Max(start, lines.FindLastIndex(l => Header().IsMatch(l)) + 1);
            var job = lines.Skip(start).Where(l => !Tag().IsMatch(l)).ToList();
            if (job.Count < 3)
            {
                unread++;
                continue;
            }
            leads.Add(new Lead(job[1], job[0], job[2], $"https://www.linkedin.com/jobs/view/{view.Groups[1].Value}/", messageId));
        }
        return (leads, unread);
    }

    /// <summary>How many digest header lines ("Your job alert for ...") the text holds: each one skipped, none read as a job.</summary>
    public static int DigestHeaders(string text) => (text ?? string.Empty).Split('\n').Count(l => Header().IsMatch(l.Trim()));

    [GeneratedRegex(@"^(Your job alert for\b|New jobs from your other alerts\b|Hi [^\s,]+,$|.*\bThis is based on your alert for\b|.*</strong>\s*jobs\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Header();

    [GeneratedRegex(@"\n-{10,}\s*\n")]
    private static partial Regex Rule();

    [GeneratedRegex(@"View job:\s*https://www\.linkedin\.com/comm/jobs/view/(\d+)")]
    private static partial Regex View();

    [GeneratedRegex(@"^(Top applicant|Actively recruiting|Easy Apply|Promoted|Be an early applicant|\d+ (connection|school alum|alumni)s?.*|.*\bapplicants?\b.*|\$[\d,.Kk]+.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();
}

/// <summary>One requisition from an alert.</summary>
/// <param name="Company">The company as the alert names it.</param>
/// <param name="Title">The role's title.</param>
/// <param name="Location">The location or remote line, as written.</param>
/// <param name="Link">The job's link, without tracking.</param>
/// <param name="MessageId">The alert's Gmail id.</param>
public sealed record Lead(string Company, string Title, string Location, string Link, string MessageId)
{
    /// <summary>The pay band as the alert printed it ("$160K - $210K"), or null when it printed none.</summary>
    public string? Band { get; init; }

    /// <summary>
    /// A board's own guess at the pay, such as Ladders' "$160K - $210K*", or null. It is never a band: RULE 72 takes the
    /// employer's posting or a wage filing, so the filter neither passes nor fails a lead on it, and the jobs lane confirms.
    /// </summary>
    public string? Estimate { get; init; }
}
