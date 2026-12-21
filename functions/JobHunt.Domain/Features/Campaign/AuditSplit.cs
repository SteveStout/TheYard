using System.Security.Cryptography;
using System.Text;

namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The split between the two cold first touches (ADR-118, the addendum "Template C splits B v2's leads"): a company whose key's
/// SHA-256 starts on an even byte gets Template C, the audit and contract-to-hire note, and an odd one keeps B v2, so the two
/// can be read side by side by reply rate. It is the company's key alone, trimmed and lower-cased, so the same company falls on
/// the same side on every pass, on every machine, and every lead at it gets the same template. It picks words and nothing
/// else: who is eligible and how many go are the send's, before and after it.
/// </summary>
public static class AuditSplit
{
    /// <summary>Whether a company's B v2 first touch goes as Template C (an even first byte of its key's SHA-256).</summary>
    /// <param name="companyKey">The company's key (its domain); none is never C.</param>
    public static bool IsAudit(string? companyKey) =>
        !string.IsNullOrWhiteSpace(companyKey) && SHA256.HashData(Encoding.UTF8.GetBytes(companyKey.Trim().ToLowerInvariant()))[0] % 2 == 0;
}
