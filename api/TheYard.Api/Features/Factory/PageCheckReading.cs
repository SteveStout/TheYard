// The every-page reading as the releases route reads it (ADR: The factory page leads with the gates): the Site check
// station's "252 of 252 pages up" is the last sweep this process took of every address it serves, the one the Admin
// tab's Pages card draws, and nothing is drawn before the first sweep finishes.
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Api.Features.Factory;

/// <summary>Reads the page sweep's last report.</summary>
/// <param name="runner">The sweep; null where none is registered, which reads as no sweep yet.</param>
public sealed class PageCheckReading(PageStatusRunner? runner) : IPageCheck
{
    /// <inheritdoc/>
    public GatePages? Last() => runner?.Last is { Checked: > 0 } report ? new GatePages(report.Up, report.Checked, report.At) : null;
}
