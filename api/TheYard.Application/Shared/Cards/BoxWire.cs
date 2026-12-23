// The parts of a card's answer only the box's card sends (ADR: The box reports itself, the addendum on the disks at the
// front): its day of the disks among the live panels and the drives it names.
namespace TheYard.Application.Shared.Cards;

// #region box-wire
/// <summary>One drive in the day tile: its short name and figure for the title line, its long label for the key.</summary>
/// <param name="Key">"root" or "media", the drive's key, which its colour is read by.</param>
/// <param name="Short">"/" or "media drive".</param>
/// <param name="Label">The drive's long label.</param>
/// <param name="Figure">"42.3 %", or "not reported".</param>
/// <param name="NotDrawn">Why its line is not drawn; null when it is.</param>
public sealed record CloudDayDrive(string Key, string Short, string Label, string Figure, string? NotDrawn);

/// <summary>A day of kept readings drawn among a card's live panels, every line on 0 to 100 %.</summary>
/// <param name="Key">Its key: "disks".</param>
/// <param name="Title">"Disks, live, the last 24 hours".</param>
/// <param name="Figures">The newest figures, the ones the card's dials read: "/ 37.3 % · media drive 8.1 %".</param>
/// <param name="Lines">Each line, oldest first, one value a kept bucket; a line not read is left out.</param>
/// <param name="Span">The span its axis starts at: "24 h".</param>
/// <param name="Legend">The lines in words, and what is not drawn and why.</param>
/// <param name="Source">Where it is read.</param>
public sealed record CloudDayTile(string Key, string Title, string Figures, IReadOnlyList<CloudSpark> Lines, string Span, string Legend, string Source)
{
    /// <summary>Each drive, "/" first, drawn or not: the figures on the title line and the key, one entry a drive; its lines are the drawn ones, in this order.</summary>
    public IReadOnlyList<CloudDayDrive> Drives { get; init; } = [];
}
// #endregion box-wire
