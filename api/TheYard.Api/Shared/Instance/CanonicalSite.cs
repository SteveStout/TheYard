namespace TheYard.Api.Shared.Instance;

/// <summary>
/// The origin every canonical link is written against, the public address the edge serves (Azure:Resources:PublicSite),
/// the one render/heads.ts writes as SITE, without its trailing slash; BlogSitemapTests holds the two equal. From
/// configuration, because no name of this deployment is written in the code. Shared, because the blog's sitemap and
/// llms.txt write a post's address against it and the documents name their page against it (DocumentationEndpoints).
/// </summary>
/// <param name="Origin">The scheme and host, with no trailing slash.</param>
public sealed record CanonicalSite(string Origin)
{
    /// <summary>The configured public address; empty when none is set, which writes every address from the root of whichever site is read.</summary>
    /// <param name="configuration">The host's configuration.</param>
    public static CanonicalSite From(IConfiguration configuration) =>
        new((configuration["Azure:Resources:PublicSite"] ?? "").TrimEnd('/'));
}
