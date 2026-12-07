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
/// <para>The collection ran alone, after every other class, from the .NET 11 move until The Shed's own fix: on .NET 11
/// the upload-limit case of ShedMountTests met "The Shed's application has not started" in two gates of three. The
/// cause was measured later and was not another class: the factory's own hook on host building, scoped to its entry
/// point, sometimes heard The Shed's builder too and gave it the test server. The Shed is now built out of its caller's
/// scope and refuses any server but its own (ShedApplicationTests), so the collection runs beside the others again.</para>
/// </summary>
[CollectionDefinition(Name)]
public sealed class ShedHosts
{
    /// <summary>The collection's name.</summary>
    public const string Name = "The hosts that mount The Shed";
}
// #endregion shed-hosts
