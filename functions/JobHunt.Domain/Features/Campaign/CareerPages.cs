using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The employer pages a recruiter named, so a role only a recruiter brought is seen: nightly/careerpages.tsv on the
/// share, one page a row (company, page, added_by, added_on), appended by the reply lane whenever a recruiter names a
/// client with a pay band that passes. The board scan reads every page once a night and keeps what it finds as postings
/// of the kind <see cref="Kind"/>, the company's name as the board token, so the picker's gates read the company as the
/// file names it. A page on a Greenhouse, Lever or Ashby board is read through that board's JSON and keeps only its
/// engineering titles; any other page is one role when it carries exactly one h1 that reads as an engineering title
/// with a level and names the seat (Engineer, Developer, Architect, Manager, Director, Lead and the like) in twelve
/// words or fewer, not a sentence; it is counted, never guessed, when it does not (a list of openings, a headline).
/// </summary>
public static partial class CareerPages
{
    /// <summary>The file on the share.</summary>
    public const string File = "nightly/careerpages.tsv";

    /// <summary>The postings' Source and the candidates' BoardKind for every row the pages give.</summary>
    public const string Kind = "employer-page";

    /// <summary>The longest text kept from one page: a whole posting fits, a page of scripts does not.</summary>
    public const int TextCap = 20_000;

    /// <summary>The file's pages, and how many rows did not read as a company and a web address.</summary>
    public static (IReadOnlyList<CareerPage> Rows, int Unread) Parse(string text)
    {
        var rows = new List<CareerPage>();
        int unread = 0;
        foreach (string raw in (text ?? string.Empty).Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            string[] cells = raw.Split('\t').Select(c => c.Trim()).ToArray();
            if (raw.Trim().Length == 0 || cells[0].Equals("company", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (cells.Length < 2 || cells[0].Length is 0 or > 100
                || !Uri.TryCreate(cells[1], UriKind.Absolute, out var page) || page.Scheme is not ("http" or "https"))
            {
                unread++;
                continue;
            }
            rows.Add(new CareerPage(cells[0], page));
        }
        return ([.. rows.DistinctBy(r => (r.Company.ToLowerInvariant(), r.Page.AbsoluteUri))], unread);
    }

    /// <summary>The board kind and token a page's address names, or null when it is not a Greenhouse, Lever or Ashby board.</summary>
    public static (string Kind, string Token)? Board(Uri page)
    {
        string kind = page.Host.ToLowerInvariant() switch
        {
            "boards.greenhouse.io" or "job-boards.greenhouse.io" => "greenhouse",
            "jobs.lever.co" => "lever",
            "jobs.ashbyhq.com" => "ashby",
            _ => "",
        };
        string token = page.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return kind.Length > 0 && Token().IsMatch(token) ? (kind, token) : null;
    }

    /// <summary>Whether a board's posting is one the pages keep: an engineering title with a level.</summary>
    public static bool Keeps(string title) => RoleTitle.IsEngineering(title) && PostingLevel.Of(title) != PostingLevel.Unknown;

    /// <summary>The one role a page states, or null when it does not read as one.</summary>
    public static PageRole? Role(string html, Uri page)
    {
        var heads = Heading().Matches(html ?? string.Empty);
        if (heads.Count != 1)
        {
            return null;
        }
        string title = Plain(heads[0].Groups[1].Value);
        if (title.Length is 0 or > 300 || title.EndsWith('.') || title.Split(' ').Length > 12 || !Noun().IsMatch(title) || !Keeps(title))
        {
            return null;
        }
        string text = Plain(html!);
        return new PageRole(Id(page), title, text.Length > TextCap ? text[..TextCap] : text, page.AbsoluteUri);
    }

    /// <summary>A page's id as a posting: "page-" and sixteen hex digits of its address without query or fragment, in lower case.</summary>
    public static string Id(Uri page) =>
        "page-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(page.GetLeftPart(UriPartial.Path).ToLowerInvariant())))[..16];

    /// <summary>A page's words as plain text: scripts, styles and tags gone, entities decoded, white space one space.</summary>
    public static string Plain(string html)
    {
        string body = Hidden().Replace(html ?? string.Empty, " ");
        body = Tag().Replace(body, " ");
        return Space().Replace(WebUtility.HtmlDecode(body), " ").Trim();
    }

    [GeneratedRegex(@"\b(engineer|developer|architect|manager|director|lead|head|cto|vp|sre|devops)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Noun();

    [GeneratedRegex(@"<h1\b[^>]*>(.*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"<(script|style|noscript|template)\b.*?</\1\s*>|<!--.*?-->|<head\b.*?</head\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Hidden();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_.-]{0,99}$")]
    private static partial Regex Token();
}

/// <summary>One row of the file.</summary>
/// <param name="Company">The company as the reply lane wrote it; the postings' board token.</param>
/// <param name="Page">The page's address.</param>
public sealed record CareerPage(string Company, Uri Page);

/// <summary>The one role a page states.</summary>
/// <param name="Id">The posting's id (<see cref="CareerPages.Id"/>).</param>
/// <param name="Title">The page's one h1.</param>
/// <param name="Text">The page's words, at most <see cref="CareerPages.TextCap"/> characters.</param>
/// <param name="Url">The page's address.</param>
public sealed record PageRole(string Id, string Title, string Text, string Url);
