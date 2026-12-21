using JobHunt.Domain.Features.Campaign;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The words a Track A email runs to at most (ADR-075's row), counted as LeaderTemplateTests counts them: every line but the
/// bare link, split on spaces. Sixty for every template, seventy-five for a template that carries the fit line (Steve,
/// 20 December 2026 19:00 CST, "I approve all of these"), because every full line the posting data could give ran 61 to 66.
/// </summary>
public static class EmailWords
{
    /// <summary>The most words a Track A email may run to, its bare link not counted.</summary>
    public const int Max = 60;

    /// <summary>The most words a template with the fit line may run to (A v4 on, A v5 on, P v3 on, P v4 on).</summary>
    public const int FitMax = 75;

    /// <summary>
    /// A template's cap: <see cref="FitMax"/> when it carries the fit line, or for Template C (the approval of 20 December 2026 named
    /// it with the cap), else <see cref="Max"/>.
    /// </summary>
    public static int MaxFor(CampaignTemplate template) =>
        template.Text.Contains(FitLine.Slot, StringComparison.Ordinal) || template.Id == CampaignTemplate.AuditId ? FitMax : Max;

    /// <summary>The cap in words, as a hold reason names it.</summary>
    public static string Words(int max) => max == FitMax ? "seventy-five" : "sixty";

    /// <summary>The email's words, its bare link lines left out.</summary>
    public static int Count(string text) =>
        text.Split('\n').Where(line => !line.StartsWith("https://", StringComparison.Ordinal)).Sum(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
}
