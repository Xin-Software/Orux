using Orux.Core;
using System.Text.Json;
using static Orux.Application.ToolExecution.ToolOperations;

namespace Orux.Application.Access;

internal sealed class ResourceGrants(
    IDispatchStore dispatchData,
    IGrantStore grantStore,
    Catalog Catalog,
    ToolOperationsReader toolOperationsReader)
{
    internal void SaveScope(string run, string block, IEnumerable<string> keys) =>
        dispatchData.SaveScope(
            run,
            block,
            JsonSerializer.Serialize(keys.Distinct().Order(StringComparer.Ordinal)));

    internal void InheritScope(
        string owner,
        string parent,
        string child,
        string? block,
        CallableWorkflow target)
    {
        grantStore.InheritRunGrant(child, parent);
        IEnumerable<string[]> inherited = new[]
        {
            toolOperationsReader.Scope(parent, ""),
            block == null ? null : toolOperationsReader.Scope(parent, block),
            Catalog.Access.For(owner)?.ToArray(),
        }.OfType<string[]>();
        SaveScope(
            child,
            "",
            inherited.Aggregate(target.Grants.AsEnumerable(), (a, b) => a.Intersect(b)));
    }

    internal void SaveProviderSnapshot(string run, string owner)
    {
        dispatchData.StartProviderSnapshot(run);
        foreach (Resource resource in Catalog.Discover(owner).Where(r => r.Type == "provider"))
            dispatchData.PinSnapshotProvider(
                run,
                resource.Id,
                resource.Revision);
    }

    internal void InheritProviderSnapshot(string parent, string child)
    {
        if (!toolOperationsReader.HasProviderSnapshot(parent))
            throw Denied();
        dispatchData.InheritProviderSnapshot(parent, child);
    }

    internal void RouteGrants(string run, string source, string target, string[]? grants)
    {
        // A join can only keep grants available on every contributing leg.
        string[]? inherited = toolOperationsReader.Scope(run, source);
        string[]? previous = toolOperationsReader.Scope(run, target);
        string[][] scopes = new[] { inherited, grants, previous }.OfType<string[]>().ToArray();
        if (scopes.Length != 0)
            SaveScope(
                run,
                target,
                scopes.Skip(1).Aggregate(scopes[0].AsEnumerable(), (a, b) => a.Intersect(b)));
    }
}
