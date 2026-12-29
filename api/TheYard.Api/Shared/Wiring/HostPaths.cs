namespace TheYard.Api.Shared.Wiring;

/// <summary>
/// Where this process finds the files it serves, found once at startup by walking
/// up from the content root, so `dotnet run`, the test host and the image all
/// resolve them from one line.
/// </summary>
/// <param name="DataPath">The dataset, data/vehicles.json.</param>
/// <param name="ReadmePath">The README, whose folder is the repository root.</param>
/// <param name="TestResultsPath">Every test result from the gate that shipped this build, beside the dataset
/// (ADR: The five-minute gate, the addendum on every check running once).</param>
/// <param name="RecommendationsPath">What colleagues say, data/recommendations.json, beside the dataset
/// (ADR: The sidebar, the addendum on the column on the right).</param>
/// <param name="ResumePath">The resume the About section serves.</param>
/// <param name="ManifestPath">The photo manifest.</param>
/// <param name="ImagesRoot">The photographs, served under /api/images.</param>
/// <param name="RepoRoot">The folder README.md sits in, in the image and in a checkout: live code samples
/// (ADR-014) read whitelisted source files under it.</param>
/// <param name="AssetsRoot">The built site's hashed files, wwwroot/assets, where SiteFace finds the font.</param>
public sealed record HostPaths(
    string DataPath,
    string ReadmePath,
    string TestResultsPath,
    string RecommendationsPath,
    string ResumePath,
    string ManifestPath,
    string ImagesRoot,
    string RepoRoot,
    string AssetsRoot)
{
    /// <summary>The hook on each page a reader is sent to, data/hooks.json, beside the dataset (ADR-132, A hook on every page).</summary>
    public string HooksPath => Path.Combine(Path.GetDirectoryName(DataPath)!, "hooks.json");

    /// <summary>The plain index for AI tools, data/llms.txt, beside the dataset: /llms.txt is this text with the blog's posts read live
    /// (ADR: Search engines are told about every post).</summary>
    public string LlmsPath => Path.Combine(Path.GetDirectoryName(DataPath)!, "llms.txt");

    /// <summary>The documents' sitemap /sitemap.xml starts from: the built site's copy in wwwroot, which the image's build stamped,
    /// else public/sitemap.xml in a checkout or the test host, which has no built site (ADR: Search engines are told about every post).</summary>
    public string DocumentsSitemapPath
    {
        get
        {
            string built = Path.Combine(Path.GetDirectoryName(AssetsRoot)!, "sitemap.xml");
            return File.Exists(built) ? built : Path.Combine(RepoRoot, "public", "sitemap.xml");
        }
    }

    /// <summary>The blog's backfill of topics by slug, data/blog/topics.json, beside the dataset (ADR-113, the addendum on the read model).</summary>
    public string BlogTopicsPath => Path.Combine(Path.GetDirectoryName(DataPath)!, "blog", "topics.json");

    /// <summary>Finds every path from the content root the host was started in.</summary>
    public static HostPaths Find(string contentRoot)
    {
        string dataPath = FindUpward(contentRoot, Path.Combine("data", "vehicles.json"));
        string readmePath = FindUpward(contentRoot, "README.md");
        return new HostPaths(
            dataPath,
            readmePath,
            Path.Combine(Path.GetDirectoryName(dataPath)!, "test-results.json"),
            Path.Combine(Path.GetDirectoryName(dataPath)!, "recommendations.json"),
            Path.Combine(contentRoot, "wwwroot", "docs", "resume.pdf"),
            Path.Combine(contentRoot, "photo-manifest.json"),
            Path.Combine(contentRoot, "wwwroot", "images"),
            Path.GetDirectoryName(readmePath)!,
            Path.Combine(contentRoot, "wwwroot", "assets"));
    }

    #region find-upward
    // Started from three different folders (dotnet run, the test host's bin
    // directory, /app in the image), so nothing may assume a fixed depth. Walking
    // up until the file appears works from all three, and the throw names what
    // was missing instead of failing later as a null.
    private static string FindUpward(string startDirectory, string relativePath)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        throw new FileNotFoundException($"Could not locate {relativePath} in or above {startDirectory}");
    }
    #endregion find-upward
}
