using System.Text.Json;
using Orux.Core;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

public sealed partial class WorkflowLibrary
{
    private async Task<WorkflowDraft> Revise(
        JsonElement p,
        string grant,
        string? brainRun
    )
    {
        Fields.Object(
            p,
            "id",
            "published",
            "revision",
            "dataVersion",
            "design",
            "rationale",
            "evidence"
        );
        string id = Id(p);
        if (catalog.Builtins.ContainsKey(id) || id == "orux-brain"
            || !catalog.Active.TryGetValue(id, out string? active)
            || !ManagedPublication.Pure(catalog.DesignFor(active)))
            throw new ApiError(403, "forbidden");
        WorkflowDraft? draft = store.Draft(id);
        if (draft == null || draft.Basis != active || Fields.Text(p, "published", 100) != active
            || Fields.Number(p, "revision", 0) != draft.Revision)
            throw new ApiError(409, "workflow_changed");
        if (!MatchesDraft(active, draft))
            throw new ApiError(409, "unpublished_edits");
        var publication = new ManagedPublication(
            grant,
            Reason(p, "rationale"),
            Reason(p, "evidence"),
            brainRun
        );
        WorkflowDesign graph = new DraftEditor(catalog, store).Read(p, id, draft, active);
        if (!ManagedPublication.Pure(graph))
            throw new ApiError(403, "forbidden");
        using IDisposable? publicationLock = BeginPublication(catalog);
        string[] errors = graph.Check(catalog);
        if (errors.Length != 0)
            throw new ApiError(422, string.Join("\n", errors));
        JsonElement design = JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json);
        return await Publish(id, active, draft with { Design = design }, graph, publication);
    }

    private string Reason(JsonElement p, string name)
    {
        string? value = Fields.Text(p, name, 1024);
        if (string.IsNullOrWhiteSpace(value))
            throw new ApiError(422, "invalid_" + name);
        catalog.Secrets.Reject(value);
        return value;
    }
}
