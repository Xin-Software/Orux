using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Snapshots copy references to immutable revisions. A missing baseline is
    // distinct from a reference to an explicit JSON null.
    private void InitializeContexts()
    {
        writer.Exec(
            """
            CREATE TABLE IF NOT EXISTS contexts(id TEXT PRIMARY KEY,parent TEXT,period INTEGER
                NOT NULL DEFAULT 1,error TEXT);
            CREATE TABLE IF NOT EXISTS revisions(id INTEGER PRIMARY KEY
                AUTOINCREMENT,schema_text TEXT NOT NULL,value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS context_values(context TEXT REFERENCES
                contexts(id),name TEXT,baseline INTEGER,current INTEGER REFERENCES
                revisions(id),PRIMARY KEY(context,name));
            CREATE INDEX IF NOT EXISTS context_parent ON contexts(parent);
            CREATE INDEX IF NOT EXISTS baseline_refs ON context_values(baseline);
            CREATE INDEX IF NOT EXISTS current_refs ON context_values(current);
            CREATE TEMP TABLE retired_contexts(id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS reconciled(source TEXT,period INTEGER,destination
                TEXT,error TEXT,PRIMARY KEY(source,period));
            """
        );
        foreach (string action in new[] { "DELETE", "UPDATE" })
            writer.Exec(
                $"""
                CREATE TRIGGER IF NOT EXISTS reclaim_{action} AFTER {action} ON context_values
                BEGIN
                    DELETE FROM revisions WHERE id IN (OLD.current,OLD.baseline)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE current=revisions.id)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE baseline=revisions.id);
                END;
                """
            );
    }

    // No native continuation can consume a terminal, fully released tree.
    // Persistent contexts and suspended trees are never descendants of a run.
    private void RetireContexts(string root)
    {
        writer.Exec(
            """
            WITH RECURSIVE retired(id) AS (
                SELECT $0 UNION SELECT child FROM invocations WHERE root=$0
                UNION SELECT c.id FROM contexts c JOIN retired r ON c.parent=r.id
            ) INSERT INTO retired_contexts SELECT id FROM retired
            """,
            root
        );
        writer.Exec(
            """
            UPDATE mutation_receipts SET value='' WHERE run IN retired_contexts;
            DELETE FROM context_values WHERE context IN retired_contexts;
            DELETE FROM reconciled WHERE source IN retired_contexts;
            DELETE FROM contexts WHERE id IN retired_contexts;
            DELETE FROM retired_contexts;
            """
        );
    }

    private string ContextId(string run, string? block = null)
    {
        block ??=
            Catalog.CurrentBlock.Value is { } current && current.Run == run ? current.Block : null;
        if (Catalog.DesignFor(BlockVersion(run)) is not { UsesExplicitScheduling: true } graph)
            return run;
        if (block == null)
        {
            if (ControlFlow.For(graph).Forks.Count > 0)
                throw new InvalidDataException("missing_session_activity");
            return run;
        }
        var flow = ControlFlow.For(graph);
        if (!flow.Forward.ContainsKey(block))
            throw new InvalidDataException("unknown_session_activity");
        string id = run + flow.ContextPaths.GetValueOrDefault(block);
        if (
            id != run
            && writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", run) != null
            && writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", id) == null
        )
            throw new InvalidDataException("missing_branch_context");
        return id;
    }

    private void Derive(string id, string parent, bool refresh = false)
    {
        if (writer.Exec("INSERT OR IGNORE INTO contexts(id,parent) VALUES($0,$1)", id, parent) == 0)
        {
            if (writer.Scalar("SELECT parent FROM contexts WHERE id=$0", id) as string != parent)
                throw new InvalidDataException("context_parent_mismatch");
            if (!refresh)
                return;
            writer.Exec("UPDATE contexts SET period=period+1,error=NULL WHERE id=$0", id);
            writer.Exec("DELETE FROM context_values WHERE context=$0", id);
        }
        writer.Exec(
            "INSERT INTO context_values SELECT $0,name,current,current FROM "
                + "context_values WHERE context=$1",
            id,
            parent
        );
    }

    private void AcquireContext(string root)
    {
        string persistent =
            "session/" + writer.Scalar("SELECT session FROM runs WHERE id=$0", root);
        writer.Exec("INSERT OR IGNORE INTO contexts(id) VALUES($0)", persistent);
        Derive(root, persistent, true);
        Declare(root);
    }

    private void Declare(string run)
    {
        if (Catalog.DesignFor(BlockVersion(run))?.Data is not { } data)
            return;
        foreach (WorkflowVariable? v in data.Variables.Where(v => v.Scope == "session"))
        {
            string schema = JsonSerializer.Serialize(v.Schema);
            string? existing =
                writer.Scalar(
                    "SELECT schema_text FROM context_values JOIN revisions ON current=id "
                        + "WHERE context=$0 AND name=$1",
                    run,
                    v.Key
                ) as string;
            if (
                existing != null
                && !JsonElement.DeepEquals(
                    JsonSerializer.Deserialize<JsonElement>(existing),
                    v.Schema
                )
            )
            {
                writer.Exec(
                    "UPDATE contexts SET error=$1 WHERE id=$0",
                    run,
                    "Incompatible session schema for " + v.Key
                );
                return;
            }
            if (existing == null && v.InitialValue.ValueKind != JsonValueKind.Undefined)
                WriteContext(run, v.Key, schema, v.InitialValue.GetRawText());
        }
    }

    private void WriteContext(string context, string name, string schema, string value)
    {
        writer.Exec("INSERT INTO revisions(schema_text,value) VALUES($0,$1)", schema, value);
        writer.Exec(
            """
            INSERT INTO context_values(context,name,current) VALUES($0,$1,last_insert_rowid())
            ON CONFLICT(context,name) DO UPDATE SET current=excluded.current
            """,
            context,
            name
        );
    }

    private string? ReadContext(string context, string name) =>
        writer.Scalar(
            "SELECT value FROM context_values JOIN revisions ON current=id WHERE "
                + "context=$0 AND name=$1",
            context,
            name
        ) as string;

    // Called inside the same transaction as consumption, convergence or release.
    private bool IncompatibleSchema(string destination, string name, string? schema)
    {
        if (schema == null || destination.StartsWith("session/", StringComparison.Ordinal)
            || !name.StartsWith("vars.session.", StringComparison.Ordinal))
            return false;
        WorkflowDesign? graph = Catalog.DesignFor(BlockVersion(destination.Split('/')[0]));
        WorkflowVariable? declaration = graph?.Data?.Variables.FirstOrDefault(v => v.Key == name);
        return declaration != null
            && !JsonElement.DeepEquals(
                declaration.Schema,
                JsonSerializer.Deserialize<JsonElement>(schema)
            );
    }

    private string? MergeContexts(string[] sources, string destination)
    {
        Dictionary<string, (string Source, long Revision)> changes = [];
        string? error = null;
        foreach (string source in sources.Order(StringComparer.Ordinal))
        {
            if (
                writer.Scalar("SELECT parent FROM contexts WHERE id=$0", source) as string
                != destination
            )
                throw new InvalidDataException("context_parent_mismatch");
            if (writer.Scalar("SELECT error FROM contexts WHERE id=$0", source) is string invalid)
                error ??= invalid;
            List<(string Parent, string? Error)> prior = writer.Rows(
                "SELECT r.destination,r.error FROM reconciled r JOIN contexts c ON "
                    + "r.source=c.id AND r.period=c.period WHERE c.id=$0",
                r => (Parent: r.GetString(0), Error: r.IsDBNull(1) ? null : r.GetString(1)),
                source
            );
            if (prior.Count > 0)
            {
                if (prior[0].Parent != destination)
                    throw new InvalidDataException("reconciliation_mismatch");
                error ??= prior[0].Error;
                continue;
            }
            CollectChanges(source, destination, changes, ref error);
        }
        if (error == null)
            foreach ((string? name, (string Source, long Revision) change) in changes)
                writer.Exec(
                    """
                    INSERT INTO context_values(context,name,current) VALUES($0,$1,$2)
                    ON CONFLICT(context,name) DO UPDATE SET current=excluded.current
                    """,
                    destination,
                    name,
                    change.Revision
                );
        foreach (string source in sources)
            writer.Exec(
                "INSERT OR IGNORE INTO reconciled SELECT id,period,parent,$1 FROM "
                    + "contexts WHERE id=$0",
                source,
                error
            );
        return error;
    }

    private void CollectChanges(
        string source,
        string destination,
        Dictionary<string, (string Source, long Revision)> changes,
        ref string? error
    )
    {
        foreach (
            (string Name, long Revision, bool Matches, string? NewSchema) change in writer.Rows(
                """
                SELECT v.name,v.current,v.baseline IS d.current,CASE WHEN v.baseline IS
                    NULL THEN r.schema_text END
                FROM context_values v JOIN revisions r ON r.id=v.current
                LEFT JOIN context_values d ON d.context=$1 AND d.name=v.name
                WHERE v.context=$0 AND v.baseline IS NOT v.current ORDER BY v.name
                """,
                r =>
                    (
                        Name: r.GetString(0),
                        Revision: r.GetInt64(1),
                        Matches: r.GetBoolean(2),
                        NewSchema: r.IsDBNull(3) ? null : r.GetString(3)
                    ),
                source,
                destination
            )
        )
        {
            // A caller can declare a variable without giving it an initial
            // value. No baseline row exists to carry its schema in that case.
            if (IncompatibleSchema(destination, change.Name, change.NewSchema))
                error ??=
                    $"Incompatible session schema for {change.Name} in {source} and "
                        + $"{destination}";
            if (!change.Matches || !changes.TryAdd(change.Name, (source, change.Revision)))
            {
                string other = change.Matches ? changes[change.Name].Source : destination;
                error ??= $"Conflicting writes to {change.Name} in {source} and {other}";
            }
        }
    }

    private void PublishContext(string root)
    {
        string session = (string)writer.Scalar("SELECT session FROM runs WHERE id=$0", root)!;
        if (writer.Scalar("SELECT error FROM contexts WHERE id=$0", root) is string)
            return;
        if (
            writer.Scalar(
                """
                SELECT 1 FROM reconciled r JOIN contexts c ON c.id=r.source AND c.period=r.period
                WHERE c.id=$0 AND r.destination=c.parent AND r.error IS NULL
                """,
                root
            ) != null
        )
            return;
        if (MergeContexts([root], "session/" + session) is { } error)
            throw new InvalidDataException(error);
        writer.Exec("UPDATE sessions SET revision=revision+1 WHERE id=$0", session);
    }

    /// <summary>Reconciles branch state and returns any session conflict.</summary>
    public string? SessionBoundary(string run, string block, string? winner = null) =>
        writer.Write(
            () =>
        {
            if (writer.Scalar("SELECT 1 FROM contexts WHERE id=$0", run) == null)
            {
                if (
                    writer.Scalar("SELECT session FROM runs WHERE id=$0", TraceParent(run).Root)
                    is string
                )
                    throw new InvalidDataException("missing_session_context");
                return null;
            }
            if (writer.Scalar("SELECT error FROM contexts WHERE id=$0", run) is string error)
                return error;
            return ReconcileBranches(run, block, winner);
        }
        );

    private string? ReconcileBranches(string run, string block, string? winner)
    {
        WorkflowDesign graph = Catalog.DesignFor(BlockVersion(run))!;
        var flow = ControlFlow.For(graph);
        string enclosing = ContextId(run, block);
        if (flow.Forks.TryGetValue(block, out string[]? arms))
            foreach (string arm in arms)
                Derive(run + arm, enclosing);
        if (!flow.Convergences.TryGetValue(block, out string? fork))
            return null;
        string[] sources =
            winner == null
                ? flow.Forks[fork].Select(path => run + path).ToArray()
                : [ContextId(run, winner)];
        return MergeContexts(sources, enclosing);
    }
}
