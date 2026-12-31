using System.Globalization;
using System.Net;
using System.Text;
using JobHunt.Domain.Features.Campaign;

namespace JobHunt.Application.Features.Campaign;

/// <summary>One approved template: its id (A posted, B cold), its version, and its text as Steve approved it.</summary>
public sealed record CampaignTemplate(string Id, string Version, string Text)
{
    /// <summary>The templates the Function renders, compiled into this ring from Templates/*.md.</summary>
    public static IReadOnlyList<CampaignTemplate> All { get; } = Load();

    /// <summary>
    /// The version the send renders for a track: A v6 (A v4 with the check line's sentence chosen by the proof key, ADR-118's
    /// addendum on the proof line; A v4 was A v2's first line and ask with the fit line after the first line) and B v2 (approved with one link in every message,
    /// B v1's words with its links list keeping the Site line only). Templates are code, not configuration, and change only on
    /// an approval, which is why a new one arrives as its own files beside the old ones and this one line moves to it: the
    /// text that went out can still be read back at the version that sent it, A v1 to v3 among them, and nothing already sent
    /// is rewritten by the change. Nothing selects a version that is not current, except the leader's (LeaderVersion) and the
    /// posted ones (PostedVersion).
    /// </summary>
    public static string CurrentFor(char track) => track switch
    {
        'A' => "v6",
        'B' => "v2",
        _ => "v1",
    };

    /// <summary>
    /// The Day 7 follow-up (RULE 25 as amended 12/5, Steve's wording 17:30): F v1, a reply in the first email's thread with
    /// no subject line of its own and no link. Only a lead whose first email named a role gets it (DaySeven).
    /// </summary>
    public static CampaignTemplate FollowUp => All.Single(t => t.Id == "F" && t.Version == "v1");

    /// <summary>
    /// The version a Track A lead gets when the leaders lane named its person, the leader one level above the seat:
    /// A v7 (A v5 with the proof line; A v5 was A v3's first line and close, which asks to be sent down to the team, RULE 73
    /// check 2, with the fit line).
    /// </summary>
    public const string LeaderVersion = "v7";

    /// <summary>The posted versions from 12/21: P v5 to the poster, P v6 to the leader (P v3 and P v4 with the proof line).</summary>
    public static string PostedVersion(bool leader) => leader ? "v6" : "v5";

    /// <summary>
    /// The no-role first touch (Template N v1): a Track B lead's first email at a company on the
    /// hiring-signal file, naming their hiring in place of a posting, under B v2's approved subject. Only while NOROLE_EMAIL
    /// is on (CampaignSend.NoRoleFirstTouch), which waits on Steve's yes.
    /// </summary>
    public static CampaignTemplate NoRole => All.Single(t => t.Id == "N" && t.Version == "v1");

    /// <summary>Template C's id: the audit and contract-to-hire first touch (AuditSplit).</summary>
    public const string AuditId = "C";

    /// <summary>
    /// Template C v1, the audit and contract-to-hire first touch (Steve, 20 December 2026 19:00 CST, "I approve all of these"): sent to
    /// the leads B v2 reaches whose company key hashes even (AuditSplit), so the two cold templates can be compared.
    /// </summary>
    public static CampaignTemplate Audit => All.Single(t => t.Id == AuditId && t.Version == "v1");

    /// <summary>The template for one lead, N v1 when the no-role first touch applies to it.</summary>
    /// <param name="lead">The lead.</param>
    /// <param name="noRole">Whether the no-role first touch applies (CampaignSend.NoRoleFirstTouch).</param>
    public static CampaignTemplate For(LeadRecord lead, bool noRole) => noRole ? NoRole : For(lead);

    /// <summary>The current template for a track.</summary>
    public static CampaignTemplate For(char track) =>
        All.Single(t => t.Id == (track == 'A' ? "A" : "B") && t.Version == CurrentFor(track));

    /// <summary>
    /// The template for a posted lead before its application is in: P, A's text with the "I saw" first line
    /// in place of "I just applied", so nothing says applied before the tracker does. v5 is A v6's (the poster), v6 is A v7's
    /// (the leader the leaders lane named, or the HR or talent leader when it named no engineering leader).
    /// </summary>
    public const string PostedId = "P";

    /// <summary>
    /// The template for one lead: for a posted lead with no AppliedAt, P v6 when the leaders lane named its person and P v5
    /// otherwise; once TrackAFeed has given it its AppliedAt, A v7 or A v6 as for any Track A lead. A v7 for a Track A lead
    /// the leaders lane wrote; C v1 for a lead B v2 would reach when its company key hashes even (AuditSplit); else the current
    /// one for its track.
    /// </summary>
    public static CampaignTemplate For(LeadRecord lead)
    {
        if (lead.Track == 'A' && PostedFeed.IsPosted(lead.CreatedBy))
        {
            bool leader = PostedFeed.IsLeader(lead.CreatedBy);
            return Arranged(lead, lead.AppliedAt is null
                ? All.Single(t => t.Id == PostedId && t.Version == PostedVersion(leader))
                : All.Single(t => t.Id == "A" && t.Version == (leader ? LeaderVersion : CurrentFor('A'))));
        }
        return lead.Track == 'A' && TrackAFeed.IsLeadersRun(lead.CreatedBy) ? Arranged(lead, All.Single(t => t.Id == "A" && t.Version == LeaderVersion))
            : lead.Track != 'A' && AuditSplit.IsAudit(lead.Company.Key) ? Audit
            : Arranged(lead, For(lead.Track));
    }

    /// <summary>
    /// Each role template that puts "Remote" before the title, and its sibling for a role no reading calls fully remote
    /// (ADR-118, the addendum "Remote only for a remote role"; RULE 76 amendment B): the same words with "Remote " gone
    /// from the subject and the first line, and Steve's line "I am targeting fully remote roles." on its own paragraph
    /// directly above the one ask.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> NotRemote = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["A-v6"] = "v8", ["A-v7"] = "v9", ["P-v5"] = "v7", ["P-v6"] = "v8",
    };

    /// <summary>The template as chosen for a remote role, or its not-remote sibling when the lead's role does not read fully remote (unknown is not remote).</summary>
    private static CampaignTemplate Arranged(LeadRecord lead, CampaignTemplate template) =>
        lead.Arrangement?.Remote != true && NotRemote.TryGetValue(template.Id + "-" + template.Version, out string? version)
            ? All.Single(t => t.Id == template.Id && t.Version == version)
            : template;

    private static List<CampaignTemplate> Load()
    {
        var assembly = typeof(CampaignTemplate).Assembly;
        var templates = new List<CampaignTemplate>();
        foreach (string name in assembly.GetManifestResourceNames().Where(n => n.Contains(".Templates.", StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.Ordinal)))
        {
            string file = name[(name.IndexOf(".Templates.", StringComparison.Ordinal) + ".Templates.".Length)..^3];
            string[] parts = file.Split('-');
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            templates.Add(new CampaignTemplate(parts[0], parts[1], reader.ReadToEnd()));
        }
        return templates;
    }
}

/// <summary>A rendered email: the subject and both bodies, or the blanks that stopped it.</summary>
public sealed record RenderedEmail(string? Subject, string? Text, string? Html, IReadOnlyList<string> Blanks)
{
    /// <summary>Whether it rendered.</summary>
    public bool Complete => Subject is not null;

    /// <summary>For a template with a fit line: true when the full line went, false for the fallback; null for any other.</summary>
    public bool? FullFit { get; init; }

    /// <summary>The template it was rendered from when the send chose it (CampaignCheck), which the sent record carries.</summary>
    public CampaignTemplate? Template { get; init; }

    /// <summary>The new link code a cold follow-up carries (ColdFollowUp), spooled once it is sent; null for any other email.</summary>
    public string? Code { get; init; }
}

/// <summary>
/// The template and the lead's row to a message (the review, F12). Code fills every variable from the row and
/// adds nothing. The plain body drops the Markdown marks and leaves the links bare; the HTML body is Gmail's
/// own shape, a div a line with no p and no pre, because Gmail adds its own indentation to those two and the
/// message arrives broken; Links in bold, so the one part a reader is meant to act on is the part they see
/// first; a links list (B v2's one Site line; B v1's seven, Resume to Recommendations, read back as sent) a list of
/// anchors whose bold label is the link text, the address only in the href, each carrying its ?r= code; and a line that is
/// one address alone, as Template A v2's one link is, an anchor in HTML and the bare address in the plain body. A required
/// blank renders nothing and names the blank.
/// </summary>
public static class TemplateRender
{
    /// <summary>The variables that may be blank for any lead, each on a line of its own that goes when it is.</summary>
    public static readonly IReadOnlySet<string> Optional = new HashSet<string>(StringComparer.Ordinal) { "LastDotNetPostingTitle", "LastDotNetPostingMonth" };

    /// <summary>
    /// A company mailbox's blanks: the same, and FirstName. Its email opens on the greeting alone, with no name and
    /// no comma (the owner's yes on that template line, ADR-118). Only a declared mailbox gets this set.
    /// </summary>
    public static readonly IReadOnlySet<string> MailboxOptional = new HashSet<string>(Optional, StringComparer.Ordinal) { "FirstName" };

    /// <summary>
    /// The blanks a lead may have: FirstName only when its contact title declares a company mailbox, because
    /// a shared mailbox has no person to greet and a greeting invented for one would be the only false line
    /// in the message (ADR-118).
    /// </summary>
    public static IReadOnlySet<string> OptionalFor(LeadRecord lead) =>
        LeadSpool.IsCompanyMailbox(lead.ContactTitle) ? MailboxOptional : Optional;

    /// <summary>Render one template with one row's values; a blank outside <paramref name="optional"/> stops it.</summary>
    public static RenderedEmail Render(CampaignTemplate template, IReadOnlyDictionary<string, string?> values, IReadOnlySet<string> optional)
    {
        string text = template.Text.Replace("\r\n", "\n", StringComparison.Ordinal);
        int end = text.IndexOf('\n', StringComparison.Ordinal);
        string subjectLine = text[..end];
        if (!subjectLine.StartsWith("Subject: ", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"template {template.Id}-{template.Version} has no Subject line");
        }
        var subject = TemplateFill.Fill(subjectLine["Subject: ".Length..], values, optional);
        var body = TemplateFill.Fill(text[(end + 1)..].Trim('\n'), values, optional);
        var blanks = subject.Blanks.Concat(body.Blanks).Distinct(StringComparer.Ordinal).ToList();
        if (blanks.Count > 0)
        {
            return new RenderedEmail(null, null, null, blanks);
        }
        string[] lines = body.Text!.Split('\n');
        return new RenderedEmail(subject.Text!, Plain(lines), Html(lines), []);
    }

    /// <summary>
    /// Render a reply template, which has no Subject line of its own (Template F, the Day 7 follow-up): the subject is the
    /// one given, "Re: " and the first email's, and the body is the whole file filled from the row.
    /// </summary>
    public static RenderedEmail Reply(CampaignTemplate template, IReadOnlyDictionary<string, string?> values, string subject)
    {
        var body = TemplateFill.Fill(template.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Trim('\n'), values, Optional);
        if (!body.Complete)
        {
            return new RenderedEmail(null, null, null, body.Blanks);
        }
        string[] lines = body.Text!.Split('\n');
        return new RenderedEmail(subject, Plain(lines), Html(lines), []);
    }

    /// <summary>The variables a lead's row gives the templates, and the fit line code built for it (FitLine) when one is given.</summary>
    public static IReadOnlyDictionary<string, string?> Values(LeadRecord lead, DateTimeOffset sendAtUtc, string? fitLine = null) => new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["FitLine"] = fitLine,
        ["FirstName"] = lead.FirstName,
        ["Company"] = lead.CompanyName,
        ["WhatTheyDo"] = lead.WhatTheyDo,
        ["RoleTitle"] = lead.RoleTitle,
        ["AppliedWhen"] = lead.AppliedAt is { } applied ? AppliedWhen.Render(applied, sendAtUtc) : null,
        ["Proof"] = ProofKey.Sentence(lead.ProofKey),
        ["ProofLine"] = ProofLines.For(lead.ProofKey),
        ["LastDotNetPostingTitle"] = lead.Company.LastDotNetPostingTitle,
        ["LastDotNetPostingMonth"] = lead.Company.LastDotNetPostingAt?.ToString("MMMM", CultureInfo.InvariantCulture),
        ["ResumeLink"] = lead.ResumeLink,
        ["SiteLink"] = lead.SiteLink,
        ["GitHubLink"] = lead.GitHubLink,
        ["LinkedInLink"] = lead.LinkedInLink,
        ["AboutLink"] = lead.AboutLink,
        ["BlogLink"] = lead.BlogLink,
        ["RecommendationsLink"] = lead.RecommendationsLink,
    };

    /// <summary>Where a link's label splits into the linked word and the plain words after it: the check mark, spaced.</summary>
    public const string Mark = " ✓ ";

    private static string Plain(string[] lines) =>
        string.Join('\n', lines.Select(line => line.Replace("**", "", StringComparison.Ordinal) is var bare && bare.StartsWith("- ", StringComparison.Ordinal) ? bare[2..] : bare)) + "\n";

    private static string Html(string[] lines)
    {
        var html = new StringBuilder("<div dir=\"ltr\">\n");
        bool list = false;
        foreach (string line in lines)
        {
            if (line.StartsWith("- ", StringComparison.Ordinal) && line.IndexOf(": ", StringComparison.Ordinal) is int colon and > 2)
            {
                if (!list)
                {
                    html.Append("<ul>\n");
                    list = true;
                }
                string name = line[2..colon];
                string href = line[(colon + 2)..].Trim();
                // A label with a mark ("LinkedIn ✓ identity verified") links its first word alone; the rest reads after the link.
                int mark = name.IndexOf(Mark, StringComparison.Ordinal);
                string linked = mark < 0 ? name : name[..mark];
                string after = mark < 0 ? string.Empty : name[mark..];
                html.Append("<li><a href=\"").Append(WebUtility.HtmlEncode(href)).Append("\"><b>").Append(WebUtility.HtmlEncode(linked)).Append("</b></a>")
                    .Append(WebUtility.HtmlEncode(after)).Append("</li>\n");
                continue;
            }
            if (list)
            {
                html.Append("</ul>\n");
                list = false;
            }
            string inner = line.Length == 0 ? "<br>"
                : line.StartsWith("https://", StringComparison.Ordinal) && !line.Contains(' ', StringComparison.Ordinal) ? "<a href=\"" + WebUtility.HtmlEncode(line) + "\">" + WebUtility.HtmlEncode(line) + "</a>"
                : line.StartsWith("**", StringComparison.Ordinal) && line.EndsWith("**", StringComparison.Ordinal) && line.Length > 4 ? "<b>" + WebUtility.HtmlEncode(line[2..^2]) + "</b>"
                : WebUtility.HtmlEncode(line);
            html.Append("<div>").Append(inner).Append("</div>\n");
        }
        if (list)
        {
            html.Append("</ul>\n");
        }
        return html.Append("</div>\n").ToString();
    }
}
