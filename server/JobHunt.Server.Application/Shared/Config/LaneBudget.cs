namespace JobHunt.Server.Application.Shared.Config;

/// <summary>
/// The turns and minutes a lane's run is handed for the worklist it was built. The invites worklist is filled to the
/// day's room, and a live invite costs the model about 24 turns and 2.4 minutes (profile, More, Connect, Add a note,
/// type, Send, read back), so a flat ceiling ends a full morning mid-list: on 11/29, 14 rows met 200 turns and the CLI
/// stopped on row 9, every send UNVERIFIED and the lanes after it held. A live invites run gets the larger of its
/// configured ceiling and what its rows need, with room to spare; nothing here ever lowers a configured number. A dry
/// run keeps its configured ceilings, so the canary's four minutes stand. Every other lane is handed its settings as
/// they are, until its own pace is measured.
/// </summary>
public static class LaneBudget
{
    private const int StartTurns = 20;
    private const int TurnsPerInvite = 30;
    private const int StartMinutes = 6;
    private const int MinutesPerInvite = 3;

    /// <summary>The lane's settings for a run of this many rows.</summary>
    /// <param name="config">The lane's configured settings, never changed.</param>
    /// <param name="lane">The lane.</param>
    /// <param name="rows">The rows on its worklist.</param>
    /// <param name="dry">True for a dry run.</param>
    public static LaneConfig Fit(LaneConfig config, Lane lane, int rows, bool dry)
    {
        if (dry || lane != Lane.Invites)
        {
            return config;
        }
        return new LaneConfig
        {
            Model = config.Model,
            Effort = config.Effort,
            MaxTurns = Math.Max(config.MaxTurns, StartTurns + (TurnsPerInvite * rows)),
            TimeoutMinutes = Math.Max(config.TimeoutMinutes, StartMinutes + (MinutesPerInvite * rows)),
            Enabled = config.Enabled,
            TargetModel = config.TargetModel,
        };
    }
}
