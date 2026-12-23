using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The dev server's proxy (vite.config.ts, apiProxy) sends the API its own addresses and nothing else. A key without
/// a caret is a prefix: '/about' sent /about-lead.svg and /about-birdhouse.svg, the About page's drawings in public/,
/// to the API instead of the dev server. Every key outside the API's two folders is a whole address, the shape
/// /review uses (ADR: One layout on every page).
/// </summary>
public class DevProxyTests
{
    /// <summary>The two keys that are folders, every address under them the API's.</summary>
    private static readonly string[] Folders = ["/api", "/blog/images"];

    private static IReadOnlyList<string> Keys()
    {
        string config = File.ReadAllText(Path.Combine(Repo.Root(), "vite.config.ts"));
        Match block = Regex.Match(config, @"const apiProxy = \{(?<body>.*?)\n\};", RegexOptions.Singleline);
        Assert.True(block.Success, "vite.config.ts should hold the proxy as const apiProxy = { ... };");
        return [.. Regex.Matches(block.Groups["body"].Value, @"^\s*'(?<key>[^']+)':", RegexOptions.Multiline)
            .Select(match => match.Groups["key"].Value.Replace(@"\\", @"\", StringComparison.Ordinal))];
    }

    [Fact]
    public void Every_key_but_the_API_s_two_folders_is_a_whole_address()
    {
        var keys = Keys();
        Assert.Contains("/api", keys);
        var loose = keys.Where(key => !Folders.Contains(key) && !(key.StartsWith('^') && key.EndsWith('$'))).ToList();
        Assert.True(loose.Count == 0, $"these proxy keys are prefixes, so any address that starts with them goes to the API: {string.Join(", ", loose)}; write each as '^/name(\\\\?.*)?$'");
    }

    [Theory]
    [InlineData("/about", true)]
    [InlineData("/about?code=k7f2qa", true)]
    [InlineData("/about-lead.svg", false)]
    [InlineData("/about-birdhouse.svg", false)]
    public void The_About_page_goes_to_the_API_and_its_drawings_stay_the_dev_server_s(string address, bool api)
    {
        string about = Keys().Single(key => key.StartsWith("^/about", StringComparison.Ordinal));
        Assert.Equal(api, Regex.IsMatch(address, about));
    }
}
