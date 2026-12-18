using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The pounce's daily cap (plan row 18 of the stability plan): at most dispatch/policy.json's pounce_roles_a_day hand-offs a
/// Central day, 8 when the key is absent or the file does not read, counted from the hand-off files already written that
/// day so a restart does not reset it. Each role past the cap is not handed off and is one line of
/// nightly/pounce/rolled-&lt;day&gt;.tsv; the night's picker and the 06:00 apply pick it up as any other open posting.
/// </summary>
public sealed class PounceCapTests
{
    /// <summary>A tick in the afternoon of Thu 12/17 Central (20:05 UTC is 14:05 CST).</summary>
    private static readonly DateTimeOffset Tick = new(2026, 12, 17, 20, 5, 0, TimeSpan.Zero);

    private static (PounceRole Role, string Title, string Url) Passed(long key, DateTimeOffset at) =>
        (new PounceRole(key, $"Company {key}", at.AddMinutes(-30), true, at.AddMinutes(-20), at, null, "PASS", false), $"Staff Engineer {key}", $"https://x/{key}");

    private static int Handoffs(Scratch scratch) =>
        Directory.GetFiles(Path.Combine(scratch.Root, "nightly", "pounce"), "*.json").Length;

    [Fact]
    public async Task Twenty_five_passed_roles_in_one_central_day_hand_off_8_and_roll_17()
    {
        using var scratch = new Scratch();
        var passed = Enumerable.Range(1, 25).Select(i => Passed(30000 + i, Tick.AddMinutes(i * 15))).ToList();
        int handed = 0, rolled = 0;
        foreach (var role in passed)
        {
            var result = await PounceHandoffs.WriteAsync(scratch.Store, [role], PounceHandoff.Dry, CancellationToken.None);
            handed += result.Items;
            rolled += result.Rolled;
        }

        Assert.Equal((8, 17), (handed, rolled));
        Assert.Equal(8, Handoffs(scratch));
        Assert.Equal(8, Directory.GetFiles(Path.Combine(scratch.Root, "dispatch", "ready"), "10-pounce-*.md").Length);
        string[] lines = scratch.Text("nightly/pounce/rolled-2026-12-17.tsv").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("at\tkey\tcompany\ttitle", lines[0]);
        Assert.Equal(17, lines.Length - 1);
        Assert.Equal("2026-12-17T22:20:00Z\t30009\tCompany 30009\tStaff Engineer 30009", lines[1]);
    }

    [Fact]
    public async Task The_cap_reads_the_policy_and_counts_the_day_s_hand_offs_already_on_the_share()
    {
        using var scratch = new Scratch();
        scratch.Write("dispatch/policy.json", "{\"heal_mode\": \"shadow\", \"pounce_roles_a_day\": 3}");
        // One hand-off of the day before (04:59 UTC is 22:59 CST on 12/16) and two of this day, from before a restart.
        scratch.Write("nightly/pounce/20261217-045900Z-1.json", "{}");
        scratch.Write("nightly/pounce/20261217-150000Z-2.json", "{}");
        scratch.Write("nightly/pounce/20261217-150000Z-2-DONE.md", "done");
        scratch.Write("nightly/pounce/20261217-160000Z-3.json", "{}");

        var result = await PounceHandoffs.WriteAsync(scratch.Store, [Passed(4, Tick), Passed(5, Tick), Passed(6, Tick)], PounceHandoff.Dry, CancellationToken.None);

        Assert.Equal((1, 2), (result.Items, result.Rolled));
        Assert.True(scratch.Has("nightly/pounce/20261217-200500Z-4.json"));
        Assert.False(scratch.Has("nightly/pounce/20261217-200500Z-5.json"));
        Assert.Equal(3, scratch.Text("nightly/pounce/rolled-2026-12-17.tsv").Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task A_policy_file_the_share_will_not_read_caps_at_8_and_the_roles_still_hand_off()
    {
        using var scratch = new Scratch();
        scratch.Write("dispatch/policy.json", "{\"pounce_roles_a_day\": 3}");
        var store = new PolicyDown(scratch.Store);
        var passed = Enumerable.Range(1, 10).Select(i => Passed(40000 + i, Tick)).ToList();

        var result = await PounceHandoffs.WriteAsync(store, passed, PounceHandoff.Dry, CancellationToken.None);

        Assert.Equal((8, 2), (result.Items, result.Rolled));
        Assert.Equal(8, Handoffs(scratch));
    }

    [Fact]
    public async Task A_rolled_file_the_share_refuses_never_stops_the_hand_offs_inside_the_cap()
    {
        using var scratch = new Scratch();
        var store = new PolicyDown(scratch.Store, refuseRolled: true);
        var passed = Enumerable.Range(1, 10).Select(i => Passed(41000 + i, Tick)).ToList();

        var result = await PounceHandoffs.WriteAsync(store, passed, PounceHandoff.Dry, CancellationToken.None);

        Assert.Equal((8, 2), (result.Items, result.Rolled));
        Assert.Equal(8, Handoffs(scratch));
        Assert.False(scratch.Has("nightly/pounce/rolled-2026-12-17.tsv"));
    }

    [Fact]
    public async Task A_cancelled_tick_still_stops_at_the_policy_read()
    {
        using var scratch = new Scratch();
        scratch.Write("dispatch/policy.json", "{\"pounce_roles_a_day\": 3}");
        using var stop = new CancellationTokenSource();
        var store = new PolicyDown(scratch.Store, onRead: stop.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PounceHandoffs.WriteAsync(store, [Passed(42001, Tick)], PounceHandoff.Dry, stop.Token));
        Assert.Equal(0, Handoffs(scratch));
    }

    [Theory]
    [InlineData(null, 8)]
    [InlineData("not json", 8)]
    [InlineData("{\"heal_mode\": \"on\"}", 8)]
    [InlineData("{\"pounce_roles_a_day\": \"eight\"}", 8)]
    [InlineData("{\"pounce_roles_a_day\": -1}", 8)]
    [InlineData("{\"pounce_roles_a_day\": 12}", 12)]
    [InlineData("{\"pounce_roles_a_day\": 0}", 0)]
    public void The_policy_key_reads_as_its_number_and_anything_else_as_8(string? policy, int cap) =>
        Assert.Equal(cap, PounceCap.Read(policy));

    [Fact]
    public void Only_a_hand_off_file_of_the_central_day_counts()
    {
        string[] names = ["20261217-045900Z-1.json", "20261217-060000Z-2.json", "20261217-060000Z-2-DONE.md", "20261218-055959Z-3.json", "20261218-060000Z-4.json", "rolled-2026-12-17.tsv", "requeue"];
        Assert.Equal(2, PounceCap.HandedOn(names, new DateOnly(2026, 12, 17)));
    }
    private sealed class PolicyDown(IMergeStore inner, bool refuseRolled = false, Action? onRead = null) : IMergeStore
    {
        public Task EnsureFolderAsync(string folder, CancellationToken ct) => inner.EnsureFolderAsync(folder, ct);

        public Task WriteAsync(string path, byte[] bytes, CancellationToken ct) => inner.WriteAsync(path, bytes, ct);

        public Task ReplaceAsync(string tempPath, string path, CancellationToken ct) => inner.ReplaceAsync(tempPath, path, ct);

        public Task MoveAsync(string path, string destination, CancellationToken ct) => inner.MoveAsync(path, destination, ct);

        public Task AppendAsync(string path, byte[] bytes, CancellationToken ct) =>
            refuseRolled && path.Contains("/rolled-", StringComparison.Ordinal) ? throw new IOException("the share did not answer") : inner.AppendAsync(path, bytes, ct);

        public Task<bool> ExistsAsync(string path, CancellationToken ct) => inner.ExistsAsync(path, ct);

        public Task<byte[]> ReadAsync(string path, CancellationToken ct)
        {
            if (path != PounceCap.PolicyPath)
            {
                return inner.ReadAsync(path, ct);
            }
            onRead?.Invoke();
            throw onRead is null ? new IOException("the share did not answer") : new OperationCanceledException(ct);
        }

        public Task<MergeEntry?> StatAsync(string path, CancellationToken ct) => inner.StatAsync(path, ct);

        public Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct) => inner.ListFilesAsync(folder, ct);

        public Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct) => inner.ListFoldersAsync(folder, ct);
    }
}
