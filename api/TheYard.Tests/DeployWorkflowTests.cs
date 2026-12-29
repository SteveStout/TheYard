using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The deploy workflows. Until 19 October two of them carried the same constants
/// twice (ADR: A permanent address for the second site), and on 14 September one
/// was changed and the other was not: 1.0.0.128 pointed the first site at the Basic
/// database while the second site's workflow still named the paused one (ADR: The
/// SQL Server backend, addendum of 14 September). One web app now serves both
/// sites and The Shed (ADR: One web app for every .NET process), so one workflow
/// rolls it, and these hold that workflow to what it rolls and verifies.
/// </summary>
public class DeployWorkflowTests
{
    private static Dictionary<string, string> EnvOf(string workflow)
    {
        string path = Path.Combine(Repo.Root(), ".github", "workflows", workflow);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(File.ReadAllText(path), @"^\s{6}([A-Z_]+): (\S+)\s*$", RegexOptions.Multiline))
        {
            values[match.Groups[1].Value] = match.Groups[2].Value;
        }

        return values;
    }

    // #region job-hunt-paths
    /// <summary>
    /// A push that changes only the job hunt's files (its Function, its template, its nightly
    /// workflow) rolls nothing: the two deploys ignore those paths, so the version's image tag is
    /// written once, by the gate's own push. On 20 October a job-hunt commit rebuilt 1.0.4.0's
    /// image under the same tag with its own commit in the footer and failed Verify's commit check
    /// (the review of 1.0.4.0, preflight).
    /// </summary>
    [Fact]
    public void A_push_that_changes_only_the_job_hunt_rolls_nothing()
    {
        foreach (string name in new[] { "deploy.yml", "deploy-render.yml" })
        {
            string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", name));
            var ignored = Regex.Match(workflow, @"paths-ignore:\s*((?:\s*- '[^']+'\s*)+)", RegexOptions.Multiline);
            Assert.True(ignored.Success, $"{name} ignores no paths");
            foreach (string path in new[] { "functions/**", "infra/jobhunt.bicep", ".github/workflows/nightly.yml" })
            {
                Assert.Contains($"- '{path}'", ignored.Groups[1].Value, StringComparison.Ordinal);
            }
            Assert.DoesNotContain("- 'samples/", ignored.Groups[1].Value, StringComparison.Ordinal);
        }
        // The folders the filter names are the job hunt's, and the job hunt has no file outside them.
        foreach (string path in new[] { "functions", Path.Combine("infra", "jobhunt.bicep"), Path.Combine(".github", "workflows", "nightly.yml") })
        {
            Assert.True(Path.Exists(Path.Combine(Repo.Root(), path)), $"{path} is named by the filter and is not in the tree");
        }
    }
    // #endregion job-hunt-paths

    // #region one-registry
    /// <summary>
    /// The images go to GitHub's registry alone (ADR-009, the addendum on retiring the Azure registry): neither
    /// workflow signs in to the Azure registry, pushes its tag or prunes it, and the keep-ten step that pruned it
    /// after each roll is gone with it.
    /// </summary>
    [Theory]
    [InlineData("deploy.yml")]
    [InlineData("deploy-render.yml")]
    public void Each_deploy_pushes_to_GitHub_s_registry_alone_and_prunes_no_Azure_registry(string file)
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", file));
        foreach (string gone in new[] { "az acr", "azurecr.io", "REGISTRY_NAME", "Keep the newest ten images", "${{ env.IMAGE }}", "IMAGE=$ACR" })
        {
            Assert.DoesNotContain(gone, workflow, StringComparison.Ordinal);
        }
        Assert.Contains("${{ env.GHCR_IMAGE }}", workflow, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every image is one manifest, so the tag a roll pulls is the whole image and the undo's previous tag is too:
    /// provenance or a second platform would make each an index with children of its own.
    /// </summary>
    [Fact]
    public void Every_image_build_is_a_single_manifest_so_a_tag_is_a_whole_image()
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "deploy.yml"));
        int builds = Regex.Matches(workflow, @"uses: docker/build-push-action@").Count;
        Assert.True(builds > 0, "deploy.yml should build an image");
        Assert.Equal(builds, Regex.Matches(workflow, @"^\s+provenance: false\s*$", RegexOptions.Multiline).Count);
        Assert.DoesNotContain("platforms:", workflow, StringComparison.Ordinal);
    }

    /// <summary>
    /// The templates name no Azure registry: main.bicep reads none and outputs no login server, and neither web app
    /// carries an identity for a registry pull, because a public package needs none.
    /// </summary>
    [Fact]
    public void The_templates_name_no_azure_registry()
    {
        foreach (string template in new[] { "main.bicep", "appservice.bicep", "render.bicep" })
        {
            string text = File.ReadAllText(Path.Combine(Repo.Root(), "infra", template));
            Assert.DoesNotContain("Microsoft.ContainerRegistry", text, StringComparison.Ordinal);
            Assert.DoesNotContain("acrLoginServer", text, StringComparison.Ordinal);
            Assert.DoesNotContain("acrUserManagedIdentityID", text, StringComparison.Ordinal);
        }
    }
    // #endregion one-registry

    // #region warm-edge
    [Theory]
    [InlineData("deploy.yml")]
    public void Each_deploy_warms_the_edge_through_the_public_address_after_the_site_answers_and_never_fails_for_it(string file)
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", file));
        int verify = workflow.IndexOf("- name: Verify", StringComparison.Ordinal);
        int step = workflow.IndexOf("- name: Warm the edge", StringComparison.Ordinal);
        Assert.True(step > verify && verify > 0, $"{file} should warm the edge after Verify");
        string body = workflow[step..workflow.IndexOf("#endregion warm-edge", step, StringComparison.Ordinal)];
        Assert.Contains("continue-on-error: true", body, StringComparison.Ordinal);
        Assert.Contains("node scripts/warm-edge.mjs \"$SITE\" deploy", body, StringComparison.Ordinal);
        Assert.Contains("node scripts/warm-edge.mjs \"$COSMOS_SITE\" deploy", body, StringComparison.Ordinal);
        Assert.StartsWith("https://theyard", EnvOf(file)["SITE"], StringComparison.Ordinal);
        Assert.Contains("TheYard-SelfRead/1", File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "warm-edge.mjs")), StringComparison.Ordinal);
        // The purge comes first, so the warm refills the edge with this build and never keeps yesterday's.
        int purge = body.IndexOf("https://api.netlify.com/api/v1/purge", StringComparison.Ordinal);
        int warm = body.IndexOf("node scripts/warm-edge.mjs", StringComparison.Ordinal);
        Assert.True(purge > 0 && purge < warm, $"{file} should purge the edge before it warms it");
        Assert.Contains("NETLIFY_TOKEN: ${{ secrets.NETLIFY_TOKEN }}", body, StringComparison.Ordinal);
    }
    // #endregion warm-edge

    // #region listen-first-verify
    /// <summary>
    /// The container listens before its catalogue has loaded (ADR: The ports learn to wait,
    /// the addendum on listening first), so a deploy is done only when readiness says the
    /// catalogue is in: each deploy's Verify step polls /readyz, and reads the filters, which
    /// need the catalogue, only after it.
    /// </summary>
    [Theory]
    [InlineData("deploy.yml")]
    public void Each_deploy_waits_for_readiness_before_it_reads_the_filters(string file)
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", file));
        int verify = workflow.IndexOf("- name: Verify", StringComparison.Ordinal);
        Assert.True(verify > 0, $"{file} should have a Verify step");
        int poll = workflow.IndexOf("\"$ORIGIN/readyz\"", verify, StringComparison.Ordinal);
        int facets = workflow.IndexOf("\"$ORIGIN/api/facets\"", verify, StringComparison.Ordinal);
        Assert.True(poll > verify, $"{file} should poll the origin's /readyz in Verify");
        Assert.True(facets > poll, $"{file} should read the filters only after readiness");
        string loop = workflow[workflow.LastIndexOf("for i in $(seq 1 120)", poll, StringComparison.Ordinal)..poll];
        Assert.Contains("for i in $(seq 1 120)", loop, StringComparison.Ordinal);
    }
    // #endregion listen-first-verify

    // #region verify-budget
    /// <summary>
    /// Verify's wait for the version is sized from the rolls it reads: the new container
    /// starts 8 to 12 minutes after the image push and is ready 2 to 3.5 minutes after that,
    /// and a ten-minute wait reported a roll that worked as a failure (Deploy #282). Each
    /// deploy waits twenty-five minutes for the version, gives each read thirty seconds,
    /// because an API read waits for the catalogue, and holds the job open longer than
    /// Verify can take (ADR: The deploy pipeline, the addendum on sizing Verify).
    /// </summary>
    [Theory]
    [InlineData("deploy.yml")]
    public void Each_deploy_waits_long_enough_for_the_roll_it_measured(string file)
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", file));
        int verify = workflow.IndexOf("- name: Verify", StringComparison.Ordinal);
        int ready = workflow.IndexOf("\"$ORIGIN/readyz\"", verify, StringComparison.Ordinal);
        Assert.True(verify > 0 && ready > verify, $"{file} should wait for the version before readiness");
        string wait = workflow[verify..ready];
        var budget = Regex.Match(wait, @"^\s+budget=(\d+)\s*$", RegexOptions.Multiline);
        Assert.True(budget.Success, $"{file} should name its wait for the version as budget=");
        Assert.Equal(1500, int.Parse(budget.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains("--max-time 30 \"$ORIGIN/api/version\"", wait, StringComparison.Ordinal);
        Assert.DoesNotContain("--max-time 10 \"$ORIGIN/api/version\"", wait, StringComparison.Ordinal);
        var job = Regex.Match(workflow, @"^    timeout-minutes: (\d+)\s*$", RegexOptions.Multiline);
        Assert.True(job.Success, $"{file} should give its job a timeout");
        // The version's twenty-five minutes, readiness's ten, and ten for what comes before Verify.
        Assert.True(int.Parse(job.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * 60 >= 1500 + 600 + 600, $"{file}'s job ends before its Verify can");
    }
    // #endregion verify-budget

    // #region ghcr-push
    /// <summary>
    /// Both images go to GitHub's registry (ADR-009, the addenda of 1.0.4.77 and on retiring the Azure registry): the
    /// workflow's token signs in with packages:write and nothing more, and each build pushes its version's tag there
    /// alone, which is also the tag the undo rolls back to.
    /// </summary>
    [Theory]
    [InlineData("deploy.yml", "theyard")]
    [InlineData("deploy-render.yml", "theyard-render")]
    public void Each_image_is_pushed_to_GitHub_s_registry(string file, string image)
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", file));
        Assert.Contains("  packages: write", workflow, StringComparison.Ordinal);
        Assert.Contains($"GHCR_IMAGE=ghcr.io/stevestout/{image}:v$N", workflow, StringComparison.Ordinal);
        Assert.Contains("uses: docker/login-action@v4", workflow, StringComparison.Ordinal);
        Assert.Contains("registry: ghcr.io", workflow, StringComparison.Ordinal);
        Assert.Contains("password: ${{ secrets.GITHUB_TOKEN }}", workflow, StringComparison.Ordinal);
        string build = workflow[workflow.IndexOf("- name: Build and push", StringComparison.Ordinal)..];
        Assert.Contains("tags: |\n            ${{ env.GHCR_IMAGE }}\n", build.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
    }
    // #endregion ghcr-push

    // #region ghcr-roll
    /// <summary>
    /// Each roll pulls from GitHub's registry (ADR-009, the addendum of 1.0.4.88): the web app's image is the ghcr.io
    /// tag of the version, and the identity's registry pull is turned off in the same write, because a public package
    /// needs no credential and App Service would otherwise offer the identity's to a registry that never issued it.
    /// Both templates say the same, so a deployment of either cannot put the old pull back.
    /// </summary>
    [Theory]
    [InlineData("deploy.yml", "appservice.bicep")]
    [InlineData("deploy-render.yml", "render.bicep")]
    public void Each_roll_pulls_from_GitHub_s_registry_with_no_credential(string file, string template)
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", file));
        Assert.Contains("--linux-fx-version \"DOCKER|$GHCR_IMAGE\" --generic-configurations '{\"acrUseManagedIdentityCreds\": false}'", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("--linux-fx-version \"DOCKER|$IMAGE\"", workflow, StringComparison.Ordinal);
        string infra = File.ReadAllText(Path.Combine(Repo.Root(), "infra", template));
        Assert.Contains("acrUseManagedIdentityCreds: false", infra, StringComparison.Ordinal);
        Assert.DoesNotContain("acrUseManagedIdentityCreds: true", infra, StringComparison.Ordinal);
    }
    // #endregion ghcr-roll

    // #region deploy-render
    /// <summary>
    /// The renderer rolls on the same push as the two sites, as the same version, and is done when it
    /// answers its own readiness with that version (ADR: A rendering service beside the API). The
    /// version comes from the changelog the way Deploy reads it, the image is one manifest like every
    /// other, and its wait is sized like the sites'.
    /// </summary>
    [Fact]
    public void The_renderer_rolls_as_the_version_the_sites_roll_and_waits_for_its_own_readiness()
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "deploy-render.yml"));
        string deploy = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "deploy.yml"));
        Assert.Contains("file: render/Dockerfile", workflow, StringComparison.Ordinal);
        Assert.Contains("GHCR_IMAGE=ghcr.io/stevestout/theyard-render:v$N", workflow, StringComparison.Ordinal);
        Assert.Contains("provenance: false", workflow, StringComparison.Ordinal);
        Assert.Contains("APP_VERSION=${{ env.APP_VERSION }}", workflow, StringComparison.Ordinal);
        string versionLine = Regex.Match(deploy, @"VERSIONS=\$\(sed -n '([^']+)' docs/CHANGELOG\.md\)").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(versionLine), "deploy.yml should read the version from the changelog");
        Assert.Contains($"sed -n '{versionLine}' docs/CHANGELOG.md", workflow, StringComparison.Ordinal);
        int verify = workflow.IndexOf("- name: Verify", StringComparison.Ordinal);
        Assert.True(verify > 0, "deploy-render.yml should verify the roll");
        string wait = workflow[verify..];
        Assert.Contains("budget=1500", wait, StringComparison.Ordinal);
        Assert.Contains("--max-time 30 \"$ORIGIN/readyz\"", wait, StringComparison.Ordinal);
        Assert.Contains("\\\"version\\\":\\\"$APP_VERSION\\\"", wait, StringComparison.Ordinal);
        Assert.Equal(EnvOf("deploy.yml")["RG"], EnvOf("deploy-render.yml")["RG"]);
    }
    // #endregion deploy-render

    // #region one-web-app
    /// <summary>
    /// Deploy rolls the one web app the template describes, and nothing rolls the three it
    /// replaced (ADR: One web app for every .NET process).
    /// </summary>
    [Fact]
    public void Deploy_rolls_the_one_web_app_the_template_describes_and_the_retired_deploys_are_gone()
    {
        var env = EnvOf("deploy.yml");
        Assert.Equal("APP-THEYARD-ONE-SS-ZMNETJ67BN5H2", env["APP"]);
        Assert.Equal($"https://{env["APP"].ToLowerInvariant()}.azurewebsites.net", env["ORIGIN"]);
        Assert.Contains("'APP-${toUpper(baseName)}-ONE-${toUpper(ownerTag)}-${toUpper(suffix)}'", File.ReadAllText(Path.Combine(Repo.Root(), "infra", "appservice.bicep")), StringComparison.Ordinal);
        foreach (string retired in new[] { "deploy-cosmos.yml", "deploy-shed.yml" })
        {
            Assert.False(File.Exists(Path.Combine(Repo.Root(), ".github", "workflows", retired)), $"{retired} rolled a web app that no longer exists");
        }
        Assert.False(env.ContainsKey("ACR"), "deploy.yml names no Azure registry since it was retired");
    }

    /// <summary>
    /// Before any domain, Verify reads the other two names at the origin, as the edge sends
    /// them: the Cosmos DB site's name must get Azure Cosmos DB with no store named, and The
    /// Shed's name must reach The Shed's own health check and page. A roll that lost the host
    /// routing would otherwise go green while one domain served the other site's store.
    /// </summary>
    [Fact]
    public void Verify_reads_each_name_at_the_origin_before_any_domain()
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "deploy.yml"));
        int names = workflow.IndexOf("#region verify-names", StringComparison.Ordinal);
        int domains = workflow.IndexOf("#region verify-domains", StringComparison.Ordinal);
        Assert.True(names > 0 && domains > names, "deploy.yml should read the names at the origin before the domains");
        string body = workflow[names..domains];
        Assert.Contains("-H \"X-Yard-Host: ${COSMOS_SITE#https://}\" \"$ORIGIN/api/stores\"", body, StringComparison.Ordinal);
        Assert.Contains("'\"current\":\"cosmos\"'", body, StringComparison.Ordinal);
        Assert.Contains("-H \"X-Yard-Host: ${SHED_SITE#https://}\" \"$ORIGIN/healthz\"", body, StringComparison.Ordinal);
        Assert.Contains("<title>The Shed</title>", body, StringComparison.Ordinal);
        Assert.Equal("X-Yard-Host", TheYard.Api.Shared.Instance.SiteHosts.HeaderName);
    }

    /// <summary>
    /// The edge moves after Deploy succeeds and never beside it, and reads both names until each
    /// serves the build: a rule that moved before its origin was verified would send visitors to a
    /// web app still starting (ADR: One web app for every .NET process).
    /// </summary>
    [Fact]
    public void The_edge_moves_only_after_deploy_succeeds_and_reads_both_names()
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "edge-branch.yml"));
        Assert.Contains("workflow_run:\n    workflows: [Deploy]\n    types: [completed]", workflow.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("github.event.workflow_run.conclusion == 'success'", workflow, StringComparison.Ordinal);
        Assert.Contains("git diff --quiet origin/edge HEAD -- edge/ netlify.toml", workflow, StringComparison.Ordinal);
        Assert.Contains("https://theyard.stevenstout.biz https://theyard-cosmos.stevenstout.biz", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("  push:", workflow, StringComparison.Ordinal);
    }

    /// <summary>
    /// Netlify's ignore rule builds when its build cache is cold: Netlify then hands the build its
    /// own commit as the cached one, the diff is empty, and on 14 December that skipped the edge
    /// change that put the blog at /blog (ADR: Edge deploy economics, the addendum on the cold cache).
    /// </summary>
    [Fact]
    public void The_edge_builds_when_netlify_has_no_cached_commit_to_compare()
    {
        string toml = File.ReadAllText(Path.Combine(Repo.Root(), "netlify.toml"));
        Assert.Contains(
            "ignore = \"[ \\\"$CACHED_COMMIT_REF\\\" != \\\"$COMMIT_REF\\\" ] && git diff --quiet $CACHED_COMMIT_REF $COMMIT_REF -- edge/ netlify.toml\"",
            toml,
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_deploy_points_at_the_database_the_record_says_the_sites_run_on()
    {
        // The Basic tier beside the paused serverless one, Steve's pick on 14 September.
        Assert.Equal("sqldb-theyard-ss-basic", EnvOf("deploy.yml")["SQL_DB"]);
    }
    // #endregion one-web-app

    /// <summary>
    /// The LinkedIn app's two values reach the site as references to the vault (ADR: LinkedIn posting through the
    /// self-serve API, and ADR-072's addendum on the vault): the roll writes them whether or not the secrets exist, and
    /// one whose secret is missing reads as unset, so a roll before the hookup neither warns nor fails and the card
    /// says "Not set up yet". The roll step is handed no repository secret, and the names the gate still passes stay
    /// declared and optional so its call stays valid.
    /// </summary>
    [Fact]
    public void The_LinkedIn_app_s_two_values_are_references_the_roll_writes_before_they_exist()
    {
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "deploy.yml")).Replace("\r\n", "\n", StringComparison.Ordinal);
        int roll = workflow.IndexOf("- name: Roll the site", StringComparison.Ordinal);
        string step = workflow[roll..workflow.IndexOf("#endregion secrets", roll, StringComparison.Ordinal)];
        Assert.DoesNotContain("${{ secrets.", step, StringComparison.Ordinal);
        foreach (var (secret, setting, name) in new[] { ("LINKEDIN_CLIENT_ID", "LinkedIn__ClientId", "linkedin-client-id"), ("LINKEDIN_CLIENT_SECRET", "LinkedIn__ClientSecret", "linkedin-client-secret") })
        {
            Assert.Contains($"      {secret}:\n        required: false", workflow, StringComparison.Ordinal);
            Assert.Contains($"\"{setting}\": \"{name}\",", step, StringComparison.Ordinal);
        }
        Assert.Contains("      YARD_AUTH_SIGNING_KEY:\n        required: false", workflow, StringComparison.Ordinal);
        Assert.Contains("      ADMIN_KEY:\n        required: false", workflow, StringComparison.Ordinal);
    }
}
