namespace JobHunt.Server.Application.Features.Run;

/// <summary>The invites lane's part of the runner, for the decision-maker campaign: the seat proof's helper and the held lane's queued lines.</summary>
public sealed partial class LaneRunner
{
    /// <summary>leaders.py confirm, the invites lane's seat proof (InviteAfterword); null writes none.</summary>
    public ISeatProof? Seats { get; init; }

    /// <summary>A held lane's lines: the start's, and for a live invites lane held because the browser is down, the queued lines.</summary>
    /// <param name="start">The lane.</param>
    /// <param name="held">Why it did not run.</param>
    /// <param name="ct">Stops the writes.</param>
    private async Task<IReadOnlyList<string>> HeldLinesAsync(LaneStart start, string held, CancellationToken ct)
    {
        var lines = new List<string>(start.Lines);
        if (start.Lane == Lane.Invites && !start.Dry && InviteAfterword.BrowserDown(held))
        {
            await InviteAfterword.QueueAsync(share, start.Day, [], lines, ct);
        }
        return lines;
    }
}
