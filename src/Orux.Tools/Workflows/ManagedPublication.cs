using Orux.Application.Workflows.Queries;
using Orux.Application;
using Orux.Application.Workflows;
using System.Text.Json;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

public sealed partial class WorkflowLibrary
{
    private async Task<object> ManagedAction(
        string action,
        JsonElement p,
        string grant,
        string? brainRun)
    {
        if (action != "revise" && (brainRun == null || action is not ("trial" or "tested")))
            throw new ApiError(403, "forbidden");
        Fields.Object(
            p,
            "id",
            "published",
            "revision",
            "dataVersion",
            "design",
            "rationale",
            "evidence",
            "create",
            "testedVersion");
        string id = Id(p);
        bool create = p.TryGetProperty("create", out JsonElement flag) && flag.GetBoolean();
        if (create && action == "revise")
            throw new ApiError(403, "forbidden");
        WorkflowDraft draft = PublicationBase(p, id, create);
        var publication = new ManagedPublication(
            grant,
            Reason(p, "rationale"),
            Reason(p, "evidence"),
            brainRun,
            create);
        WorkflowDesign graph = new DraftEditor(catalog, commands).Read(p, id, draft, draft.Basis);
        if (!ManagedPublication.Pure(graph))
            throw new ApiError(403, "forbidden");
        using IDisposable? publicationLock = BeginPublication(catalog);
        DefinitionFile file = revisions.PrepareDraft(graph);
        if (action == "trial")
            return catalog.ContractForVersion(await StageDraft(file))!;
        if (action == "tested"
            && file.Version != Fields.Text(p, "testedVersion", 100))
            throw new ApiError(409, "workflow_changed");
        JsonElement design = JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json);
        return await Publish(draft.Basis, draft with { Design = design }, file, publication);
    }

    private WorkflowDraft PublicationBase(JsonElement p, string id, bool create)
    {
        if (catalog.Builtins.ContainsKey(id) || id == "orux-brain")
            throw new ApiError(403, "forbidden");
        WorkflowDraft? draft = queries.Get<DraftQuery, WorkflowDraft?>(new(id)).Require();
        string? active = catalog.Active.GetValueOrDefault(id);
        if (create)
        {
            if (active != null || draft != null || queries.Get<HistoryVersionsQuery, List<string>>(
                    new(id)).Require().Count != 0)
                throw new ApiError(409, "workflow_changed");
            return new(id, 0, null, p.GetProperty("design"));
        }
        if (active == null || !ManagedPublication.Pure(catalog.DesignFor(active)))
            throw new ApiError(403, "forbidden");
        if (draft == null || draft.Basis != active || Fields.Text(p, "published", 100) != active
            || Fields.Number(p, "revision", 0) != draft.Revision)
            throw new ApiError(409, "workflow_changed");
        if (!revisions.MatchesDraft(active, draft))
            throw new ApiError(409, "unpublished_edits");
        return draft;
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
