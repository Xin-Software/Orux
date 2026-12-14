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

            bool ActiveScopeDenies() =>
                active?.Run == run && ScopeDenies(run, active.Value.Block, key);
        }
    }

    private bool ScopeDenies(string run, string block, string key) =>
        Scope(run, block) is { } scope && !scope.Contains(key);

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
