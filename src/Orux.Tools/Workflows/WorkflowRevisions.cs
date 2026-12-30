using Orux.Application.Workflows.Queries;
using Orux.Application;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

public sealed partial class WorkflowLibrary
{
    private readonly Dictionary<string, Catalog.LoadedWorkflow> cached = new(
        StringComparer.Ordinal);
    private readonly Queue<string> order = new();

    private CallableWorkflow? LoadContract(string version)
    {
        lock (cached)
            if (cached.TryGetValue(version, out Catalog.LoadedWorkflow? hit))
                return hit.Contract;
        if (queries.Get<RevisionBodyQuery, string?>(
                new(version)).Require() is not { } body || Hash(body) != version)
            return null;
        try
        {
            return Contract(WorkflowRevision.Read(body).Design, version);
        }
        catch (Exception e) when (DefinitionError(e))
        {
            return null;
        }
    }

    private CallableWorkflow? Contract(WorkflowDesign definition, string version)
    {
        if (definition.Callable is not { } contract)
            return null;
        string id = definition.Id;
        var item = new CallableWorkflow(
            id,
            id,
            version,
            contract.Description,
            contract.Input,
            contract.Grants,
            contract.Outcomes);
        catalog.ValidateCallable(item);
        return item;
    }

    private Catalog.LoadedWorkflow? LoadRevision(string version)
    {
        lock (cached)
            if (cached.TryGetValue(version, out Catalog.LoadedWorkflow? hit))
                return hit;
        // Admission may own the ledger writer. Give up the cache lock before acquiring it.
        string? body = queries.Get<RevisionBodyQuery, string?>(new(version)).Require();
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
        Catalog.LoadedWorkflow value)
    {
        lock (cached)
        {
            if (cached.TryAdd(version, value))
            {
                order.Enqueue(version);
                if (order.Count > location.CacheEntries)
                    cached.Remove(order.Dequeue());
            }
            return cached[version];
        }
    }

    private Catalog.LoadedWorkflow Parse(string body, string version)
    {
        if (version != Hash(body))
            throw new InvalidDataException("Workflow version fingerprint mismatch.");
        WorkflowRevision revision = WorkflowRevision.Read(body);
        WorkflowDesign graph = revision.Design;
        string[] errors = graph.Check(catalog);
        if (errors.Length > 0)
            throw new InvalidDataException(string.Join("\n", errors));
        return new(graph.Id, revision.Compile(catalog), graph, Contract(graph, version));
    }

}
