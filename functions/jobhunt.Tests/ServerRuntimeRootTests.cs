using System.Text.RegularExpressions;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Where the box's program finds its runtime. The machine lanes' build is framework dependent, so its apphost starts
/// on whatever .NET the unit's DOTNET_ROOT holds. The apt install under /usr/lib/dotnet holds .NET 10 only and needs
/// root to change; the user's own folder, ~/.dotnet, holds 10 and 11 side by side. A build moved to net11.0 under a
/// unit that still names /usr/lib/dotnet does not start, and the first anybody hears of it is a missed 6 AM run
/// (ADR: Moving to .NET 11 in four ships, ship 2). So every unit that runs the build, and the pounce handoff that
/// starts it by hand, name the same folder, the user's.
/// </summary>
public sealed partial class ServerRuntimeRootTests
{
    [Fact]
    public void Every_way_the_box_starts_the_program_names_the_users_own_runtime()
    {
        string root = CampaignSqlTests.Root();
        var units = Directory.GetFiles(Path.Combine(root, "server", "systemd"), "*.service")
            .Where(unit => File.ReadAllText(unit).Contains("jobhunt-server/JobHunt.Server", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(units);
        foreach (string unit in units)
        {
            Assert.Equal("%h/.dotnet", DotnetRoot().Match(File.ReadAllText(unit)).Groups[1].Value);
        }

        string handoff = File.ReadAllText(Path.Combine(root, "functions", "JobHunt.Domain", "Features", "Jobs", "PounceHandoff.cs"));
        Assert.Equal("$HOME/.dotnet", HandoffRoot().Match(handoff).Groups[1].Value);
        Assert.DoesNotContain("/usr/lib/dotnet", handoff, StringComparison.Ordinal);
    }

    /// <summary>A unit's DOTNET_ROOT line, its value up to the end of the line.</summary>
    [GeneratedRegex(@"^Environment=DOTNET_ROOT=(\S+)\s*$", RegexOptions.Multiline)]
    private static partial Regex DotnetRoot();

    /// <summary>The handoff's systemd-run -E DOTNET_ROOT value, up to the next space.</summary>
    [GeneratedRegex(@"-E DOTNET_ROOT=(\S+) ")]
    private static partial Regex HandoffRoot();
}
