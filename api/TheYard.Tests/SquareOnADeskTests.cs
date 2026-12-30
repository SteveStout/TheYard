namespace TheYard.Tests;

/// <summary>
/// Square on a desk (ADR: Square on a desk): from 1280 every page that opens with the shared page head ends its two
/// columns on one line, and a page's full part runs under both once the side's cards end. The browser measures it
/// (tests/e2e/square.spec.ts) and StyleRulesTests holds the page head's sheet to the rule; this class holds the
/// measurement honest: the browser check opens every page that draws the page head, read from the components that
/// really draw it, so the next page that uses it is measured from the day it does.
/// </summary>
public class SquareOnADeskTests
{
    /// <summary>The address each component that draws the page head opens at, as the browser check names it.</summary>
    private static readonly Dictionary<string, string> Addresses = new(StringComparer.Ordinal)
    {
        ["LandingHead.tsx"] = "'/'",
        ["ReviewVerdict.tsx"] = "'/?view=review'",
        ["AboutPage.tsx"] = "'/?view=about'",
        ["BlogPage.tsx"] = "'/?view=blog'",
        ["StackPage.tsx"] = "'/?view=stack'",
        ["FactoryPage.tsx"] = "'/?view=factory'",
        ["AdminPanel.tsx"] = "'/?view=admin'",
    };

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Repo.Root(), .. parts]));

    [Fact]
    public void The_browser_check_opens_every_page_that_draws_the_page_head_at_every_desk_width()
    {
        string spec = Read("tests", "e2e", "square.spec.ts");
        Assert.Contains("const WIDTHS = [1280, 1440, 1920];", spec, StringComparison.Ordinal);

        var drawers = Directory
            .EnumerateFiles(Path.Combine(Repo.Root(), "src", "components"), "*.tsx", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("<PageHead", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToList();

        Assert.True(drawers.Count >= 4, $"only {drawers.Count} components draw the page head; the walk reads the wrong folder");
        var unmeasured = drawers
            .Where(file => !Addresses.TryGetValue(file, out string? address) || !spec.Contains(address, StringComparison.Ordinal))
            .ToList();
        Assert.True(
            unmeasured.Count == 0,
            "these draw the page head and square.spec.ts does not open their page: " + string.Join(", ", unmeasured)
            + " (add the page's address to PAGES there and to Addresses here)");
    }
}
