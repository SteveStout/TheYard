using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// infra/jobhunt.bicep sets the Function's app settings wholesale: a redeploy replaces every setting
/// the app holds with the list in the template. So a switch that is on in Azure and missing or off in
/// the template is a switch the next redeploy turns off without anybody asking. The tracker merger is
/// the one that matters most: the laptop no longer writes the tracker, so MERGER off means no row
/// reaches Job_Hunt_Tracker.csv at all (ADR: The tracker merger runs in Azure).
/// </summary>
public sealed partial class TemplateTests
{
    /// <summary>
    /// Names the Function reads that the template leaves out on purpose: MERGER_ROOT points the merger
    /// at a scratch folder for a test on Azure and is removed after; NIGHTLY_ANY_HOUR is a hand test of the clock;
    /// the Sheet mirror's Sheet id is private, set the same way. The secrets once set here by hand (the Google client,
    /// its refresh token, the dispatch token) are Key Vault references in the template now (VaultReferenceTests).
    /// </summary>
    // TODAY_CARD, FUNNEL, FRESH and POUNCE read unset as on (TodayCardTimer.Mode, FunnelTimer.Mode), so a redeploy that leaves them out cannot stop the morning card, the funnel line, the fresh pass or the pounce.
    // POUNCE_RUN reads unset as dry (PounceHandoff.Mode), so a redeploy that leaves it out can only take the hand-off back to a dry run, never make it send.
    // OUTCOMES and OUTCOME_SHEET read unset as off (OutcomesTimer.Mode), so a redeploy that leaves them out stops the outcomes pass and its Sheet tabs and changes nothing else; they are set by hand and recorded in SWITCHES.md.
    private static readonly string[] OutOfBand = ["MERGER_ROOT", "NIGHTLY_ANY_HOUR", "TRACKER_SHEET_ID", "TODAY_CARD", "FUNNEL", "FRESH", "POUNCE", "POUNCE_RUN", "OUTCOMES", "OUTCOME_SHEET"];

    [Fact]
    public void The_template_turns_the_tracker_merger_on()
    {
        var settings = Settings();
        Assert.True(settings.ContainsKey("MERGER"), "infra/jobhunt.bicep has no MERGER setting: a redeploy would stop the tracker merger, and no row would reach the tracker");
        Assert.Equal("on", settings["MERGER"]);
    }

    [Fact]
    public void The_template_keeps_the_appends_on_as_they_run_in_azure()
    {
        var settings = Settings();
        Assert.True(settings.ContainsKey("APPENDS"), "infra/jobhunt.bicep has no APPENDS setting: a redeploy would stop the .md appends, and no lane's note would reach state.md");
        Assert.Equal("on", settings["APPENDS"]);
    }

    [Fact]
    public void The_template_keeps_both_dispatches_on_as_they_run_in_azure()
    {
        var settings = Settings();
        Assert.Equal("on", settings.GetValueOrDefault("NIGHTLY_DISPATCH"));
        Assert.Equal("on", settings.GetValueOrDefault("BOOKKEEPING_DISPATCH"));
    }

    [Fact]
    public void The_template_keeps_the_sheet_mirror_on_because_it_is_the_sheet_s_only_writer()
    {
        var settings = Settings();
        Assert.True(settings.ContainsKey("SHEET_MIRROR"), "infra/jobhunt.bicep has no SHEET_MIRROR setting: a redeploy would stop the Sheet mirror");
        Assert.Equal("on", settings["SHEET_MIRROR"]);
    }

    [Fact]
    public void The_template_keeps_the_watch_in_shadow_so_a_redeploy_never_turns_its_heals_on()
    {
        var settings = Settings();
        Assert.True(settings.ContainsKey(WatchTick.Setting), "infra/jobhunt.bicep has no WATCH setting: a redeploy would stop the watch");
        Assert.Equal("shadow", settings[WatchTick.Setting]);
    }

    [Fact]
    public void The_template_keeps_the_ats_sweep_in_a_mode_it_runs_in()
    {
        var settings = Settings();
        Assert.True(settings.ContainsKey("ATS_SWEEP"), "infra/jobhunt.bicep has no ATS_SWEEP setting: a redeploy would stop the ATS sweep");
        Assert.Contains(settings["ATS_SWEEP"], new[] { "shadow", "on" });
    }

    [Fact]
    public void The_template_keeps_the_daily_card_on() => Assert.Equal("on", Settings().GetValueOrDefault("DAILY_CARD"));

    [Fact]
    public void The_template_keeps_the_leads_harvest_in_a_mode_it_runs_in() => Assert.Contains(Settings().GetValueOrDefault("LEADS") ?? "", new[] { "shadow", "on" });

    [Fact]
    public void The_template_carries_the_leads_list_in_shadow_until_it_is_switched_on()
    {
        // The shadow runs first (one setting a rung, rollback is the setting): the pass logs what it would fire.
        var settings = Settings();
        Assert.True(settings.ContainsKey("LEADS_LIST"), "infra/jobhunt.bicep has no LEADS_LIST setting: a redeploy would drop the leads list's mode");
        Assert.Contains(settings["LEADS_LIST"], new[] { "shadow", "on" });
        Assert.Equal("LEADS_LIST", Dispatch.Gate(LeadsHarvest.ListEvent));
    }

    [Fact]
    public void The_template_keeps_the_inbox_pass_acting_and_the_triage_run_on()
    {
        var settings = Settings();
        Assert.Equal("on", settings.GetValueOrDefault("ATS_SWEEP"));
        Assert.Equal("on", settings.GetValueOrDefault("LEADS"));
        Assert.True(settings.ContainsKey("TRIAGE"), "infra/jobhunt.bicep has no TRIAGE setting: a redeploy would stop the inbox pass's model step");
        Assert.Equal("on", settings["TRIAGE"]);
    }

    [Fact]
    public void The_template_sends_every_function_s_telemetry_to_application_insights()
    {
        var settings = Settings();
        Assert.True(settings.ContainsKey("APPLICATIONINSIGHTS_CONNECTION_STRING"), "infra/jobhunt.bicep has no APPLICATIONINSIGHTS_CONNECTION_STRING: a redeploy would cut every function off from Application Insights");
        Assert.Equal("appInsights.properties.ConnectionString", settings["APPLICATIONINSIGHTS_CONNECTION_STRING"]);
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt.bicep"));
        Assert.Contains("'Microsoft.Insights/components@", bicep, StringComparison.Ordinal);
        Assert.Contains("WorkspaceResourceId: logWorkspaceId", bicep, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_setting_the_function_reads_is_in_the_template_or_named_as_set_out_of_band()
    {
        var settings = Settings();
        // Every project of the Function but its tests: the host and the three rings under it (ADR-117).
        var read = Directory.EnumerateDirectories(Path.Combine(Root(), "functions"))
            .Where(folder => !Path.GetFileName(folder).EndsWith(".Tests", StringComparison.Ordinal))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                           && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(path => ReadName().Matches(File.ReadAllText(path)).Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();
        Assert.Contains("MERGER", read);
        var missing = read.Where(name => !settings.ContainsKey(name) && !OutOfBand.Contains(name)).ToList();
        Assert.True(missing.Count == 0, "read by the Function and not in infra/jobhunt.bicep: " + string.Join(", ", missing));
    }

    [Fact]
    public void The_template_carries_the_reply_run_for_human_mail_in_shadow_until_it_is_switched_on() =>
        Assert.Contains(Settings().GetValueOrDefault("REPLY_ON_HUMAN") ?? "", new[] { "shadow", "on" });

    [Fact]
    public void The_template_carries_the_reply_screen_in_shadow_so_a_deploy_never_turns_it_on() =>
        Assert.Equal(ReplyScreen.Shadow, Settings().GetValueOrDefault(ReplyScreen.Setting));

    [Fact]
    public void A_stopped_Function_emails_Steve_from_its_own_template_with_the_address_passed_at_deploy_time()
    {
        // Rung 8: its own template, so its deploy touches no app setting; the address is a parameter with no default,
        // so it is never written in the public repository; every ten minutes, no Merger run in the last thirty.
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-alerts.bicep"));
        Assert.Contains("param alertEmail string\n", bicep.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("@gmail.com", bicep, StringComparison.Ordinal);
        Assert.Contains("evaluationFrequency: 'PT10M'", bicep, StringComparison.Ordinal);
        Assert.Contains("requests | where timestamp > ago(30m) | summarize merged = countif(name == \"Merger\") | where merged == 0", bicep, StringComparison.Ordinal);
        Assert.DoesNotContain("appsettings", bicep, StringComparison.OrdinalIgnoreCase);
    }

    // The year-end plan's 7c: a failed or blocked run, the silent campaign and the silent
    // network pass are the watch's W12 readings, which heal or write one NOT WORKING line; none of them mails him.
    // The share's transactions alert is money and stays.
    [Fact]
    public void Only_a_stopped_Function_and_the_share_s_bill_mail_him_and_the_watch_reads_the_rest()
    {
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-alerts.bicep"));
        Assert.Equal(["alertGroup", "deadFunction", "shareTransactions", "shareEgress"], ResourceNames().Matches(bicep).Select(m => m.Groups[1].Value));
        Assert.DoesNotContain("alert-jobhunt-campaign-silent", bicep, StringComparison.Ordinal);
        Assert.DoesNotContain("alert-jobhunt-network-silent", bicep, StringComparison.Ordinal);
        Assert.DoesNotContain("outcome in (\"failed\", \"blocked\")", bicep, StringComparison.Ordinal);
        Assert.DoesNotContain("success == false", bicep, StringComparison.Ordinal);
        Assert.Contains("[Function(\"Watch\")]", File.ReadAllText(Path.Combine(Root(), "functions", "jobhunt", "WatchTimer.cs")), StringComparison.Ordinal);
    }

    // An ordinary lane hour is 30,000 to 37,000 calls for under 3 cents, so the line sits at four times a busy hour;
    // the money in November was the house's SAS downloads past the month's free 100 GB, so the second rule watches those.
    [Fact]
    public void The_share_mails_past_150000_calls_an_hour_and_past_5_GB_of_SAS_downloads_an_hour()
    {
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-alerts.bicep")).Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Contains("param transactionsPerHour int = 150000\n", bicep, StringComparison.Ordinal);
        Assert.Contains("param sasEgressBytesPerHour int = 5000000000\n", bicep, StringComparison.Ordinal);
        string egress = bicep[bicep.IndexOf("resource shareEgress ", StringComparison.Ordinal)..];
        egress = egress[..egress.IndexOf("\n}\n", StringComparison.Ordinal)];
        Assert.Contains("name: 'alert-jobhunt-share-egress'", egress, StringComparison.Ordinal);
        Assert.Contains("metricNamespace: 'Microsoft.Storage/storageAccounts/fileServices'", egress, StringComparison.Ordinal);
        Assert.Contains("metricName: 'Egress'", egress, StringComparison.Ordinal);
        Assert.Contains("threshold: sasEgressBytesPerHour", egress, StringComparison.Ordinal);
        Assert.Matches(@"name: 'Authentication'\s+operator: 'Include'\s+values: \[\s+'SAS'\s+\]", egress);
        Assert.Contains("windowSize: 'PT1H'", egress, StringComparison.Ordinal);
        Assert.Contains("evaluationFrequency: 'PT15M'", egress, StringComparison.Ordinal);
        Assert.Contains("actionGroupId: alertGroup.id", egress, StringComparison.Ordinal);
    }

    /// <summary>The app settings the template lists, by name: each a one-line { name: 'X', value: ... } entry.</summary>
    [Fact]
    public void The_share_is_transaction_optimized_because_its_bill_is_its_transactions()
    {
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt.bicep"));
        Assert.Contains("accessTier: 'TransactionOptimized'", bicep, StringComparison.Ordinal);
        Assert.DoesNotContain("accessTier: 'Hot'", bicep, StringComparison.Ordinal);
    }

    [Fact]
    public void The_share_has_a_transactions_alert_and_the_subscription_a_budget()
    {
        string alerts = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-alerts.bicep"));
        Assert.Contains("metricName: 'Transactions'", alerts, StringComparison.Ordinal);
        string budget = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-budget.bicep"));
        Assert.Contains("thresholdType: 'Forecasted'", budget, StringComparison.Ordinal);
        Assert.DoesNotContain("@", budget.Replace("@description", "", StringComparison.Ordinal).Replace("budgets@", "", StringComparison.Ordinal), StringComparison.Ordinal);
        // The default is a ceiling, not a pin: the live budget moved from $60 to $70 on 11/16 and the template follows it.
        Assert.InRange(int.Parse(BudgetAmount().Match(budget).Groups[1].Value, CultureInfo.InvariantCulture), 1, 70);
    }

    [Fact]
    public void Every_meter_that_can_run_away_has_a_rule_that_emails_and_the_subscription_an_anomaly_alert()
    {
        string meters = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-meters.bicep"));
        foreach (string rule in new[] { "alert-jobhunt-blob-transactions", "alert-jobhunt-blob-egress", "alert-jobhunt-function-executions", "alert-theyard-email-sends", "alert-theyard-bytes-sent", "alert-theyard-ingestion" })
        {
            Assert.Contains($"name: '{rule}'", meters, StringComparison.Ordinal);
        }

        Assert.Contains("metric: 'Egress'", meters, StringComparison.Ordinal);
        Assert.Contains("metric: 'OnDemandFunctionExecutionCount'", meters, StringComparison.Ordinal);
        Assert.Contains("'SendMail'", meters, StringComparison.Ordinal);
        // The mail rule fires at half the Azure-managed sender's 10 an hour (Microsoft's service limits), the figure the site's mail card divides by.
        Assert.Contains("param emailSendsPerHour int = 5\n", meters.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("metric: 'BytesSent'", meters, StringComparison.Ordinal);
        Assert.Contains("Usage | where", meters, StringComparison.Ordinal);
        Assert.Contains("actionGroupId: alertGroup.id", meters, StringComparison.Ordinal);
        string anomaly = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt-anomaly.bicep"));
        Assert.Contains("kind: 'InsightAlert'", anomaly, StringComparison.Ordinal);
        Assert.Contains("param alertEmail string\n", anomaly.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("@", anomaly.Replace("@description", "", StringComparison.Ordinal).Replace("scheduledActions@", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    private static Dictionary<string, string> Settings()
    {
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt.bicep"));
        return Setting().Matches(bicep).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
    }

    /// <summary>The repository's root: the nearest folder above the test's output that holds infra/jobhunt.bicep.</summary>
    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "infra", "jobhunt.bicep")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("infra/jobhunt.bicep not found above " + AppContext.BaseDirectory);
    }

    [GeneratedRegex(@"^resource (\w+) '[^']+' = \{", RegexOptions.Multiline)]
    private static partial Regex ResourceNames();

    [GeneratedRegex(@"\{\s*name:\s*'([A-Za-z0-9_]+)'\s*,\s*value:\s*'?([^'}]*?)'?\s*\}")]
    private static partial Regex Setting();

    [GeneratedRegex(@"^param amount int = (\d+)\r?$", RegexOptions.Multiline)]
    private static partial Regex BudgetAmount();

    [GeneratedRegex(@"GetEnvironmentVariable\(""([A-Za-z0-9_]+)""\)")]
    private static partial Regex ReadName();
}
