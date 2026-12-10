using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// The invite a research company gets (ResearchList): a row with no person, which the invites lane fills with the leader it
/// reads on the company's People page that morning (the lane's step 5, as for any "[First name]" row), and with no posting,
/// so its note is the cold shape the feed writes (FEED-LANE.md, One thing in common: the same stack, .NET, C# or Azure): the
/// hook names the company's remote .NET work from the row's evidence, then the proof line, the tagged link and the
/// no-oriented ask. The program rebuilds it like every cold note (JobLinkNote.Cold), so it leads with Check my work.
/// </summary>
public static partial class ResearchRows
{
    /// <summary>The proof line, from the closed proof list.</summary>
    public const string Proof = "I moved four apps onto one .NET platform on Azure and cut release cycle time 50%.";

    /// <summary>The stack the row's evidence names, in the order .NET, C#, Azure; .NET when it names none of them.</summary>
    /// <param name="why">The row's Why cell.</param>
    public static string Stack(string why)
    {
        string[] found = [.. new[] { (".NET", DotNet()), ("C#", CSharp()), ("Azure", Azure()) }.Where(term => term.Item2.IsMatch(why ?? string.Empty)).Select(term => term.Item1)];
        return found.Length switch
        {
            0 => ".NET",
            1 => found[0],
            _ => $"{string.Join(", ", found[..^1])} and {found[^1]}",
        };
    }

    /// <summary>The hook: the company's remote .NET work, in one sentence.</summary>
    /// <param name="company">The research row.</param>
    public static string Hook(ResearchCompany company) => $"Your team hires remote engineers for {Stack(company.Why)} work; same stack I build on.";

    /// <summary>The queued note, in the shape every queue block's note has, with the name and the code left for the program and the lane.</summary>
    /// <param name="company">The research row.</param>
    public static string Text(ResearchCompany company) =>
        $"[First name],\n\n{Hook(company)} {Proof}\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve";

    /// <summary>The row's source on the worklist: the list's path and the company's line, as a queue block's is file and line.</summary>
    /// <param name="company">The research row.</param>
    public static string Source(ResearchCompany company) => $"{ResearchList.Path}:{company.Line}";

    /// <summary>True when a worklist source is a research row's.</summary>
    /// <param name="source">The source.</param>
    public static bool Is(string source) => source.StartsWith(ResearchList.Path + ":", StringComparison.Ordinal);

    [GeneratedRegex(@"\.NET\b|\bdotnet\b|ASP\.NET", RegexOptions.IgnoreCase)]
    private static partial Regex DotNet();

    [GeneratedRegex(@"\bC#", RegexOptions.IgnoreCase)]
    private static partial Regex CSharp();

    [GeneratedRegex(@"\bAzure\b", RegexOptions.IgnoreCase)]
    private static partial Regex Azure();
}
