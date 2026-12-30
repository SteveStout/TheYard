using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The box's temperatures on dials and in the chart (ADR: The box reports itself, the addendum "the temperatures on dials
/// and in the chart"): each GPU's temperature kept by its UUID role and dropped when stale; the processor's dial against its
/// sensor's own marks, amber at its high mark and red at its critical mark (red at its high mark with no amber when it
/// states no critical one), and each GPU's against 75 and the maker's limit, 88 on an RTX 2080, in degrees; the thirty-day high; the colour held fifteen minutes; the words before a reading; a lit dial's
/// action; and the three panels after the loads.
/// </summary>
public sealed class BoxTempsTests
{
    private static readonly DateTimeOffset Nine = BoxSamples.Nine;

    /// <summary>The kept minutes: each the snapshot's readings, the processor's temperature set to the minute's own; the month one bucket whose peak is given.</summary>
    private static ResourceCardInputs Inputs(BoxSnapshot? snapshot, IReadOnlyList<double?> cpuMinutes, double? monthPeak = null)
    {
        var values = snapshot is null ? new Dictionary<string, double?>(StringComparer.Ordinal) : new Dictionary<string, double?>(BoxSource.Values(snapshot), StringComparer.Ordinal);
        Dictionary<string, double?> With(double? cpu) => new(values, StringComparer.Ordinal) { [BoxTemps.CpuReading] = cpu };
        var lastHour = cpuMinutes.Select((value, i) => new ResourceMinute(Nine.AddMinutes(i - cpuMinutes.Count), With(value), "test")).ToList();
        List<ResourceBucket> month = monthPeak is { } peak ? [new ResourceBucket(Nine.AddDays(-3), 5, With(peak - 4), With(peak), With(null), "test")] : [];
        return new ResourceCardInputs("24h", TimeSpan.FromDays(1), Nine, new PlanHistoryAvailability(true, "kept in the test"), lastHour, month, month, [], null);
    }

    private static CloudReport View(BoxSnapshot? snapshot, ResourceCardInputs inputs)
    {
        var snapshots = new MemoryBoxSnapshots();
        if (snapshot is not null)
        {
            snapshots.Accept(snapshot);
        }
        var box = new BoxSource(snapshots, new MemoryBoxLive(), new TheYard.Api.Shared.Instance.HostStart(new BoxSamples.Clock(Nine.AddHours(-2))), new BoxSamples.Clock(Nine));
        return CardEvidence.Attach(CardFrame.Complete(BoxCard.View(inputs, box) with { ReadAgeSeconds = 30 }, "the box's own snapshot"), "box");
    }

    private static IReadOnlyList<double?> Minutes(int count, double value) => [.. Enumerable.Repeat<double?>(value, count)];

    /// <summary>The sample's package sensor at a temperature, its high mark 86 and its critical mark 100, as the box's i9-9900K states them.</summary>
    private static BoxSnapshot Hot(double now) => BoxSamples.Snapshot() with { Temps = [new("coretemp Package id 0", now, 86, 100)] };

    [Fact]
    public void Values_hold_each_gpu_s_temperature_by_its_uuid_role_whatever_the_index_order_and_null_when_stale()
    {
        var snapshot = BoxSamples.Snapshot();
        var swapped = snapshot with { Gpus = [snapshot.Gpus[1] with { Index = 0 }, snapshot.Gpus[0] with { Index = 1 }] };
        var stale = snapshot with { Gpus = [.. snapshot.Gpus.Select(gpu => gpu with { ReadAt = snapshot.At.AddMinutes(-3) })] };

        Assert.Equal((34d, 36d), (BoxSource.Values(snapshot)[BoxTemps.HotReading]!.Value, BoxSource.Values(snapshot)[BoxTemps.SteadyReading]!.Value));
        Assert.Equal((34d, 36d), (BoxSource.Values(swapped)[BoxTemps.HotReading]!.Value, BoxSource.Values(swapped)[BoxTemps.SteadyReading]!.Value));
        Assert.Null(BoxSource.Values(stale)[BoxTemps.HotReading]);
        Assert.Null(BoxSource.Values(stale)[BoxTemps.SteadyReading]);
        Assert.Contains(BoxTemps.HotReading, BoxSource.Readings);
        Assert.Contains(BoxTemps.SteadyReading, BoxSource.Readings);
        Assert.All(BoxSource.Readings, reading => Assert.Matches("^[a-z0-9_]+$", reading));
    }

    [Fact]
    public void The_processor_dial_reads_the_snapshot_in_degrees_against_its_sensor_s_own_mark()
    {
        var report = View(BoxSamples.Snapshot(), Inputs(BoxSamples.Snapshot(), Minutes(15, 41)));
        var cpu = report.TempDials[0];
        var unmarked = BoxSamples.Snapshot() with { Temps = [new("coretemp Package id 0", 99, null, null)] };
        var hotNoMark = View(unmarked, Inputs(unmarked, Minutes(15, 99))).TempDials[0];
        var highOnly = BoxSamples.Snapshot() with { Temps = [new("coretemp Package id 0", 41, 86, null)] };
        var onHigh = View(highOnly, Inputs(highOnly, Minutes(15, 41))).TempDials[0];

        Assert.Equal(["CPU temperature", "Hot GPU (bottom)", "Steady GPU (top)"], report.TempDials.Select(dial => dial.Name));
        Assert.Equal(["cpu", "gpu-hot", "gpu-steady"], report.TempDials.Select(dial => dial.Key));
        // The sample's sensor states high 82 and critical 100: amber at the high mark, the critical mark the max.
        Assert.Equal((41d, "41 °C", 82d, 100d, "°C"), (cpu.Percent!.Value, cpu.Big, cpu.Amber!.Value, cpu.Red!.Value, cpu.Unit));
        Assert.Equal(("good", "Amber is the sensor's own high mark; max is its critical mark.", BoxTemps.CpuSource), (cpu.Tone, cpu.Evidence, cpu.Source));
        Assert.Equal("/sys/class/hwmon, the package sensor and its own high and critical marks, in the box's snapshot", cpu.Source);
        // No critical mark: the high mark is the max and there is no amber.
        Assert.Equal(((double?)null, 86d, "Max is the sensor's own high mark; it states no critical mark, so there is no amber."), (onHigh.Amber, onHigh.Red!.Value, onHigh.Evidence));
        Assert.Null(cpu.P95);
        Assert.Equal((99d, (double?)null, (double?)null, "good"), (hotNoMark.Percent!.Value, hotNoMark.Amber, hotNoMark.Red, hotNoMark.Tone));
        Assert.All(report.TempDials, dial => Assert.Equal("°C", dial.Unit));
        Assert.All(report.Dials.Concat(report.LeadDials), dial => Assert.Null(dial.Unit));
    }

    [Fact]
    public void Each_gpu_dial_reads_amber_seventy_five_and_nvidias_eighty_eight()
    {
        var report = View(BoxSamples.Snapshot(), Inputs(BoxSamples.Snapshot(), Minutes(15, 41)));
        var (hot, steady) = (report.TempDials[1], report.TempDials[2]);
        var other = BoxSamples.Snapshot() with { Gpus = [.. BoxSamples.Snapshot().Gpus.Select(gpu => gpu with { Name = "NVIDIA GeForce RTX 4090" })] };
        var unknown = View(other, Inputs(other, Minutes(15, 41))).TempDials[1];

        Assert.Equal(("34 °C", 75d, 88d), (hot.Big, hot.Amber!.Value, hot.Red!.Value));
        Assert.Equal(("36 °C", 75d, 88d), (steady.Big, steady.Amber!.Value, steady.Red!.Value));
        Assert.All(new[] { hot, steady }, dial => Assert.Equal(("Max is NVIDIA's 88 °C limit for the card; the GPU guard steps in at 80 °C.", BoxTemps.GpuSource), (dial.Evidence, dial.Source)));
        // A card with no typed limit runs to its own slowdown mark.
        Assert.Equal((75d, 97d, "Max is the driver's slowdown mark, 97 °C; the GPU guard steps in at 80 °C."), (unknown.Amber!.Value, unknown.Red!.Value, unknown.Evidence));
        // The GPUs' kept minutes carry their own readings at 34 and 36, fifteen of them: under every line.
        Assert.All(new[] { hot, steady }, dial => Assert.Equal("good", dial.Tone));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 2080", 97d, 88d)]
    [InlineData("NVIDIA GeForce RTX 2080 SUPER", 97d, 88d)]
    [InlineData("NVIDIA GeForce RTX 4090", 90d, 90d)]
    [InlineData("NVIDIA GeForce RTX 4090", null, null)]
    public void A_card_s_max_is_its_maker_s_limit_by_name_else_its_slowdown_mark(string name, double? slowdown, double? max)
    {
        var card = BoxSamples.Snapshot().Gpus[0] with { Name = name, SlowdownTemp = slowdown };

        Assert.Equal(max, BoxGpuRules.MaxOf(card));
        Assert.Equal(name.Contains("2080", StringComparison.Ordinal) ? 88d : null, BoxGpuRules.Limit(name));
        Assert.Equal(max is { } m ? (75d, m) : null, BoxTemps.GpuLines(card));
    }

    [Fact]
    public void The_high_is_the_month_s_peak_or_the_reading_now_when_that_is_higher()
    {
        var snapshot = Hot(67);
        var peaked = View(snapshot, Inputs(snapshot, Minutes(15, 67), monthPeak: 91)).TempDials[0];
        var cooler = View(snapshot, Inputs(snapshot, Minutes(15, 67), monthPeak: 60)).TempDials[0];
        var nothing = View(snapshot, Inputs(snapshot, [])).TempDials[0];

        Assert.Equal((91d, "30-day high 91°"), (peaked.Peak!.Value, peaked.Absolute));
        Assert.Equal((67d, "30-day high 67°"), (cooler.Peak!.Value, cooler.Absolute));
        Assert.Equal((67d, "30-day high 67°"), (nothing.Peak!.Value, nothing.Absolute));
    }

    [Fact]
    public void The_colour_is_held_fifteen_minutes_and_gray_before_fifteen_are_kept()
    {
        var snapshot = Hot(80);
        string Tone(IReadOnlyList<double?> minutes) => View(snapshot, Inputs(snapshot, minutes)).TempDials[0].Tone;

        Assert.NotEqual("warning", Tone([60, .. Minutes(14, 92)]));
        Assert.Equal("warning", Tone(Minutes(15, 86)));
        Assert.Equal("warning", Tone(Minutes(15, 92)));
        Assert.Equal("alarm", Tone(Minutes(15, 100)));
        // 76 °C, and 85, are under the 86 °C high mark: the card read amber at 76 on 12/29 against 10 under it, and V1's 90 would have waited past it.
        Assert.Equal("good", View(Hot(76), Inputs(Hot(76), Minutes(15, 76))).TempDials[0].Tone);
        Assert.NotEqual("warning", View(Hot(85), Inputs(Hot(85), Minutes(15, 85))).TempDials[0].Tone);
        Assert.Equal("info", Tone(Minutes(14, 50)));
        Assert.Equal("good", View(Hot(50), Inputs(Hot(50), Minutes(15, 50))).TempDials[0].Tone);
    }

    [Fact]
    public void A_lit_dial_carries_its_action_and_its_line_and_lifts_the_card()
    {
        var snapshot = Hot(100);
        var report = View(snapshot, Inputs(snapshot, Minutes(15, 100)));
        var cpu = report.TempDials[0];

        Assert.Equal("alarm", cpu.Tone);
        Assert.StartsWith("Needs Steve: the fans or the load (the line: ADR-127; amber at the package sensor's own high mark, red at its critical mark; held 15 min; read ", cpu.Evidence, StringComparison.Ordinal);
        Assert.Equal("red", report.Tone);
        Assert.Equal("Max is NVIDIA's 88 °C limit for the card; the GPU guard steps in at 80 °C.", report.TempDials[1].Evidence);
    }

    [Fact]
    public void Before_the_first_snapshot_every_temperature_says_what_it_waits_for()
    {
        var report = View(null, Inputs(null, Minutes(15, 70), monthPeak: 91));
        var (cpu, hot) = (report.TempDials[0], report.TempDials[1]);

        Assert.Equal(3, report.TempDials.Count);
        Assert.All(report.TempDials, dial => Assert.Equal(("not read", "info", (double?)null), (dial.Big, dial.Tone, dial.Percent)));
        Assert.All(report.TempDials, dial => Assert.Equal("Not read: waiting for the box's first snapshot", dial.Evidence));
        Assert.Equal(("30-day high 91°", (double?)null, (double?)null), (cpu.Absolute, cpu.Amber, cpu.Red));
        // No card read, so no limit is known and the dial draws no lines.
        Assert.Equal(("not reported yet", (double?)null, (double?)null), (hot.Absolute, hot.Amber, hot.Red));
        var panels = report.Chart.Series.Where(series => series.Hook?.StartsWith("temp-chart-", StringComparison.Ordinal) == true).ToList();
        Assert.Equal(["history starts with the box's first snapshot", "history starts with the next kept minute", "history starts with the next kept minute"], panels.Select(series => series.Empty));
        Assert.Equal(((double?)null, (double?)null), (panels[0].Amber, panels[0].Red));
    }

    [Fact]
    public void A_stale_card_and_a_snapshot_with_no_sensor_say_why_they_are_not_read()
    {
        var snapshot = BoxSamples.Snapshot();
        var stale = snapshot with { Gpus = [snapshot.Gpus[0], snapshot.Gpus[1] with { ReadAt = Nine.AddMinutes(-3) }], Temps = [] };
        var report = View(stale, Inputs(stale, Minutes(15, 41)));

        Assert.Equal(("not read", "info", "Not read: no sensor read"), (report.TempDials[0].Big, report.TempDials[0].Tone, report.TempDials[0].Evidence));
        Assert.Equal(("not read", "info", "Not read: the card's newest reading is over 2 min old"), (report.TempDials[1].Big, report.TempDials[1].Tone, report.TempDials[1].Evidence));
        Assert.Equal(("36 °C", "Max is NVIDIA's 88 °C limit for the card; the GPU guard steps in at 80 °C."), (report.TempDials[2].Big, report.TempDials[2].Evidence));
        // A stale card still names its limit on its panel and its dial.
        Assert.Equal((75d, 88d), (report.TempDials[1].Amber!.Value, report.TempDials[1].Red!.Value));
    }

    [Fact]
    public void The_three_temperatures_are_panels_after_the_loads_in_degrees_with_no_rolls()
    {
        var snapshot = Hot(67);
        var report = View(snapshot, Inputs(snapshot, Minutes(15, 67), monthPeak: 71));
        var names = report.Chart.Series.Select(series => series.Name).ToList();
        var temps = report.Chart.Series.Where(series => series.Unit is not null).ToList();

        Assert.StartsWith("Processor, memory, the GPUs, the temperatures and the disks, ", report.Chart.Title, StringComparison.Ordinal);
        Assert.Equal(["cpu", "memory", "GPU hot (bottom) load", "GPU steady (top) load", "CPU temperature", "GPU hot (bottom) temperature", "GPU steady (top) temperature"], names.Take(7));
        Assert.Equal(9, names.Count);
        Assert.Equal(["temp-chart-cpu", "temp-chart-gpu-hot", "temp-chart-gpu-steady"], temps.Select(series => series.Hook));
        Assert.Equal(["first", "third", "fourth"], temps.Select(series => series.Shade));
        Assert.All(temps, series => Assert.Equal((false, "°C"), (series.Marks, series.Unit)));
        Assert.Equal(new[] { (86d, 100d), (75d, 88d), (75d, 88d) }, temps.Select(series => (series.Amber!.Value, series.Red!.Value)));
        Assert.Equal(67d, temps[0].Points.Single().Value);
        Assert.All(report.Chart.Series.Except(temps), series => Assert.Equal(((string?)null, (string?)null), (series.Unit, series.Shade)));
        var legend = report.Chart.Legend.Split(" · ");
        Assert.Equal("temperatures in °C on a 0 to 100 scale; amber at the processor's own high mark and max at its critical mark, NVIDIA's limit for each card", legend[^4]);
        Assert.Equal("processor load has no line: the box converts media and 100 % is its work, so these are the memory's", legend[^3]);
        Assert.Equal(("amber 85 %", "red 95 %"), (legend[^2], legend[^1]));
    }
}
