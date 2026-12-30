using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The box's temperatures on dials and in the chart (ADR: The box reports itself, the addendum "the temperatures on dials
/// and in the chart"): each GPU's temperature kept by its UUID role and dropped when stale; the processor's dial against its
/// sensor's own mark and each GPU's against the guard's 75 and 80, in degrees; the thirty-day high; the colour held fifteen
/// minutes; the words before a reading; a lit dial's action; and the three panels after the loads.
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

    /// <summary>The sample's package sensor at a temperature, its high mark 86.</summary>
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

        Assert.Equal(["CPU temperature", "Hot GPU (bottom)", "Steady GPU (top)"], report.TempDials.Select(dial => dial.Name));
        Assert.Equal(["cpu", "gpu-hot", "gpu-steady"], report.TempDials.Select(dial => dial.Key));
        Assert.Equal((41d, "41 °C", 72d, 82d, "°C"), (cpu.Percent!.Value, cpu.Big, cpu.Amber!.Value, cpu.Red!.Value, cpu.Unit));
        Assert.Equal(("good", BoxTemps.CpuWhy, BoxTemps.CpuSource), (cpu.Tone, cpu.Evidence, cpu.Source));
        Assert.Null(cpu.P95);
        Assert.Equal((99d, (double?)null, (double?)null, "good"), (hotNoMark.Percent!.Value, hotNoMark.Amber, hotNoMark.Red, hotNoMark.Tone));
        Assert.All(report.TempDials, dial => Assert.Equal("°C", dial.Unit));
        Assert.All(report.Dials.Concat(report.LeadDials), dial => Assert.Null(dial.Unit));
    }

    [Fact]
    public void Each_gpu_dial_reads_the_guard_s_lines_seventy_five_and_eighty()
    {
        var report = View(BoxSamples.Snapshot(), Inputs(BoxSamples.Snapshot(), Minutes(15, 41)));
        var (hot, steady) = (report.TempDials[1], report.TempDials[2]);

        Assert.Equal(("34 °C", 75d, 80d), (hot.Big, hot.Amber!.Value, hot.Red!.Value));
        Assert.Equal(("36 °C", 75d, 80d), (steady.Big, steady.Amber!.Value, steady.Red!.Value));
        Assert.All(new[] { hot, steady }, dial => Assert.Equal((BoxTemps.GpuWhy, BoxTemps.GpuSource), (dial.Evidence, dial.Source)));
        // The GPUs' kept minutes carry their own readings at 34 and 36, fifteen of them: under every line.
        Assert.All(new[] { hot, steady }, dial => Assert.Equal("good", dial.Tone));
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

        Assert.NotEqual("warning", Tone([60, .. Minutes(14, 80)]));
        Assert.Equal("warning", Tone(Minutes(15, 80)));
        Assert.Equal("alarm", Tone(Minutes(15, 90)));
        Assert.Equal("info", Tone(Minutes(14, 50)));
        Assert.Equal("good", View(Hot(50), Inputs(Hot(50), Minutes(15, 50))).TempDials[0].Tone);
    }

    [Fact]
    public void A_lit_dial_carries_its_action_and_its_line_and_lifts_the_card()
    {
        var snapshot = Hot(90);
        var report = View(snapshot, Inputs(snapshot, Minutes(15, 90)));
        var cpu = report.TempDials[0];

        Assert.Equal("alarm", cpu.Tone);
        Assert.StartsWith("Needs Steve: the fans or the load (the line: ADR-127; 10 °C under the package sensor's own high mark; held 15 min; read ", cpu.Evidence, StringComparison.Ordinal);
        Assert.Equal("red", report.Tone);
        Assert.Equal(BoxTemps.GpuWhy, report.TempDials[1].Evidence);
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
        Assert.Equal(("not reported yet", 75d, 80d), (hot.Absolute, hot.Amber!.Value, hot.Red!.Value));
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
        Assert.Equal(("36 °C", BoxTemps.GpuWhy), (report.TempDials[2].Big, report.TempDials[2].Evidence));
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
        Assert.Equal(new[] { (76d, 86d), (75d, 80d), (75d, 80d) }, temps.Select(series => (series.Amber!.Value, series.Red!.Value)));
        Assert.Equal(67d, temps[0].Points.Single().Value);
        Assert.All(report.Chart.Series.Except(temps), series => Assert.Equal(((string?)null, (string?)null), (series.Unit, series.Shade)));
        var legend = report.Chart.Legend.Split(" · ");
        Assert.Equal("temperatures in °C on a 0 to 100 scale; max is the processor's own sensor mark and the GPU guard's trip", legend[^3]);
        Assert.Equal("amber 70 %", legend[^2]);
    }
}
