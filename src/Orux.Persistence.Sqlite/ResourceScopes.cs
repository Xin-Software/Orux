using Orux.Core;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    internal string[]? Scope(string run, string block) =>
        writer.Dispatch.ResourceScopes.ReadScope(run, block)
            is string json ? JsonSerializer.Deserialize<string[]>(json) : null;

    internal void SaveScope(string run, string block, IEnumerable<string> keys) =>
        writer.Dispatch.ResourceScopes.InsertSaveScope(
            run,
            block,
            JsonSerializer.Serialize(keys.Distinct().Order(StringComparer.Ordinal)));

    /// <summary>Checks that the run's active scopes permit access to the resource.</summary>
    public void DemandResource(string run, string type, string id)
    {
        lock (writer.Sync)
        {
            string owner = writer.Execution.Runs.GetOwnerById(run) as string
                ?? throw new InvalidOperationException("unknown_run");
            string key = type + "/" + id;
            (string Run, string Block, string Visit)? active = Catalog.CurrentBlock.Value;
            if (!Calls.InvocationPolicyCurrent(run) || !Catalog.Permits(owner, key)
                || ScopeDenies(run, "", key) || ActiveScopeDenies())
                throw Denied();
            if (type == "provider" && !SnapshotPermits(run, id))
                throw Denied();

            bool ActiveScopeDenies() =>
                active?.Run == run && ScopeDenies(run, active.Value.Block, key);
        }
    }

    private bool ScopeDenies(string run, string block, string key) =>
        Scope(run, block) is { } scope && !scope.Contains(key);

    internal bool HasProviderSnapshot(string run) =>
        writer.Dispatch.ProviderSnapshots.HasRun(run) != null;

    internal const string Unfinished =
        "state IN ('queued','running','resuming','suspended','cancelling')";

    internal void SaveProviderSnapshot(string run, string owner)
    {
        writer.Dispatch.ProviderSnapshots.InsertSaveProviderSnapshot(run);
        foreach (Resource resource in Catalog.Discover(owner).Where(r => r.Type == "provider"))
            writer.Dispatch.SnapshotProviders.InsertSaveProviderSnapshot(
                run,
                resource.Id,
                resource.Revision);
    }

    private bool SnapshotPermits(string run, string provider)
    {
        string? revision =
            writer.Dispatch.SnapshotProviders.ReadSnapshotPermits(run, provider) as string;
        return revision != null && Catalog.Access.Find("provider", provider)?.Revision == revision;
    }

    internal bool ProviderSnapshotCurrent(string run) =>
        writer.Dispatch.SnapshotProviders.ProviderSnapshotCurrent(run)
            .Select(reader => (Provider: reader.Provider, Revision: reader.Revision)).ToList().All(
                snapshot => Catalog.Access.Find("provider", snapshot.Provider)?.Revision
                == snapshot.Revision);

    internal void InheritProviderSnapshot(string parent, string child)
    {
        if (!HasProviderSnapshot(parent))
            throw Denied();
        writer.Dispatch.SnapshotProviders.DeleteInheritProviderSnapshot(child);
        writer.Dispatch.SnapshotProviders.InsertInheritProviderSnapshot(child, parent);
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
        bool persistValue = true) => writer.Write(
            () =>
        {
            RouteGrants(run, source, target, grants);
            if (!persistValue)
                return 0;
            return writer.Execution.BlockValues.InsertPutBlockValue(
                       run,
                       "input." + target,
                       Catalog.Secrets.Redact(value));
        });

    internal void RouteGrants(string run, string source, string target, string[]? grants)
    {
        // A join can only keep grants available on every contributing leg.
        string[]? inherited = Scope(run, source);
        string[]? previous = Scope(run, target);
        string[][] scopes = new[] { inherited, grants, previous }.OfType<string[]>().ToArray();
        if (scopes.Length != 0)
            SaveScope(
                run,
                target,
                scopes.Skip(1).Aggregate(scopes[0].AsEnumerable(), (a, b) => a.Intersect(b)));
    }
}
