// The Foreman's four tools as the model sees them (ADR: The Foreman gets a model): each an AIFunction over the run's
// toolbox, so every call is checked, capped and logged in Application before the model reads a word of it.
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.AI;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

// #region foreman-functions
/// <summary>The four read-only tools, by the names and descriptions the eval's hash covers.</summary>
public static class ForemanFunctions
{
    /// <summary>The tools' names and descriptions, in order: what the model is told each one does.</summary>
    public static readonly IReadOnlyList<(string Name, string Description)> Described =
    [
        ("ReadCard", "One monitoring card's 24 hour report, by the card's key."),
        ("ReadFailures", "The failures Application Insights kept in a window: 1h, 24h or 7d."),
        ("ReadRecord", "A decision record ADR-nnn or an incident INC-nnn, whole."),
        ("ReadSource", "A named region of a source file, by its path from the repository's root and the region's name."),
    ];

    /// <summary>The four tools over one run's toolbox.</summary>
    /// <param name="tools">The run's toolbox.</param>
    public static IList<AITool> For(ForemanToolbox tools) =>
    [
        AIFunctionFactory.Create(([Description("The card's key, as the readings list it.")] string key, CancellationToken cancellation) => Tagged(key, () => tools.ReadCardAsync(key, cancellation)), Described[0].Name, Described[0].Description),
        AIFunctionFactory.Create(([Description("1h, 24h or 7d.")] string window, CancellationToken cancellation) => Tagged(window, () => tools.ReadFailuresAsync(window, cancellation)), Described[1].Name, Described[1].Description),
        AIFunctionFactory.Create(([Description("ADR-nnn or INC-nnn.")] string number, CancellationToken cancellation) => Tagged(number, () => tools.ReadRecordAsync(number, cancellation)), Described[2].Name, Described[2].Description),
        AIFunctionFactory.Create(([Description("The file's path from the repository's root.")] string path, [Description("The region's name.")] string region, CancellationToken cancellation) => Tagged(Path.GetFileName(path), () => tools.ReadSourceAsync(path, region, cancellation)), Described[3].Name, Described[3].Description),
    ];

    /// <summary>The tag the tool's span carries its argument in, which the trace's table reads; never a prompt or an answer.</summary>
    public const string ArgumentTag = "foreman.argument";

    private static Task<string> Tagged(string argument, Func<Task<string>> call)
    {
        Activity.Current?.SetTag(ArgumentTag, argument.Length <= 80 ? argument : argument[..80]);
        return call();
    }
}
// #endregion foreman-functions
