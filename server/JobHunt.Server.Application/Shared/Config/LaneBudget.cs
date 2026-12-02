namespace JobHunt.Server.Application.Shared.Config;

/// <summary>
/// The turns and minutes a lane's run is handed for the worklist it was built. The invites and messages worklists are
/// filled to the day's room, and a live invite costs the model about 24 turns and 2.4 minutes (profile, More, Connect,
/// Add a note, type, Send, read back), so a flat ceiling ends a full morning mid-list: on 11/29, 14 rows met 200 turns
/// and the CLI stopped on row 9, every send UNVERIFIED and the lanes after it held. A live invites or messages run gets
/// the larger of its configured ceiling and what its rows need, with room to spare; nothing here ever lowers a
/// configured number. No messages run has reached the model since its pace could be read, so messages takes the
/// invites numbers until a messages stream measures its own. The apply lane's list holds every row that clears the gates
/// up to ServerConfig.MostApplications, so its clock is the room: a submitted form cost 59 to 130 turns and 4 to 19
/// minutes (11/19 to 12/1, the FREEZE RULE's ten tries inside that), a skipped one under two minutes, and 11/28 spent 198
/// of its 300 turns on nine rows with two submits, so a live apply run gets 60 turns and 7 minutes a row. A dry run keeps
/// its configured ceilings, so the canary's four minutes stand. Every other lane is handed its settings as they are,
/// until its own pace is measured.
/// </summary>
public static class LaneBudget
{
    private const int StartTurns = 20;
    private const int TurnsPerRow = 30;
    private const int StartMinutes = 6;
    private const int MinutesPerRow = 3;
    private const int TurnsPerApplication = 60;
    private const int MinutesPerApplication = 7;

    /// <summary>The lane's settings for a run of this many rows.</summary>
    /// <param name="config">The lane's configured settings, never changed.</param>
    /// <param name="lane">The lane.</param>
    /// <param name="rows">The rows on its worklist.</param>
    /// <param name="dry">True for a dry run.</param>
    public static LaneConfig Fit(LaneConfig config, Lane lane, int rows, bool dry)
    {
        if (dry || lane is not (Lane.Invites or Lane.Messages or Lane.Apply))
        {
            return config;
        }
        (int turns, int minutes) = lane == Lane.Apply ? (TurnsPerApplication, MinutesPerApplication) : (TurnsPerRow, MinutesPerRow);
        return new LaneConfig
        {
            Model = config.Model,
            Effort = config.Effort,
            MaxTurns = Math.Max(config.MaxTurns, StartTurns + (turns * rows)),
            TimeoutMinutes = Math.Max(config.TimeoutMinutes, StartMinutes + (minutes * rows)),
            Enabled = config.Enabled,
            TargetModel = config.TargetModel,
        };
    }
}
