using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
{
    /// <summary>Checks that the run's active scopes permit access to the resource.</summary>
    public void DemandResource(string run, string type, string id) =>
        resourceAccess.DemandResource(run, type, id);

    bool IToolOperationsProjection.ScopeDenies(string run, string block, string key) =>
        resourceGrants.Scope(run, block) is { } scope && !scope.Contains(key);

    bool IToolOperationsProjection.SnapshotPermits(string run, string provider)
    {
        string? revision =
            dispatchData.ReadSnapshotPermits(run, provider);
        return revision != null && Catalog.Access.Find("provider", provider)?.Revision == revision;
    }

    internal static InvalidOperationException Denied() =>
        new("resource_grant_denied") { Data = { ["orux.diagnostic"] = "permission" } };

    /// <summary>Routes a value and intersects the grants from contributing scopes.</summary>
    public void RouteInput(
        string run,
        string source,
        string target,
        string value,
        string[]? grants,
        bool persistValue = true) => _ = commands.Send<RouteInputCommand, int>(
            new RouteInputCommand(run, source, target, value, grants, persistValue)).Require();

    bool IToolOperationsProjection.HasProviderSnapshot(string run) =>
        resourceGrants.HasProviderSnapshot(run);

    bool IToolOperationsProjection.ProviderSnapshotCurrent(string run) =>
        resourceGrants.ProviderSnapshotCurrent(run);
}
