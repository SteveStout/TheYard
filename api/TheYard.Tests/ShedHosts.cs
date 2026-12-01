namespace TheYard.Tests;

// #region shed-hosts
/// <summary>
/// The test classes that start TheYard's host with The Shed mounted, which run one after another instead of side by
/// side. The Shed is a whole application of its own, built inside the host as it starts, and two such hosts starting
/// at the same moment in one test process crossed once on CI on main: SiteHostsTests' host failed to start on The
/// Shed's Files options check, the check ShedMountTests trips on purpose with Files:MaxUploadBytes 0, while
/// ShedMountTests started that host. Neither failed alone or in the gate. In one collection no two of them start a
/// host together. ShedHostsTests holds every class that mounts The Shed to it.
///
/// <para>The collection also runs alone, after every other class (DisableParallelization). The Shed's own
/// WebApplication is built inside the process while other test classes build theirs through
/// WebApplicationFactory, whose hook on host building listens process-wide; on .NET 11 runs the upload-limit
/// case of ShedMountTests met "The Shed's application has not started" in two gates of three, its server never
/// started, and it never failed alone (ADR: Moving to .NET 11 in four ships, ship 4).</para>
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ShedHosts
{
    /// <summary>The collection's name.</summary>
    public const string Name = "The hosts that mount The Shed";
}
// #endregion shed-hosts
