// The box's card (ADR: The box reports itself): WickedAwsome, the Linux box that supports the job hunt, in the
// one frame every resource gets. The two drives first, each named with its size (BoxDisks), then the processor and the memory on the dials,
// the processor's and each GPU's temperature on dials of their own (BoxTemps), an hour of the processor, the memory and each GPU
// by its role on the sparks, the processor, the memory, each GPU's load, the three temperatures and the two drives over the
// window, the eight rows, and the readout. Every figure is the box's own snapshot; before the first lands, every row and line says it waits.
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Api.Features.Admin.Cloud;

// #region box-card
/// <summary>The box's card.</summary>
public static class BoxCard
{
    /// <summary>The one portal page the box has: the Tailscale admin console, the owner's own sign-in.</summary>
    public const string Console = "https://login.tailscale.com/admin/machines";

    /// <summary>The card's title, and the rail row's name.</summary>
    public const string Title = "WickedAwsome";

    /// <summary>A dial's sentence before the box's first snapshot.</summary>
    private const string Unread = "Not read: " + BoxSource.Waiting + ".";

    /// <summary>The levels the processor's dial is held against: none it can reach, so its tone is never amber or red.</summary>
    private static readonly (double Amber, double Red) Unlit = (double.PositiveInfinity, double.PositiveInfinity);

    private static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["cores"] = "/proc/stat and /proc/cpuinfo, 1 s apart, in the box's snapshot",
        ["memory"] = "/proc/meminfo, in the box's snapshot",
        ["network"] = "/proc/net/dev, 1 s apart, in the box's snapshot",
        ["disks"] = "/proc/mdstat and df, and mdadm --detail when it answers without sudo, in the box's snapshot",
        ["gpus"] = "nvidia-smi --query-gpu, in the box's snapshot",
        ["temps"] = "/sys/class/hwmon, /sys/class/thermal and nvidia-smi, in the box's snapshot",
        ["services"] = "systemctl --user show and systemctl show, in the box's snapshot",
        ["reporting"] = "this process: the newest snapshot held or kept, against this process's start",
        ["Box"] = "the box's snapshot",
        ["Uptime"] = "/proc/uptime, in the box's snapshot",
        ["Load"] = "/proc/loadavg, in the box's snapshot",
        ["Live sample"] = CardFrame.ThisProcess,
        ["Snapshot"] = "the plan container, box-minute, thirty-one days",
        ["Silent for"] = CardFrame.ThisProcess,
        ["Agent"] = "the box's snapshot",
        ["Cost"] = "ADR: The box reports itself",
    };

    /// <summary>Draws the card.</summary>
    /// <param name="inputs">The kept minutes and hours.</param>
    /// <param name="box">What this process holds of the box.</param>
    public static CloudReport View(ResourceCardInputs inputs, BoxSource box)
    {
        var snapshot = box.Newest;
        DateTimeOffset? newestKept = inputs.LastHour.Count == 0 ? null : inputs.LastHour[^1].At;
        bool lowADay = BoxKeeper.LowADay(inputs.Month, inputs.Now, snapshot?.SpaceKeeper);
        var rows = BoxRows.All(snapshot, newestKept, box.Started, inputs.Now, inputs.LastHour.Count, lowADay);
        // Each drive read once; its dial, its tile line, its row and the rail all print this reading.
        IReadOnlyList<BoxDriveReading> drives = snapshot is null ? BoxDrives.Waiting(BoxSource.Waiting) : [BoxDrives.Root(snapshot, lowADay), BoxDrives.Media(snapshot)];
        // Each temperature read once; its dial and its panel print this reading.
        var temps = BoxTemps.Read(snapshot, inputs.Now);
        var memory = ResourceView.Dial(inputs, "memory", "Memory", 100, CloudThresholds.BoxMemory, value => snapshot is null ? "not read yet" : $"{BoxWords.Bytes(snapshot.Memory.UsedB)} of {BoxWords.Bytes(snapshot.Memory.TotalB)}", percentReading: true);
        var dials = new[]
        {
            // The processor's load has no line (CloudThresholds.BoxCpu): the dial prints it, draws no mark and is never lit.
            // Before the first snapshot the ring says "not read yet" and why goes under it, as the temperature dials do.
            ResourceView.Dial(inputs, "cpu", "Processor, all cores", 100, Unlit, value => snapshot is null ? "not read yet" : $"load {snapshot.Loadavg.FirstOrDefault():0.00}", percentReading: true) with { Amber = CloudThresholds.BoxCpu.Amber, Red = CloudThresholds.BoxCpu.Red, Evidence = snapshot is null ? Unread : null },
            snapshot is null ? memory with { Evidence = Unread } : memory,
        };
        var chart = ResourceView.Chart(inputs, "Processor, memory, the GPUs, the temperatures and the disks", ("cpu", "cpu", 100, true), ("memory", "memory", 100, true), CloudThresholds.BoxMemory.Red,
            $"each GPU's load by its role, from the minutes the box kept · each point the bucket's mean, its peak beside it · temperatures in °C on a 0 to 100 scale; amber at the processor's own high mark and max at its critical mark, NVIDIA's limit for each card · processor load has no line: the box converts media and 100 % is its work, so these are the memory's · amber {CloudThresholds.BoxMemory.Amber} % · red {CloudThresholds.BoxMemory.Red} %",
            firstLines: CloudThresholds.BoxCpu, secondLines: CloudThresholds.BoxMemory);
        var report = new CloudReport(
            inputs.Window, PlanView.Windows, inputs.Availability.Available && (inputs.LastHour.Count > 0 || inputs.Hours.Count > 0 || snapshot is not null),
            snapshot is null ? BoxSource.Waiting : null,
            inputs.Now.ToUnixTimeMilliseconds(), ResourceView.Age(inputs),
            Title,
            snapshot is null ? BoxSource.Waiting : Spec(snapshot),
            new CloudLink(Title, Console),
            dials,
            [ResourceView.Spark(inputs, "cpu", "cpu, 60 min", 100, true), ResourceView.Spark(inputs, "memory", "memory, 60 min", 100, true),
                ResourceView.Spark(inputs, "gpu_hot", "GPU hot, 60 min", 100, true), ResourceView.Spark(inputs, "gpu_steady", "GPU steady, 60 min", 100, true)],
            chart with { Series = [.. chart.Series, ResourceView.Series(inputs, "gpu_hot", "GPU hot (bottom) load"), ResourceView.Series(inputs, "gpu_steady", "GPU steady (top) load"), .. temps.Select(temp => BoxTemps.History(inputs, temp)), .. drives.Select(drive => BoxDisks.History(inputs, drive))] },
            rows,
            Readout(inputs, box, snapshot))
        {
            LeadDials = [.. drives.Select(drive => BoxDisks.Dial(inputs, drive))],
            TempDials = [.. temps.Select(temp => BoxTemps.Dial(inputs, temp))],
            DayTile = BoxDisks.Tile(inputs, drives),
            // The rail prints the processor's figure, as every card that declares none of its own does; its title names both drives.
            RailTitle = snapshot is null ? null : BoxDisks.RailTitle(dials[0].Big, drives),
        };
        return CardFrame.Sourced(report, Sources);
    }

    /// <summary>The spec line: the distribution, the processor, the memory, the GPUs and the uptime.</summary>
    public static string Spec(BoxSnapshot snapshot)
    {
        string gpus = snapshot.Gpus.Count == 0 ? "no GPU" : $"{snapshot.Gpus.Count} x {snapshot.Gpus[0].Name.Replace("NVIDIA GeForce ", "", StringComparison.Ordinal)} {BoxWords.Bytes(snapshot.Gpus[0].MemTotalB)}";
        return $"{snapshot.Distro} · {snapshot.Cores.Count} cores · {BoxWords.Bytes(snapshot.Memory.TotalB)} · {gpus} · up {BoxWords.Span(TimeSpan.FromSeconds(snapshot.UptimeS))}";
    }

    /// <summary>The readout: the box, its uptime, its load, the live sample, the snapshot, the silence, the agent and the cost.</summary>
    private static CloudReadout Readout(ResourceCardInputs inputs, BoxSource box, BoxSnapshot? snapshot)
    {
        string Ago(DateTimeOffset? at) => at is { } when ? $"{BoxWords.Span(inputs.Now - when)} ago" : "none yet";
        DateTimeOffset? newest = new[] { snapshot?.At, inputs.LastHour.Count == 0 ? null : inputs.LastHour[^1].At }.Where(at => at is not null).Max();
        var since = newest is { } at && at > box.Started ? at : box.Started;
        long? silentLive = box.LiveAt is { } live ? (long)(inputs.Now - live).TotalSeconds : null;
        var lines = new List<CloudLine>
        {
            new("Box", snapshot is null ? BoxSource.Waiting : $"{snapshot.Distro}, kernel {snapshot.Kernel}", snapshot is null ? "info" : "good"),
            new("Uptime", snapshot is null ? BoxSource.Waiting : $"{BoxWords.Span(TimeSpan.FromSeconds(snapshot.UptimeS))}, booted {snapshot.BootedAt:ddd d MMM HH:mm} UTC", "info"),
            new("Load", snapshot is null ? BoxSource.Waiting : $"{string.Join(" · ", snapshot.Loadavg.Select(load => load.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))} (1, 5, 15 min)", "info"),
            new("Live sample", silentLive is { } seconds ? $"{seconds} s ago, every {ReadBoxLiveHandler.CadenceSeconds} s" : "no live sample yet", silentLive is null or > 10 ? "info" : "good"),
            new("Snapshot", newest is null ? BoxSource.Waiting : $"{Ago(newest)}, every 60 s", "info"),
            new("Silent for", $"{BoxWords.Span(inputs.Now - since)} · blue past 10 s on the live panels, red past {BoxRows.Silent.TotalMinutes:0} min", "info"),
            new("Agent", snapshot is null ? BoxSource.Waiting : $"theyard-box-agent.service, a user unit, {snapshot.AgentVersion}, {snapshot.AgentCpuPercent:0.0} % of a core", "info"),
            new("Cost", "nothing added: one small write a minute on the free tier, and the live samples held in memory", "info"),
        };
        return new CloudReadout(Title, ResourceView.Uptime(inputs), $"snapshots landed, {CloudTones.WindowWords(inputs.Window)}", lines,
            "Every figure is read from the box's own snapshot, posted with the operator's key. No address and no port reaches this card.");
    }
}
// #endregion box-card
