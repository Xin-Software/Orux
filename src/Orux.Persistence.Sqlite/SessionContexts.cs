using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteSessions
{
    // Snapshots copy references to immutable revisions. A missing baseline is
    // distinct from a reference to an explicit JSON null.
    internal void InitializeContexts()
    {
        writer.Execute(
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
            """);
        foreach (string action in new[] { "DELETE", "UPDATE" })
            writer.Execute(
                $"""
                CREATE TRIGGER IF NOT EXISTS reclaim_{action} AFTER {action} ON context_values
                BEGIN
                    DELETE FROM revisions WHERE id IN (OLD.current,OLD.baseline)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE current=revisions.id)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE baseline=revisions.id);
                END;
                """);
    }

    // No native continuation can consume a terminal, fully released tree.
    // Persistent contexts and suspended trees are never descendants of a run.
    internal void RetireContexts(string root)
    {
        writer.Context.RetiredContexts.UpdateRetireContexts(root);
        writer.Execution.MutationReceipts.UpdateRetireContexts();
    }

    internal string ContextId(string run, string? block = null)
    {
        block ??=
            Catalog.CurrentBlock.Value is { } current && current.Run == run ? current.Block : null;
        if (Catalog.DesignFor(Blocks.BlockVersion(run)) is not { } graph)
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
            && writer.Context.Contexts.HasId(run) != null
            && writer.Context.Contexts.HasId(id) == null
        )
            throw new InvalidDataException("missing_branch_context");
        return id;
    }

    internal void Derive(string id, string parent, bool refresh = false)
    {
        if (writer.Context.Contexts.InsertDerive(id, parent) == 0)
        {
            if (writer.Context.Contexts.GetParentById(id) as string != parent)
                throw new InvalidDataException("context_parent_mismatch");
            if (!refresh)
                return;
            writer.Context.Contexts.UpdateDerive(id);
            writer.Context.ContextValues.DeleteDerive(id);
        }
        writer.Context.ContextValues.InsertDerive(id, parent);
    }

    internal void AcquireContext(string root)
    {
        string persistent =
            "session/" + writer.Execution.Runs.GetSessionById(root);
        writer.Context.Contexts.InsertAcquireContext(persistent);
        Derive(root, persistent, true);
        Declare(root);
    }

    internal void Declare(string run)
    {
        if (Catalog.DesignFor(Blocks.BlockVersion(run))?.Data is not { } data)
            return;
        foreach (WorkflowVariable? v in data.Variables.Where(v => v.Scope == "session"))
        {
            string schema = JsonSerializer.Serialize(v.Schema);
            string? existing =
                writer.Context.ContextValues.ReadDeclare(run, v.Key) as string;
            if (
                existing != null
                && !JsonElement.DeepEquals(
                    JsonSerializer.Deserialize<JsonElement>(existing),
                    v.Schema)
            )
            {
                writer.Context.Contexts.UpdateDeclare(
                    run,
                    "Incompatible session schema for " + v.Key);
                return;
            }
            if (existing == null && v.InitialValue.ValueKind != JsonValueKind.Undefined)
                WriteContext(run, v.Key, schema, v.InitialValue.GetRawText());
        }
    }

    internal void WriteContext(string context, string name, string schema, string value)
    {
        writer.Context.Revisions.InsertWriteContext(schema, value);
        writer.Context.ContextValues.InsertWriteContext(context, name);
    }

    internal string? ReadContext(string context, string name) =>
        writer.Context.ContextValues.ReadContext(context, name) as string;

    // Called inside the same transaction as consumption, convergence or release.
    private bool IncompatibleSchema(string destination, string name, string? schema)
    {
        if (schema == null || destination.StartsWith("session/", StringComparison.Ordinal)
            || !name.StartsWith("vars.session.", StringComparison.Ordinal))
            return false;
        WorkflowDesign? graph = Catalog.DesignFor(Blocks.BlockVersion(destination.Split('/')[0]));
        WorkflowVariable? declaration = graph?.Data?.Variables.FirstOrDefault(v => v.Key == name);
        return declaration != null
            && !JsonElement.DeepEquals(
                declaration.Schema,
                JsonSerializer.Deserialize<JsonElement>(schema));
    }

    internal string? MergeContexts(string[] sources, string destination)
    {
        Dictionary<string, (string Source, long Revision)> changes = [];
        string? error = null;
        foreach (string source in sources.Order(StringComparer.Ordinal))
        {
            if (
                writer.Context.Contexts.GetParentById(source) as string
                != destination
            )
                throw new InvalidDataException("context_parent_mismatch");
            if (writer.Context.Contexts.GetErrorById(source) is string invalid)
                error ??= invalid;
            List<(string Parent, string? Error)> prior =
                writer.Context.Reconciled.MergeContexts(source)
                    .Select(r => (Parent: r.Destination, Error: r.Error)).ToList();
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
                writer.Context.ContextValues.InsertMergeContexts(
                    destination,
                    name,
                    change.Revision);
        foreach (string source in sources)
            writer.Context.Reconciled.InsertMergeContexts(source, error);
        return error;
    }

    private void CollectChanges(
        string source,
        string destination,
        Dictionary<string, (string Source, long Revision)> changes,
        ref string? error)
    {
        foreach (
            (string Name, long Revision, bool Matches, string? NewSchema) change in
                writer.Context.ContextValues.CollectChanges(source, destination)
                .Select(r =>
                    (
                        Name: r.Name,
                        Revision: r.Current,
                        Matches: r.Matches,
                        NewSchema: r.NewSchema)).ToList()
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

    internal void PublishContext(string root)
    {
        string session = (string)writer.Execution.Runs.GetSessionById(root)!;
        if (writer.Context.Contexts.GetErrorById(root) is string)
            return;
        if (
            writer.Context.Reconciled.ReadPublishContext(root) != null
        )
            return;
        if (MergeContexts([root], "session/" + session) is { } error)
            throw new InvalidDataException(error);
        writer.Session.Sessions.UpdatePublishContext(session);
    }

    /// <summary>Reconciles branch state and returns any session conflict.</summary>
    public string? SessionBoundary(string run, string block, string? winner = null) =>
        writer.Commands.Send<SessionBoundaryCommand, string?>(
            new SessionBoundaryCommand(run, block, winner)).Value;

    internal string? ReconcileBranches(string run, string block, string? winner)
    {
        WorkflowDesign graph = Catalog.DesignFor(Blocks.BlockVersion(run))!;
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

internal sealed record SessionBoundaryCommand(
    string Run,
    string Block,
    string? Winner)
    : ICommand<string?>;

internal sealed class SessionBoundaryHandler(
    SqliteWriteContext writer,
    SqliteSessions ledger)
    : CommandHandler<SessionBoundaryCommand, string?>
{
    /// <inheritdoc />
    protected override string? Execute(SessionBoundaryCommand message)
    {
        string run = message.Run;
        if (writer.Context.Contexts.HasId(run) == null)
        {
            if (
                writer.Execution.Runs.GetSessionById(ledger.Calls.TraceParent(run).Root)
                is string
            )
                throw new InvalidDataException("missing_session_context");
            return null;
        }
        if (writer.Context.Contexts.GetErrorById(run) is string error)
            return error;
        return ledger.ReconcileBranches(run, message.Block, message.Winner);
    }
}
