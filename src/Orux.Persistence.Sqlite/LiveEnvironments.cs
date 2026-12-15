using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal void RefreshEnvironments() =>
        Catalog.Access.RefreshEnvironments?.Invoke(PublishEnvironments);

    private void PublishEnvironments(ExecutionResources next)
    {
        lock (writer.Sync)
        {
            if (Catalog.Access.Execution.Entries.Any(
                p => next.Entries.GetValueOrDefault(p.Key)?.Revision != p.Value.Revision
            ))
                throw new InvalidDataException("Execution resource changed.");
            string revision = Catalog.RevisionWith(next.Entries.Values);
            writer.Write(() => RecordEnvironments(next, revision));
            Catalog.PublishEnvironments(next, revision);
        }
    }

    private int RecoverEnvironments()
    {
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS execution_catalog("
                + "id INTEGER PRIMARY KEY CHECK(id=1), resources TEXT NOT NULL)"
        );
        return RecordEnvironments(Catalog.Access.Execution, Catalog.RunPolicyRevision);
    }

    // An administrator can add an environment just before a shutdown. Reconstruct the
    // last catalog with current revisions so any other policy change still fails closed.
    private int RecordEnvironments(ExecutionResources next, string revision)
    {
        if (writer.Scalar("SELECT resources FROM execution_catalog") is string json)
        {
            HashSet<string> prior = JsonSerializer.Deserialize<HashSet<string>>(json)!;
            if (prior.Count < next.Restricted.Count && prior.IsSubsetOf(next.Restricted))
            {
                string previous = Catalog.RevisionWith(
                    next.Entries.Values.Where(r => prior.Contains(r.Type + "/" + r.Id))
                );
                writer.Exec(
                    "UPDATE policies SET revision=$0 WHERE revision=$1 AND run IN "
                        + "(SELECT id FROM runs WHERE " + Unfinished
                        + " OR state IN ('uncertain','interrupted'))",
                    revision,
                    previous
                );
            }
        }
        return writer.Exec(
            "INSERT OR REPLACE INTO execution_catalog VALUES(1,$0)",
            JsonSerializer.Serialize(next.Restricted)
        );
    }
}
