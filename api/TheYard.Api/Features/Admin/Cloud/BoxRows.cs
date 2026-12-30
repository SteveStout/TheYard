// The box's card's eight rows (ADR: The box reports itself): each core, the memory and swap, the network, the
// disks and the array, the GPUs, the temperatures, the services the job hunt runs on, and whether the box is
// reporting at all. Each row is read from the newest snapshot this process holds and says it is waiting until
// one lands; every word from the box is scrubbed of addresses and ports before it reaches the wire.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-rows
/// <summary>The box's card's rows.</summary>
public static class BoxRows
{
    /// <summary>How long the box may be silent before its reporting row turns red.</summary>
    public static readonly TimeSpan Silent = TimeSpan.FromMinutes(3);

    /// <summary>The services that must run: a stopped one reads red at once.</summary>
    public static readonly IReadOnlyList<string> MustRun = ["claude-remote-control.service", "jdrive.service", "tailscaled.service", "ssh.service", "jobhunt-6am.timer"];

    /// <summary>The service whose last result reads amber when it failed: the job hunt's morning run.</summary>
    public const string MorningRun = "jobhunt-6am.service";

    /// <summary>The eight rows; every one waits in info before the first snapshot.</summary>
    /// <param name="lowADay">True when "/" has stayed under the space keeper's low line for a day of kept minutes (BoxKeeper.LowADay).</param>
    public static IReadOnlyList<CloudRow> All(BoxSnapshot? snapshot, DateTimeOffset? newestKept, DateTimeOffset started, DateTimeOffset now, int keptLastHour, bool lowADay = false)
    {
        var reporting = Reporting(snapshot, newestKept, started, now, keptLastHour);
        if (snapshot is null)
        {
            string[] keys = ["cores", "memory", "network", "disks", "gpus", "temps", "services"];
            string[] questions = ["What is each core doing?", "Is the memory and swap fine?", "Is the network moving?", "Are the disks and file systems healthy?", "What are the GPUs doing?", "How hot is it?", "Are the job-hunt services up?"];
            return [.. keys.Select((key, i) => new CloudRow(key, questions[i], BoxSource.Waiting, [], "info")), reporting];
        }
        return [Cores(snapshot), Memory(snapshot), Network(snapshot), Disks(snapshot, lowADay), Gpus(snapshot, now), Temps(snapshot), Services(snapshot, now), reporting];
    }

    /// <summary>Each core's load, clock and temperature.</summary>
    public static CloudRow Cores(BoxSnapshot snapshot)
    {
        var loads = snapshot.Cores.Select(core => core.Load).DefaultIfEmpty(0).ToList();
        string spread = $"{loads.Min().ToString("0", CultureInfo.InvariantCulture)} to {loads.Max().ToString("0", CultureInfo.InvariantCulture)} %";
        return new CloudRow("cores", "What is each core doing?", $"{snapshot.Cores.Count} cores",
            [new($"all {snapshot.Cores.Count} at {spread}; load never colours the card: the box converts media, and every core at 100 % is its work", null)], "good")
        {
            Table = Table(["Core", "Load", "Clock", "Temp"], snapshot.Cores.Select(core => new[] { $"CPU{core.Index + 1}", BoxWords.Percent(core.Load), $"{(core.Mhz / 1000).ToString("0.00", CultureInfo.InvariantCulture)} GHz", BoxWords.Degrees(core.Temp) })),
        };
    }

    /// <summary>Memory, cache and swap; amber when swap passes its own line or memory passes its amber line.</summary>
    public static CloudRow Memory(BoxSnapshot snapshot)
    {
        double share = snapshot.Memory.TotalB > 0 ? 100.0 * snapshot.Memory.UsedB / snapshot.Memory.TotalB : 0;
        double swapShare = snapshot.Swap.TotalB > 0 ? 100.0 * snapshot.Swap.UsedB / snapshot.Swap.TotalB : 0;
        var (amber, red) = CloudThresholds.BoxMemory;
        string tone = share >= red ? "alarm" : share >= amber || SwapWorthALook(snapshot) ? "warning" : "good";
        return new CloudRow("memory", "Is the memory and swap fine?", $"{BoxWords.Bytes(snapshot.Memory.UsedB)} of {BoxWords.Bytes(snapshot.Memory.TotalB)}",
            [new($"cache {BoxWords.Bytes(snapshot.Memory.CacheB)}, free {BoxWords.Bytes(snapshot.Memory.FreeB)} · swap {BoxWords.Bytes(snapshot.Swap.UsedB)} of {BoxWords.Bytes(snapshot.Swap.TotalB)}{Paging(snapshot)} · amber {amber} %, red {red} %, {SwapLine(snapshot)}", null)], tone)
        {
            Table = Table(["Pool", "Used", "Of", "Share"],
            [
                ["Memory", BoxWords.Bytes(snapshot.Memory.UsedB), BoxWords.Bytes(snapshot.Memory.TotalB), BoxWords.Percent(Math.Round(share, 1))],
                ["Cache", BoxWords.Bytes(snapshot.Memory.CacheB), "", BoxWords.Percent(snapshot.Memory.TotalB > 0 ? Math.Round(100.0 * snapshot.Memory.CacheB / snapshot.Memory.TotalB, 1) : null)],
                ["Swap", BoxWords.Bytes(snapshot.Swap.UsedB), BoxWords.Bytes(snapshot.Swap.TotalB), BoxWords.Percent(Math.Round(swapShare, 1))],
            ]),
        };
    }

    /// <summary>
    /// Whether swap is worth a look. With the paging rate read (agent version 2): pages moving through it, five minutes of the
    /// kernel's memory pressure, or a swap nearly full that the free memory could not take back. Parked pages alone are not
    /// pressure. With no rate read, the older line: the smaller of its share of the swap and a fixed size.
    /// </summary>
    public static bool SwapWorthALook(BoxSnapshot snapshot)
    {
        var (memory, swap) = (snapshot.Memory, snapshot.Swap);
        if (swap.InBps is not { } swapIn || swap.OutBps is not { } swapOut)
        {
            return swap.UsedB > Math.Min(CloudThresholds.BoxSwapBytes, (long)(swap.TotalB * CloudThresholds.BoxSwapShare / 100));
        }
        bool full = swap.TotalB > 0 && 100.0 * swap.UsedB / swap.TotalB >= CloudThresholds.BoxSwapNearlyFull && memory.AvailableB is { } available && available < swap.UsedB;
        return swapIn + swapOut >= CloudThresholds.BoxPagingBps || memory.PressurePercent >= CloudThresholds.BoxMemoryPressure || full;
    }

    /// <summary>The paging and pressure the swap's tone reads, when the agent read them.</summary>
    private static string Paging(BoxSnapshot snapshot) =>
        snapshot.Swap is { InBps: { } swapIn, OutBps: { } swapOut }
            ? $", moving {BoxWords.Rate(swapIn)} in and {BoxWords.Rate(swapOut)} out over five minutes" + (snapshot.Memory.PressurePercent is { } pressure ? $", memory pressure {BoxWords.Percent(pressure)}" : "")
            : "";

    /// <summary>The swap's line, as the tone uses it.</summary>
    private static string SwapLine(BoxSnapshot snapshot) =>
        snapshot.Swap.InBps is null || snapshot.Swap.OutBps is null
            ? $"swap amber past {CloudThresholds.BoxSwapShare} % of it or {BoxWords.Bytes(CloudThresholds.BoxSwapBytes)}, whichever is smaller (the agent reads no paging yet)"
            : $"swap amber when {BoxWords.Rate(CloudThresholds.BoxPagingBps)} moves through it, memory pressure reaches {CloudThresholds.BoxMemoryPressure} %, or it is {CloudThresholds.BoxSwapNearlyFull} % full with less memory available than it holds; parked pages alone are not pressure";

    /// <summary>The one command that brings a stopped unit back, in its own scope.</summary>
    public static string RestartCommand(string unit, string scope) =>
        scope == "user" ? $"systemctl --user restart {unit}" : $"sudo systemctl restart {unit}";

    /// <summary>Each interface's rates and totals, by name only: no address reaches the card.</summary>
    public static CloudRow Network(BoxSnapshot snapshot)
    {
        var real = snapshot.Nets.Where(net => net.Name != "lo").ToList();
        return new CloudRow("network", "Is the network moving?", $"{BoxWords.Rate(real.Sum(net => net.InBps))} in, {BoxWords.Rate(real.Sum(net => net.OutBps))} out",
            [new($"totals since boot {BoxWords.Bytes(real.Sum(net => (double)net.InTotalB))} received, {BoxWords.Bytes(real.Sum(net => (double)net.OutTotalB))} sent", null)], "good")
        {
            Table = Table(["Interface", "In now", "Out now", "Received", "Sent"], real.Select(net => new[] { BoxWords.Scrub(net.Name), BoxWords.Rate(net.InBps), BoxWords.Rate(net.OutBps), BoxWords.Bytes(net.InTotalB), BoxWords.Bytes(net.OutTotalB) })),
        };
    }

    /// <summary>
    /// Each file system and the array, read through the drives' one reading (BoxDrives): "/" on the space keeper's lines (or
    /// the file system lines from an older agent) and red when the array is not whole, the media drive on the file system
    /// lines once agent 6 reports it, and every other file system on 80 and 90 %. The detail names both drives' free space.
    /// </summary>
    /// <param name="snapshot">The newest snapshot.</param>
    /// <param name="lowADay">True when "/" has stayed under the keeper's low line for a day of kept minutes.</param>
    public static CloudRow Disks(BoxSnapshot snapshot, bool lowADay = false)
    {
        var (amber, red) = CloudThresholds.BoxFileSystem;
        double Fill(BoxDisk disk) => disk.SizeB > 0 ? 100.0 * disk.UsedB / disk.SizeB : 0;
        var root = BoxDrives.Root(snapshot, lowADay);
        var media = BoxDrives.Media(snapshot);
        var array = snapshot.Disks.FirstOrDefault(disk => disk.RaidState is not null);
        bool broken = BoxDrives.BrokenArray(array);
        var keeper = snapshot.Disks.Any(disk => disk.Mount == "/") ? snapshot.SpaceKeeper : null;
        // Before agent 6 the media drive is still in df's list and keeps its 80 and 90 % lines there: no tone gets kinder.
        double fullest = snapshot.Disks.Where(disk => disk.Mount != "/" && !(media.Read && disk.Mount == media.Mount)).Select(Fill).DefaultIfEmpty(0).Max();
        string others = fullest >= red ? "alarm" : fullest >= amber ? "warning" : "good";
        string tone = Worst([root.Tone == "info" ? "good" : root.Tone, media.Read ? media.Tone : "good", others]);
        string answer = array is null ? "no array" : broken ? $"the array is not whole: {array.MembersActive} of {array.Members} active" : $"{BoxWords.Scrub(array.RaidState)}, {array.MembersActive} of {array.Members} active";
        string mediaWords = media.Read ? $"the media drive ({media.Mount}, {media.Parts}) has about {media.FreeGb} GB free" : $"the media drive ({BoxDrives.MediaMount}) is not reported yet";
        string keeperWords = BoxKeeper.Words(keeper);
        // Each drive named by its one long label: "/ (RAID 0, 6 disks, 2.7 TiB) has ... GB free".
        string first = keeper is null ? $"{root.Label} has {root.FreeGb} GB free · {mediaWords} · {keeperWords}" : $"{root.Label}{keeperWords[1..keeperWords.IndexOf(" · ", StringComparison.Ordinal)]} · {mediaWords}{keeperWords[keeperWords.IndexOf(" · ", StringComparison.Ordinal)..]}";
        var detail = new List<CloudLink> { new(first, null) };
        detail.Add(new(keeper is null
            ? $"red when the array reports a missing or failed member, or any file system passes {red} %; amber from {amber} %"
            : $"red when the array reports a missing or failed member, SPACE-LOW is written, or the keeper is not running with / under its low line; amber when / has stayed under its low line for a day; any other file system amber from {amber} % and red at {red} %", null));
        if (broken)
        {
            detail.Add(new("Needs Steve: the array is not whole; mdadm --detail /dev/md126 names the member", null));
        }
        if (BoxKeeper.Action(keeper, lowADay) is { } action)
        {
            detail.Add(new(action, null));
        }
        else if (!broken && tone != "good")
        {
            detail.Add(new(media.Read && media.Tone != "good" ? media.Words : "Needs Steve: a file system other than / passed its line; nothing on the box clears it on its own", null));
        }
        var disks = snapshot.Disks.ToList();
        int mediaRow = disks.FindIndex(disk => disk.Mount == BoxDrives.MediaMount);
        string State(BoxDisk disk) =>
            disk.RaidState is not null ? $"{BoxWords.Scrub(disk.RaidState)}, {disk.MembersActive} of {disk.Members} active"
            : disk.Mount == BoxDrives.MediaMount ? media.Read ? $"mounted at {media.Mount}, about {media.FreeGb} GB free" : "not reported yet"
            : "";
        // The media drive's line prints its one reading once agent 6 reports it, so the table and its dial cannot disagree.
        var shown = disks.Select(listed => listed.Mount == media.Mount && media is { SizeB: { } size, UsedB: { } used } ? listed with { SizeB = size, UsedB = used } : listed);
        var table = Table(["Mount", "Type", "Size", "Used", "Share", "State"], shown.Select(disk => new[] { $"{disk.Mount} ({BoxWords.Scrub(disk.Device)})", disk.Fstype, BoxWords.Bytes(disk.SizeB), BoxWords.Bytes(disk.UsedB), BoxWords.Percent(Math.Round(Fill(disk), 1)), State(disk) }));
        return new CloudRow("disks", "Are the disks and file systems healthy?", answer, detail, tone)
        {
            Hook = "disk-row",
            Table = table with { Hooks = mediaRow < 0 ? [] : [new CloudCellHook(mediaRow, 5, "disk-state-media")] },
        };
    }

    /// <summary>Each GPU by its role, judged on this process's clock (BoxGpuRow).</summary>
    public static CloudRow Gpus(BoxSnapshot snapshot, DateTimeOffset now) => BoxGpuRow.Row(snapshot, now);

    /// <summary>
    /// Every sensor against its own marks: amber at its high mark and red at its critical mark (red at its high mark with no
    /// amber when it states no critical one), no mark, no tone; a GPU sensor ("GPU 0") against its card's own lines, amber 75 °C and red
    /// at the maker's limit for the card (BoxTemps.GpuLines), its marks cell naming the limit and the driver's two marks.
    /// </summary>
    public static CloudRow Temps(BoxSnapshot snapshot)
    {
        BoxGpu? CardOf(BoxTemp temp) =>
            temp.Sensor.StartsWith("GPU ", StringComparison.Ordinal) && int.TryParse(temp.Sensor.AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                ? snapshot.Gpus.FirstOrDefault(gpu => gpu.Index == index) : null;
        (double? Amber, double Red)? LinesOf(BoxTemp temp) =>
            CardOf(temp) is { } card ? BoxTemps.GpuLines(card) is { } gpu ? (gpu.Amber, gpu.Red) : null : BoxTemps.SensorLines(temp);
        string ToneOf(BoxTemp temp) =>
            LinesOf(temp) is not { } lines ? "good"
            : temp.Now >= lines.Red ? "alarm" : lines.Amber is { } amber && temp.Now >= amber ? "warning" : "good";
        string Marks(BoxTemp temp) => CardOf(temp) is { } card
            ? string.Join(", ", new[] { BoxGpuRules.Limit(card.Name) is { } limit ? $"limit {BoxWords.Degrees(limit)}" : null, card.SlowdownTemp is { } slow ? $"slows at {BoxWords.Degrees(slow)}" : null, card.ShutdownTemp is { } off ? $"shuts off at {BoxWords.Degrees(off)}" : null }.OfType<string>())
            : string.Join(", ", new[] { temp.High is { } h ? $"high {BoxWords.Degrees(h)}" : null, temp.Critical is { } c ? $"critical {BoxWords.Degrees(c)}" : null }.OfType<string>());
        var package = BoxSource.Package(snapshot);
        return new CloudRow("temps", "How hot is it?", package is null ? "no sensor read" : $"{BoxWords.Degrees(package.Now)} {BoxWords.Scrub(package.Sensor)}",
            [new($"amber at each sensor's own high mark and red at its critical mark; a sensor with no critical mark is red at its high mark with no amber, and one with no mark is never lit; a GPU reads amber at {BoxGpuRules.Temperature.Amber} °C and red at NVIDIA's {BoxGpuRules.Rtx2080Limit} °C limit for the card; a processor's marks come from its sensor, never typed here", null)], Worst(snapshot.Temps.Select(ToneOf)))
        {
            Table = Table(["Sensor", "Now", "Marks"], snapshot.Temps.Select(temp => new[] { BoxWords.Scrub(temp.Sensor), BoxWords.Degrees(temp.Now), Marks(temp) })),
        };
    }

    /// <summary>
    /// The services: red when one that must run is not active, and the readout names each such unit with the one command
    /// that restarts it, so the red says what to do; amber when the morning run's last result failed.
    /// </summary>
    public static CloudRow Services(BoxSnapshot snapshot, DateTimeOffset now)
    {
        bool Active(BoxService service) => service.ActiveState == "active";
        // The morning run is a oneshot its timer fires at 06:00: between runs it is inactive by design, up while its last result was success.
        bool Waiting(BoxService service) => service.Unit == MorningRun && service.ActiveState == "inactive" && service.Note is { } note && note.Contains("last result success", StringComparison.Ordinal);
        var stopped = MustRun.Where(unit => snapshot.Services.FirstOrDefault(service => service.Unit == unit) is not { } found || !Active(found)).ToList();
        bool morningFailed = snapshot.Services.FirstOrDefault(service => service.Unit == MorningRun)?.Note is { } note && note.Contains("last result", StringComparison.Ordinal) && !note.Contains("success", StringComparison.Ordinal);
        string tone = stopped.Count > 0 ? "alarm" : morningFailed ? "warning" : "good";
        int up = snapshot.Services.Count(service => Active(service) || Waiting(service));
        return new CloudRow("services", "Are the job-hunt services up?", $"{up} of {snapshot.Services.Count} up",
            [new(stopped.Count > 0 ? $"not running: {string.Join("; ", stopped.Select(unit => snapshot.Services.FirstOrDefault(service => service.Unit == unit) is { } found ? $"{unit}, restart with {RestartCommand(unit, found.Scope)}" : $"{unit}, not in the box's report"))}" : $"red when {string.Join(", ", MustRun)} is not running; amber when the morning run's last result failed", null)], tone)
        {
            Table = Table(["Service", "State", "Up for", "Note"], snapshot.Services.Select(service => new[]
            {
                $"{service.Unit} ({service.Scope})", Waiting(service) ? "waiting for its timer" : $"{service.ActiveState}, {service.SubState}",
                service.Since is { } since && Active(service) ? BoxWords.Span(now - since) : "", BoxWords.Scrub(service.Note),
            })),
        };
    }

    /// <summary>
    /// Whether the box is reporting: red after three minutes with no snapshot, measured from the later of the newest
    /// snapshot (held or kept) and this process's start, so a roll never reads as the box being down.
    /// </summary>
    public static CloudRow Reporting(BoxSnapshot? snapshot, DateTimeOffset? newestKept, DateTimeOffset started, DateTimeOffset now, int keptLastHour)
    {
        DateTimeOffset? newest = new[] { snapshot?.At, newestKept }.Where(at => at is not null).Max();
        var from = newest is { } at && at > started ? at : started;
        var silence = now - from;
        string count = $"{keptLastHour} snapshots kept in the last hour; the agent adds nothing to the bill, one small write a minute on the free tier";
        if (newest is null)
        {
            return silence > Silent
                ? new CloudRow("reporting", "Is the box reporting?", $"no: no snapshot in the {BoxWords.Span(silence)} since this site started", [new(count, null)], "alarm")
                : new CloudRow("reporting", "Is the box reporting?", BoxSource.Waiting, [new(count, null)], "info");
        }
        return silence > Silent
            ? new CloudRow("reporting", "Is the box reporting?", $"no: silent for {BoxWords.Span(silence)}", [new(count, null)], "alarm")
            : new CloudRow("reporting", "Is the box reporting?", $"yes, the newest snapshot {BoxWords.Span(now - newest.Value)} ago", [new(count, null)], "good");
    }

    /// <summary>The worst of a set of tones; good when there are none.</summary>
    public static string Worst(IEnumerable<string> tones) =>
        tones.OrderByDescending(tone => tone switch { "alarm" => 3, "warning" => 2, "info" => 1, _ => 0 }).FirstOrDefault() ?? "good";

    /// <summary>A table from rows of words.</summary>
    private static CloudTable Table(IReadOnlyList<string> columns, IEnumerable<IEnumerable<string>> rows) =>
        new(columns, [.. rows.Select(row => (IReadOnlyList<CloudLink>)[.. row.Select(cell => new CloudLink(cell, null))])]);
}
// #endregion box-rows
