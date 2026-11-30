// The exact bodies a publish sends (ADR: LinkedIn posting through the self-serve API), so the dry run shows what goes
// out byte for byte: the /rest/posts body with the commentary escaped once, and the comment, plain text. The hash
// over the commentary, the comment, the title and the PDF's bytes is what publish checks, so what goes out is what
// the operator was shown.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace TheYard.Domain.Features.Blog;

/// <summary>The post and comment bodies, and the dry run's hash.</summary>
public static class LinkedInPostBody
{
    /// <summary>What the dry run shows in place of a document urn not uploaded yet.</summary>
    public const string DocumentToCome = "urn:li:document:(made at publish)";

    /// <summary>The /rest/posts body: a public post on the member's feed carrying one document.</summary>
    /// <param name="author">urn:li:person:...</param>
    /// <param name="commentary">The commentary, already escaped.</param>
    /// <param name="title">The document's title.</param>
    /// <param name="document">The document urn.</param>
    public static JsonObject Post(string author, string commentary, string title, string document) => new()
    {
        ["author"] = author,
        ["commentary"] = commentary,
        ["visibility"] = "PUBLIC",
        ["distribution"] = new JsonObject
        {
            ["feedDistribution"] = "MAIN_FEED",
            ["targetEntities"] = new JsonArray(),
            ["thirdPartyDistributionChannels"] = new JsonArray(),
        },
        ["content"] = new JsonObject { ["media"] = new JsonObject { ["title"] = title, ["id"] = document } },
        ["lifecycleState"] = "PUBLISHED",
        ["isReshareDisabledByAuthor"] = false,
    };

    /// <summary>The comment body: plain text, not Little Text Format.</summary>
    /// <param name="actor">urn:li:person:...</param>
    /// <param name="post">The post's urn.</param>
    /// <param name="text">The first comment as written.</param>
    public static JsonObject Comment(string actor, string post, string text) => new()
    {
        ["actor"] = actor,
        ["object"] = post,
        ["message"] = new JsonObject { ["text"] = text },
    };

    /// <summary>SHA-256 over the commentary, the comment text, the title and the PDF's bytes, each length-prefixed; lower-case hex.</summary>
    /// <param name="commentary">The escaped commentary.</param>
    /// <param name="comment">The comment text, or empty.</param>
    /// <param name="title">The document title.</param>
    /// <param name="pdf">The PDF's bytes, or empty.</param>
    public static string Hash(string commentary, string comment, string title, byte[] pdf)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (byte[] part in new[] { Encoding.UTF8.GetBytes(commentary), Encoding.UTF8.GetBytes(comment), Encoding.UTF8.GetBytes(title), pdf })
        {
            sha.AppendData(BitConverter.GetBytes((long)part.Length));
            sha.AppendData(part);
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    /// <summary>
    /// A PDF's page count, read from its page tree: the largest /Count on a /Type /Pages object, else the number of
    /// /Type /Page objects; null when the bytes are not a PDF. Enough for the PDFs the carousel lanes write.
    /// </summary>
    /// <param name="pdf">The file.</param>
    public static int? Pages(byte[] pdf)
    {
        if (pdf.Length < 5 || Encoding.ASCII.GetString(pdf, 0, 5) != "%PDF-")
        {
            return null;
        }
        string text = Encoding.Latin1.GetString(pdf);
        var counts = System.Text.RegularExpressions.Regex.Matches(text, @"/Type\s*/Pages\b[^>]*?/Count\s+(\d+)|/Count\s+(\d+)[^>]*?/Type\s*/Pages\b")
            .Select(m => int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        if (counts.Count > 0)
        {
            return counts.Max();
        }
        int pages = System.Text.RegularExpressions.Regex.Matches(text, @"/Type\s*/Page\b(?!s)").Count;
        return pages > 0 ? pages : null;
    }
}
