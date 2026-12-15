using Orux.Core;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private string[]? Scope(string run, string block) =>
        writer.Scalar(
            "SELECT grants FROM resource_scopes WHERE run=$0 AND block=$1",
            run,
            block
        ) is string json ? JsonSerializer.Deserialize<string[]>(json) : null;

    private void SaveScope(string run, string block, IEnumerable<string> keys) =>
        writer.Exec(
            "INSERT OR REPLACE INTO resource_scopes VALUES($0,$1,$2)",
            run,
            block,
            JsonSerializer.Serialize(keys.Distinct().Order(StringComparer.Ordinal))
        );

    /// <summary>Checks that the run's active scopes permit access to the resource.</summary>
    public void DemandResource(string run, string type, string id)
    {
        lock (writer.Sync)
        {
            string owner = writer.Scalar("SELECT owner FROM runs WHERE id=$0", run) as string
                ?? throw new InvalidOperationException("unknown_run");
            string key = type + "/" + id;
            (string Run, string Block, string Visit)? active = Catalog.CurrentBlock.Value;
            if (!InvocationPolicyCurrent(run) || !Catalog.Permits(owner, key)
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

    private bool HasProviderSnapshot(string run) =>
        writer.Scalar("SELECT 1 FROM provider_snapshots WHERE run=$0", run) != null;

    internal const string Unfinished =
        "state IN ('queued','running','resuming','suspended','cancelling')";

    private int UpgradeProviderSnapshots()
    {
        // Only the original sealed catalog can reconstruct a legacy run's providers.
        List<(string Id, string Owner)> pending = writer.Rows(
            "SELECT id,owner FROM runs JOIN policies ON policies.run=runs.id WHERE "
                + Unfinished + " AND revision=$0 AND NOT EXISTS "
                + "(SELECT 1 FROM provider_snapshots WHERE run=runs.id)",
            r => (Id: r.GetString(0), Owner: r.GetString(1)),
            Catalog.PolicyRevision
        );
        foreach ((string id, string owner) in pending)
        {
            SaveProviderSnapshot(id, owner);
            writer.Exec(
                "UPDATE policies SET revision=$0 WHERE run=$1",
                Catalog.RunPolicyRevision,
                id
            );
        }
        return pending.Count;
    }

    private void SaveProviderSnapshot(string run, string owner)
    {
        writer.Exec("INSERT INTO provider_snapshots VALUES($0)", run);
        foreach (Resource resource in Catalog.Discover(owner).Where(r => r.Type == "provider"))
            writer.Exec(
                "INSERT INTO snapshot_providers VALUES($0,$1,$2)",
                run,
                resource.Id,
                resource.Revision
            );
    }

    private bool SnapshotPermits(string run, string provider)
    {
        string? revision = writer.Scalar(
            "SELECT revision FROM snapshot_providers WHERE run=$0 AND provider=$1",
            run,
            provider
        ) as string;
        return revision != null && Catalog.Access.Find("provider", provider)?.Revision == revision;
    }

    private bool ProviderSnapshotCurrent(string run) =>
        writer.Rows(
            "SELECT provider,revision FROM snapshot_providers WHERE run=$0",
            reader => (Provider: reader.GetString(0), Revision: reader.GetString(1)),
            run
        ).All(
            snapshot => Catalog.Access.Find("provider", snapshot.Provider)?.Revision
                == snapshot.Revision
        );

    private void InheritProviderSnapshot(string parent, string child)
    {
        if (!HasProviderSnapshot(parent))
            throw Denied();
        writer.Exec("DELETE FROM snapshot_providers WHERE run=$0", child);
        writer.Exec(
            "INSERT INTO snapshot_providers SELECT $0,provider,revision FROM snapshot_providers "
                + "WHERE run=$1",
            child,
            parent
        );
    }

    private static InvalidOperationException Denied() =>
        new("resource_grant_denied") { Data = { ["orux.diagnostic"] = "permission" } };

    /// <summary>Routes a value and intersects the grants from contributing scopes.</summary>
    public void RouteInput(
        string run,
        string source,
        string target,
        string value,
        string[]? grants,
        bool persistValue = true
    ) => writer.Write(
        () =>
        {
            // A join can only keep grants available on every contributing leg.
            string[]? inherited = Scope(run, source);
            string[]? previous = Scope(run, target);
            string[][] scopes = new[] { inherited, grants, previous }.OfType<string[]>().ToArray();
            if (scopes.Length != 0)
                SaveScope(
                    run,
                    target,
                    scopes.Skip(1).Aggregate(scopes[0].AsEnumerable(), (a, b) => a.Intersect(b))
                );
            if (!persistValue)
                return 0;
            return writer.Exec(
                "INSERT OR REPLACE INTO block_values VALUES($0,$1,$2)",
                run,
                "input." + target,
                Catalog.Secrets.Redact(value)
            );
        }
    );
}
