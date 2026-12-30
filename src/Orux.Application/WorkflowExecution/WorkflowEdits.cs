using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal static class WorkflowEdits
{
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
