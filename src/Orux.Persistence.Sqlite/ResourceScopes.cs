using static Orux.Persistence.Sqlite.SqliteToolOperations;
using Orux.Application;
using Orux.Core;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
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
    public void DemandResource(string run, string type, string id) =>
        _ = writer.Queries.Get<DemandResourceQuery, Unit>(
            new DemandResourceQuery(run, type, id)).Value;

    internal bool ScopeDenies(string run, string block, string key) =>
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

    internal bool SnapshotPermits(string run, string provider)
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
        bool persistValue = true) => _ = writer.Commands.Send<RouteInputCommand, int>(
            new RouteInputCommand(run, source, target, value, grants, persistValue)).Value;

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

internal sealed record DemandResourceQuery(
    string Run,
    string Type,
    string Id)
    : IQuery<Unit>;

internal sealed class DemandResourceHandler(
    SqliteWriteContext writer,
    Catalog Catalog,
    SqliteToolOperations ledger)
    : QueryHandler<DemandResourceQuery, Unit>
{
    /// <inheritdoc />
    protected override Unit Execute(DemandResourceQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            string owner = writer.Execution.Runs.GetOwnerById(run) as string
                ?? throw new InvalidOperationException("unknown_run");
            string key = message.Type + "/" + message.Id;
            (string Run, string Block, string Visit)? active = Catalog.CurrentBlock.Value;
            if (!ledger.Calls.InvocationPolicyCurrent(run) || !Catalog.Permits(owner, key)
                || ledger.ScopeDenies(run, "", key) || ActiveScopeDenies())
                throw Denied();
            if (message.Type == "provider" && !ledger.SnapshotPermits(run, message.Id))
                throw Denied();

            bool ActiveScopeDenies() =>
                active?.Run == run && ledger.ScopeDenies(run, active.Value.Block, key);
        }

        return default;
    }
}

internal sealed record RouteInputCommand(
    string Run,
    string Source,
    string Target,
    string Value,
    string[]? Grants,
    bool PersistValue)
    : ICommand<int>;

internal sealed class RouteInputHandler(
    SqliteWriteContext writer,
    Catalog Catalog,
    SqliteToolOperations ledger)
    : CommandHandler<RouteInputCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RouteInputCommand message)
    {
        ledger.RouteGrants(message.Run, message.Source, message.Target, message.Grants);
        if (!message.PersistValue)
            return 0;
        return writer.Execution.BlockValues.InsertPutBlockValue(
                   message.Run,
                   "input." + message.Target,
                   Catalog.Secrets.Redact(message.Value));
    }
}
