using static Orux.Workflows.WorkflowDefinitionFiles;
using Orux.Core;
using System.Text.Json;

namespace Orux.Workflows;

public sealed partial class WorkflowLibrary
{
    private readonly Dictionary<string, (Catalog.LoadedWorkflow Value, bool Imported)> cached = new(
        StringComparer.Ordinal
    );
    private readonly Queue<string> order = new();

    private CallableWorkflow? LoadContract(string version)
    {
        lock (cached)
            if (cached.TryGetValue(version, out (Catalog.LoadedWorkflow Value, bool Imported) hit))
                return hit.Value.Contract;
        if (store.RevisionBody(version) is not { } body || Hash(body) != version)
            return null;
        try
        {
            using var document = JsonDocument.Parse(body);
            return Contract(document.RootElement, version);
        }
        catch (Exception e) when (DefinitionError(e))
        {
            return null;
        }
    }

    private CallableWorkflow? Contract(JsonElement definition, string version)
    {
        if (WorkflowDesign.ReadContract(definition) is not { } contract)
            return null;
        string id = Fields.Text(definition, "definitionId", 64)!;
        var item = new CallableWorkflow(
            id,
            id,
            version,
            contract.Description,
            contract.Input,
            contract.Grants,
            contract.Outcomes
        );
        catalog.ValidateCallable(item);
        return item;
    }

    private Catalog.LoadedWorkflow? LoadRevision(string version)
    {
        lock (cached)
            if (cached.TryGetValue(version, out (Catalog.LoadedWorkflow Value, bool Imported) hit))
                return hit.Value;
        // Admission may own the ledger writer. Give up the cache lock before acquiring it.
        string? body = store.RevisionBody(version);
        if (body == null)
            return null;
        try
        {
            return Remember(version, Parse(body, version));
        }
        catch (Exception e) when (DefinitionError(e))
        {
            return null;
        }
    }

    private Catalog.LoadedWorkflow Remember(
        string version,
        Catalog.LoadedWorkflow value,
        bool imported = false
    )
    {
        lock (cached)
        {
            if (cached.TryAdd(version, (value, imported)))
            {
                order.Enqueue(version);
                if (order.Count > location.CacheEntries)
                    cached.Remove(order.Dequeue());
            }
            else if (imported)
                cached[version] = (value, true);
            return cached[version].Value;
        }
    }

    private Catalog.LoadedWorkflow Parse(string body, string version)
    {
        if (version != Hash(body))
            throw new InvalidDataException("Workflow version fingerprint mismatch.");
        using var doc = JsonDocument.Parse(body);
        JsonElement def = doc.RootElement;
        string? id = Fields.Text(def, "definitionId", 64);
        if (!WorkflowDesign.Identifier(id))
            throw new InvalidDataException("Invalid workflow ID.");
        JsonElement root = def.GetProperty("root");
        if (root.GetProperty("type").GetString() != "Elsa.Flowchart")
            throw new InvalidDataException(
                "Only typed workflow definitions are supported. "
                    + "Recreate obsolete development definitions."
            );
        WorkflowDesign graph = WorkflowDesign.Read(def, catalog);
        string[] errors = graph.Check(catalog);
        if (errors.Length > 0)
            throw new InvalidDataException(string.Join("\n", errors));
        return new(id!, body, graph, Contract(def, version));
    }

    private async Task<Catalog.LoadedWorkflow> Prepare(string body, string version)
    {
        Catalog.LoadedWorkflow loaded = Parse(body, version);
        await new WorkflowImporter(scopes).Import(body, version);
        return loaded;
    }

    internal async Task EnsureImported(string version, CancellationToken cancellationToken)
    {
        if (!version.StartsWith("local-", StringComparison.Ordinal))
            return;
        lock (cached)
            if (cached.TryGetValue(
                version,
                out (Catalog.LoadedWorkflow Value, bool Imported) hit
            ) && hit.Imported)
                return;
        await changes.WaitAsync(cancellationToken);
        try
        {
            lock (cached)
                if (cached.TryGetValue(
                    version,
                    out (Catalog.LoadedWorkflow Value, bool Imported) hit
                ) && hit.Imported)
                    return;
            Catalog.LoadedWorkflow loaded = catalog.Revision(
                version
            ) ?? throw new InvalidDataException("Pinned workflow unavailable.");
            await new WorkflowImporter(scopes).Import(loaded.Body, version);
            Remember(version, loaded, imported: true);
        }
        finally { changes.Release(); }
    }
}
