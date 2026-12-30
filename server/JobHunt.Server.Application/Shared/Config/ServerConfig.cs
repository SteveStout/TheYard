namespace JobHunt.Server.Application.Shared.Config;

/// <summary>One lane's settings: appsettings.json ships them, and the local config overrides them line by line.</summary>
public sealed class LaneConfig
{
    /// <summary>The model id the lane runs on.</summary>
    public string Model { get; set; } = "claude-sonnet-5-5";

    /// <summary>The CLI's effort level.</summary>
    public string Effort { get; set; } = "low";

    /// <summary>The CLI's turn ceiling.</summary>
    public int MaxTurns { get; set; } = 150;

    /// <summary>The wall-clock limit the program enforces, in minutes.</summary>
    public int TimeoutMinutes { get; set; } = 40;

    /// <summary>False leaves the lane out of the run.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The model the lane may move to after five clean runs, empty when it stays where it is.</summary>
    public string TargetModel { get; set; } = string.Empty;
}

/// <summary>The program's settings.</summary>
public sealed class ServerConfig
{
    /// <summary>The share's mount on this box.</summary>
    public string ShareRoot { get; set; } = "/home/vincent/J";

    /// <summary>The Claude CLI.</summary>
    public string ClaudePath { get; set; } = "/home/vincent/.local/bin/claude";

    /// <summary>The Python the share's helpers run under.</summary>
    public string Python { get; set; } = "/usr/bin/python3";

    /// <summary>True makes every run a dry run, the switch the service unit's proof uses.</summary>
    public bool DryRun { get; set; }

    /// <summary>
    /// The most applications one morning: a bound for the run's length, never a target. Every READY row that clears the
    /// gates goes on the list up to it, and the apply lane's turns and clock grow with the list (LaneBudget), so the room
    /// is the clock's. Twelve, so the apply lane's clock tops out at ninety minutes (six to start and seven a row) and
    /// the morning's last lane cannot run on past its card; outreach-limits.md puts no ceiling on applications.
    /// </summary>
    public int MostApplications { get; set; } = 12;

    /// <summary>
    /// Of the morning's apply room, the places kept for RULE 76 check 2's third group (every US hybrid or onsite role
    /// outside St. Louis) when it has rows that passed every gate, so a long remote list never takes them to zero
    /// (ApplyOrder; STRATEGY choice 1). 0 turns the floor off.
    /// </summary>
    public int HybridOnsiteSlots { get; set; } = 2;

    /// <summary>Rows per lane a dry run works.</summary>
    public int DryRows { get; set; } = 2;

    /// <summary>The site the usage goes to.</summary>
    public string Site { get; set; } = "https://theyard.stevenstout.biz";

    /// <summary>The file holding the admin key, mode 600, never in git.</summary>
    public string SecretsFile { get; set; } = "/home/vincent/.config/jobhunt-server/secrets.json";

    /// <summary>Settings per lane, by the lane's word.</summary>
    public Dictionary<string, LaneConfig> Lanes { get; set; } = [];

    /// <summary>A lane's settings.</summary>
    /// <param name="lane">The lane.</param>
    public LaneConfig For(Lane lane) => Lanes.TryGetValue(RunSlot.Word(lane), out var config) ? config : new LaneConfig();
}
