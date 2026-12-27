using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger sessions operations.</summary>
public sealed partial class LedgerSessions
{
    // Snapshots copy references to immutable revisions. A missing baseline is
    // distinct from a reference to an explicit JSON null.

    // No native continuation can consume a terminal, fully released tree.
    // Persistent contexts and suspended trees are never descendants of a run.
    internal void RetireContexts(string root)
    {
        writer.Context.UpdateRetireContexts(root);
        writer.Execution.UpdateRetireContexts();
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
            && writer.Context.HasId(run) != null
            && writer.Context.HasId(id) == null
        )
            throw new InvalidDataException("missing_branch_context");
        return id;
    }

    internal void Derive(string id, string parent, bool refresh = false)
    {
        if (writer.Context.InsertDeriveContexts(id, parent) == 0)
        {
            if (writer.Context.GetParentById(id) as string != parent)
                throw new InvalidDataException("context_parent_mismatch");
            if (!refresh)
                return;
            writer.Context.UpdateDerive(id);
            writer.Context.DeleteDerive(id);
        }
        writer.Context.InsertDeriveContextValues(id, parent);
    }

    internal void AcquireContext(string root)
    {
        string persistent =
            "session/" + writer.Execution.GetSessionById(root);
        writer.Context.InsertAcquireContext(persistent);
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
                writer.Context.ReadDeclare(run, v.Key) as string;
            if (
                existing != null
                && !JsonElement.DeepEquals(
                    JsonSerializer.Deserialize<JsonElement>(existing),
                    v.Schema)
            )
            {
                writer.Context.UpdateDeclare(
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
        writer.Context.WriteContextRevision(schema, value);
        writer.Context.WriteContextValue(context, name);
    }

    internal string? ReadContext(string context, string name) =>
        writer.Context.ReadContext(context, name) as string;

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
        var merge = new ContextMerge(destination);
        foreach (string source in sources.Order(StringComparer.Ordinal))
        {
            MergeContextsProjection? prior = writer.Context.MergeContexts(source)
                .FirstOrDefault();
            if (!merge.Include(
                writer.Context.GetParentById(source) as string,
                writer.Context.GetErrorById(source) as string,
                prior?.Destination,
                prior?.Error))
                continue;
            foreach (CollectChangesProjection change in writer.Context
                .CollectChanges(source, destination))
                merge.Apply(
                    source,
                    change.Name,
                    change.Current,
                    change.Matches,
                    !IncompatibleSchema(destination, change.Name, change.NewSchema));
        }
        writer.Context.Save(merge, sources);
        return merge.Error;
    }

    internal void PublishContext(string root)
    {
        string session = (string)writer.Execution.GetSessionById(root)!;
        if (writer.Context.GetErrorById(root) is string)
            return;
        if (
            writer.Context.ReadPublishContext(root) != null
        )
            return;
        if (MergeContexts([root], "session/" + session) is { } error)
            throw new InvalidDataException(error);
        writer.Session.UpdatePublishContext(session);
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
