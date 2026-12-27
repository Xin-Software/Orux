using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class WorkflowEdits
{
    internal static void WriteDefinition(
        this IWorkflowStore store,
        DefinitionFile file,
        bool published)
    {
        store.StoreDefinition(file.Version, file.Id, file.Body);
        if (published)
        {
            store.SetPublishedFile(file.Id, file.Version, file.Path);
            store.RecordPublication(
                file.Id,
                file.Version,
                DateTimeOffset.UtcNow.ToString("O"));
        }
    }

    internal static WorkflowDraft WriteDraft(
        this IWorkflowStore store,
        string id,
        long expected,
        string? basis,
        JsonElement design)
    {
        WorkflowRevision current = store.Load(id);
        if (!current.Matches(expected))
            throw new ApiError(409, "draft_changed");
        return store.Save(current, basis, design);
    }
}
