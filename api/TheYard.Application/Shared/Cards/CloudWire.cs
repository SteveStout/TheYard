// The one shape every card under Cloud infrastructure answers with (ADR: The App Service plan, read every minute): two dials, two sparklines, a chart, four question rows and a readout. Each resource
// fills the same frame with its own numbers, so the page draws one layout seven times instead of
// holding seven copies of it.
using System.ComponentModel;
using TheYard.Domain.Shared.Cards;

namespace TheYard.Application.Shared.Cards;

// #region cloud-wire
/// <summary>One resource's card for one window, every figure read from the kept minutes.</summary>
/// <param name="Window">The window asked for: 24h, 7d or 30d.</param>
/// <param name="Windows">Every window the card offers.</param>
/// <param name="Available">False when nothing can be drawn; <paramref name="Note"/> says why.</param>
/// <param name="Note">One sentence about the keep or what is missing; null when there is nothing to say.</param>
/// <param name="AsOfMs">When the report was built, in milliseconds since the epoch, UTC.</param>
/// <param name="ReadAgeSeconds">How old the newest kept minute is, in seconds; null before the first.</param>
/// <param name="Title">The card's title.</param>
/// <param name="Spec">The resource's size in a few words, as the header's right side prints it.</param>
/// <param name="Resource">The resource the card is about, with its portal link.</param>
/// <param name="Dials">The two dials, left then right.</param>
/// <param name="Sparks">The two sixty-minute sparklines between the dials.</param>
/// <param name="Chart">The window's chart.</param>
/// <param name="Rows">The four question rows.</param>
/// <param name="Readout">The readout beside the card.</param>
public sealed record CloudReport(
    string Window,
    IReadOnlyList<string> Windows,
    bool Available,
    string? Note,
    long AsOfMs,
    long? ReadAgeSeconds,
    string Title,
    string? Spec,
    CloudLink? Resource,
    IReadOnlyList<CloudDial> Dials,
    IReadOnlyList<CloudSpark> Sparks,
    CloudChart Chart,
    IReadOnlyList<CloudRow> Rows,
    CloudReadout Readout)
{
    /// <summary>The card's one tone (Domain's CardTones): fine, amber, red or unread. The rail's dot and the header's chip.</summary>
    [Description("fine, amber, red or unread")]
    public string Tone { get; init; } = "unread";

    /// <summary>Where the spec line was read: "ARM sku · this process".</summary>
    public string? SpecSource { get; init; }

    /// <summary>The first dial's figure, which the rail prints beside the card's name.</summary>
    public string? Headline { get; init; }

    /// <summary>The thresholds as chips, one a level, in place of the sentence under the dials.</summary>
    public IReadOnlyList<CloudChip> Thresholds { get; init; } = [];

    /// <summary>How often the tab reads the card, in seconds; the retry line counts down from it.</summary>
    public int RefreshSeconds { get; init; } = CardFrame.RefreshSeconds;

    /// <summary>How often the card's source is read, in seconds: 60 for a card read every minute, 3,600 for an hourly one; the cadence the tone rule judges the read age with.</summary>
    public int CadenceSeconds { get; init; } = CardFrame.MinuteCadence;

    /// <summary>How old the newest reading may be before the card reads unread: three of its reads (CardTones.ReadsBeforeUnread).</summary>
    public int UnreadAfterSeconds { get; init; } = CardTones.ReadsBeforeUnread * CardFrame.MinuteCadence;

    /// <summary>What the resource is, in a paragraph read from its own code, with where it was read; null on every card but the nightly Function's.</summary>
    public CloudDescription? Description { get; init; }

    /// <summary>The resource's processes, one section each; empty on every card but the nightly Function's.</summary>
    public IReadOnlyList<CloudProcess> Processes { get; init; } = [];

    /// <summary>What each colour on the card means, the same four entries on every card (CardLegend), printed under the title.</summary>
    public IReadOnlyList<CloudLegendEntry> Legend { get; init; } = CardLegend.Entries;

    /// <summary>Dials drawn in a row of their own above the two, each with its key; empty on every card but the box's, whose disks come first.</summary>
    public IReadOnlyList<CloudDial> LeadDials { get; init; } = [];

    /// <summary>Dials in degrees drawn in a row of their own under the two, each with its key; empty on every card but the box's, whose temperatures follow its processor and memory.</summary>
    public IReadOnlyList<CloudDial> TempDials { get; init; } = [];

    /// <summary>A day's tile among the card's live panels, read from the kept minutes; null on every card but the box's.</summary>
    public CloudDayTile? DayTile { get; init; }

    /// <summary>The figures the rail prints for a card that declares more than one, joined by a dot; empty, and the rail prints the first dial's, on every other card.</summary>
    public IReadOnlyList<string> RailFigures { get; init; } = [];

    /// <summary>What the rail's line says when pointed at, naming each figure; null on a card with one figure.</summary>
    public string? RailTitle { get; init; }
}

/// <summary>A stable name on one cell of a row's table, for the page's checks.</summary>
/// <param name="Row">The table row, from 0.</param>
/// <param name="Column">The column, from 0.</param>
/// <param name="Hook">The name.</param>
public sealed record CloudCellHook(int Row, int Column, string Hook);

/// <summary>One threshold as a chip: "CPU amber 60 %".</summary>
/// <param name="Label">What the chip says.</param>
/// <param name="Tone">amber, red or held.</param>
public sealed record CloudChip(string Label, [property: Description("amber, red or held")] string Tone);

/// <summary>A piece of text that may link to a resource's portal blade.</summary>
/// <param name="Text">What is printed.</param>
/// <param name="Href">Where it opens, built from the id and tenant Azure returned; null for plain text.</param>
public sealed record CloudLink(string Text, string? Href);

/// <summary>One dial: the reading now, in percent of its limit, with the thirty-day 95th and peak marked.</summary>
/// <param name="Name">What the dial is, under it: "CPU, right now".</param>
/// <param name="Percent">The reading as a share of its limit, 0 to 100; null when not read.</param>
/// <param name="Big">The big figure in the middle: "23 %".</param>
/// <param name="Absolute">The line under it: "0.23 of 1 vCPU".</param>
/// <param name="Amber">Where the amber mark sits, in percent; null on a dial read against no limit, which draws no marks.</param>
/// <param name="Red">Where the red mark sits, in percent; null on a dial read against no limit.</param>
/// <param name="P95">The thirty-day 95th, in percent; null when not enough is kept.</param>
/// <param name="Peak">The thirty-day peak, in percent; null when not enough is kept.</param>
/// <param name="Tone">good, info, warning or alarm.</param>
/// <param name="Evidence">The dial's one sentence under the ring, where it wraps: what it reads against, or why it is not read;
/// lit, its own sentence followed by its action and where its line comes from. Null on a dial with nothing to add. Never folded
/// into <paramref name="Absolute"/>, which is one line in the ring of at most 22 characters.</param>
public sealed record CloudDial(string Name, double? Percent, string Big, string Absolute, double? Amber, double? Red, double? P95, double? Peak, [property: Description("good, info, warning or alarm")] string Tone, string? Evidence = null)
{
    /// <summary>A lead dial's key, which its page hooks are named for ("root", "media"); null on a card's two dials.</summary>
    public string? Key { get; init; }

    /// <summary>A low line drawn as one amber tick, "low 93 %", in percent; null on a dial without one.</summary>
    public double? Low { get; init; }

    /// <summary>Where a lead dial is read; null on a card's two dials, whose source is the card's.</summary>
    public string? Source { get; init; }

    /// <summary>The unit the reading, its lines and its peak are in when they are not percent: "°C" on a temperature dial; null means percent.</summary>
    public string? Unit { get; init; }

    /// <summary>The amber line in the dial's own words, printed in place of "amber N %" ("cap 10", "amber 1 GB", "amber &lt;50 %"); the tick stays at <see cref="Amber"/>. Null means today's words.</summary>
    public string? AmberText { get; init; }

    /// <summary>The red line in the dial's own words, printed in place of "red N %" ("red 1.8 GB", "red 4x", "red &lt;20 %"); the tick stays at <see cref="Red"/>. Null means today's words.</summary>
    public string? RedText { get; init; }
}

/// <summary>One sixty-minute sparkline.</summary>
/// <param name="Name">Its label: "CPU, 60 min".</param>
/// <param name="Values">The minutes' readings in percent, oldest first, or in counts on a <see cref="Count"/> spark; null where nothing was read.</param>
public sealed record CloudSpark(string Name, IReadOnlyList<double?> Values)
{
    /// <summary>True when the values are counts, not percents: the page prints the newest as a whole number and scales the line to the highest value.</summary>
    public bool Count { get; init; }
}

/// <summary>The window's chart: two series in percent, the marks on it, and the line it is read against.</summary>
/// <param name="Title">"CPU and memory, 30 days".</param>
/// <param name="Series">The two series, each a name and its points.</param>
/// <param name="Marks">Deploys and events, each a moment and a kind.</param>
/// <param name="RedLine">Where the dashed red line sits, in percent.</param>
/// <param name="Legend">The legend in words, under the chart.</param>
/// <param name="StartMs">Where the chart starts, in milliseconds since the epoch, UTC.</param>
public sealed record CloudChart(string Title, IReadOnlyList<CloudSeries> Series, IReadOnlyList<CloudMark> Marks, double RedLine, string Legend, long StartMs)
{
    /// <summary>
    /// Spans shaded behind the series: each deploy, from its first configuration write to the
    /// new container answering, so a spike inside one reads as the roll it was. Empty, never null.
    /// </summary>
    public IReadOnlyList<CloudBand> Bands { get; init; } = [];
}

/// <summary>A span on the chart, shaded behind the series.</summary>
/// <param name="StartMs">Where it starts, in milliseconds since the epoch, UTC.</param>
/// <param name="EndMs">Where it ends.</param>
/// <param name="Title">What it was: the word Deploy, the version, and "a new container beside the old, then the swap".</param>
public sealed record CloudBand(long StartMs, long EndMs, string Title);

/// <summary>One series of the chart.</summary>
/// <param name="Name">What it is.</param>
/// <param name="Points">Its points, oldest first; a null value breaks the line.</param>
public sealed record CloudSeries(string Name, IReadOnlyList<CloudPoint> Points)
{
    /// <summary>The series' own amber line in percent, the level its dial or row turns amber at; null when it has none.</summary>
    public double? Amber { get; init; }

    /// <summary>The series' own red line in percent; null when it has none. A chart whose series carry lines draws one panel a series, each against its own.</summary>
    public double? Red { get; init; }

    /// <summary>A stable name for the series' panel, for the page's checks; null on most series.</summary>
    public string? Hook { get; init; }

    /// <summary>False on a history-only series, whose panel draws no rolls and no events: a drive's space is not moved by a deploy.</summary>
    public bool Marks { get; init; } = true;

    /// <summary>The drive a history-only series is ("root" or "media"), so it is drawn in its drive's one colour; null on every other series.</summary>
    public string? Drive { get; init; }

    /// <summary>What its panel says in place of its newest figure while it has no reading: "history starts when agent 6 reports"; null otherwise.</summary>
    public string? Empty { get; init; }

    /// <summary>The unit its points and lines are in when they are not percent: "°C" on a temperature, drawn on 0 to 100 of it; null means percent.</summary>
    public string? Unit { get; init; }

    /// <summary>The series colour it wears whatever its place in the chart ("first", "third", "fourth"), so a temperature wears its part's load colour; null draws it by its place.</summary>
    public string? Shade { get; init; }
}

/// <summary>One point of a series.</summary>
/// <param name="AtMs">The start of the bucket, in milliseconds since the epoch, UTC.</param>
/// <param name="Value">The value in percent; null when not read.</param>
public sealed record CloudPoint(long AtMs, double? Value)
{
    /// <summary>The bucket's highest minute in the same scale as the value, so a spike averaged into an hour still shows; null when not read.</summary>
    public double? Peak { get; init; }
}

/// <summary>A moment marked on the chart.</summary>
/// <param name="AtMs">When, in milliseconds since the epoch, UTC.</param>
/// <param name="Kind">"deploy" for a roll, "event" for a restart or maintenance (a full-height red line), "change" for any other Activity Log entry such as a configuration write, and "count" for a bucket's tally such as throttled requests (each of the last two a tick on the time axis).</param>
/// <param name="Title">What it was, for the hover.</param>
public sealed record CloudMark(long AtMs, string Kind, string Title);

/// <summary>One question row, in the Overview card's style.</summary>
/// <param name="Key">A stable name the page and the tests find it by.</param>
/// <param name="Question">"What does it power?".</param>
/// <param name="Answer">The big answer: "3 apps, running".</param>
/// <param name="Detail">The line under it, in pieces, any of which may link to a portal blade.</param>
/// <param name="Tone">good, info, warning or alarm.</param>
public sealed record CloudRow(string Key, string Question, string Answer, IReadOnlyList<CloudLink> Detail, [property: Description("good, info, warning or alarm")] string Tone)
{
    /// <summary>
    /// A list the row answers with, drawn as a table under it: the apps on the plan, a database's
    /// containers, a registry's images. Empty, never null, when the row has no list.
    /// </summary>
    public CloudTable Table { get; init; } = CloudTable.None;

    /// <summary>Where the row's answer comes from.</summary>
    public string? Source { get; init; }

    /// <summary>A stable name for the row, for the page's checks; null on most rows.</summary>
    public string? Hook { get; init; }
}

/// <summary>A row's list as a table: its column names, and its rows as cells any of which may link to a portal blade.</summary>
/// <param name="Columns">The column names, in order.</param>
/// <param name="Rows">One list of cells a row, as many cells as columns.</param>
public sealed record CloudTable(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<CloudLink>> Rows)
{
    /// <summary>No table: no columns and no rows.</summary>
    public static readonly CloudTable None = new([], []);

    /// <summary>Stable names on single cells, for the page's checks; empty, never null.</summary>
    public IReadOnlyList<CloudCellHook> Hooks { get; init; } = [];

    /// <summary>
    /// A table from a fact a card kept as text: one row a line, cells split by tabs. Facts are kept
    /// as text so every hour document has one shape; this turns the list back into rows.
    /// </summary>
    public static CloudTable FromFact(string? fact, params string[] columns) =>
        string.IsNullOrWhiteSpace(fact)
            ? None
            : new CloudTable(columns, [.. fact.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => (IReadOnlyList<CloudLink>)[.. line.Split('\t').Take(columns.Length).Select(cell => new CloudLink(cell, null))])]);

    /// <summary>Rows as a fact: one line a row, cells joined by tabs, with tabs and newlines in a cell made spaces.</summary>
    public static string ToFact(IEnumerable<IEnumerable<string?>> rows) =>
        string.Join('\n', rows.Select(row => string.Join('\t', row.Select(cell => (cell ?? "").Replace('\t', ' ').Replace('\n', ' ')))));
}

/// <summary>The readout beside the card: an uptime ring, then one line a reading.</summary>
/// <param name="Title">"The plan".</param>
/// <param name="UptimePercent">The share of the window the resource was up, 0 to 100; null when not read.</param>
/// <param name="UptimeLabel">Under the ring: "up, 30 days".</param>
/// <param name="Lines">The readings, in order.</param>
/// <param name="Footnote">Where the readings come from, in one sentence.</param>
public sealed record CloudReadout(string Title, double? UptimePercent, string UptimeLabel, IReadOnlyList<CloudLine> Lines, string Footnote);

/// <summary>One reading of the readout.</summary>
/// <param name="Label">"CPU now".</param>
/// <param name="Value">"23 %".</param>
/// <param name="Tone">good, info, warning or alarm.</param>
public sealed record CloudLine(string Label, string Value, [property: Description("good, info, warning or alarm")] string Tone)
{
    /// <summary>Where the reading comes from, printed under its label: "Azure Monitor", "the bill, Cost Management", "this process".</summary>
    public string? Source { get; init; }

    /// <summary>A name the page finds the line by, so a reworded label never loses it ("instances"); null for a line the page only prints.</summary>
    public string? Key { get; init; }
}
// #endregion cloud-wire
