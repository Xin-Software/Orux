using System.Text.Json;

namespace Orux.Application.Workflows.Commands;

/// <summary>Requests save draft.</summary>
public sealed record SaveDraftCommand(
    string Id,
    long Expected,
    string? Basis,
    JsonElement Design)
    : ICommand<WorkflowDraft>;

internal sealed class SaveDraftHandler(IWorkflowStore workflowStore)
    : ISyncCommandHandler<SaveDraftCommand, WorkflowDraft>
{
    /// <inheritdoc />
    public Result<WorkflowDraft> Handle(SaveDraftCommand message, CancellationToken cancellation)
    {
        return Result<WorkflowDraft>.Success(workflowStore.WriteDraft(
            message.Id,
            message.Expected,
            message.Basis,
            message.Design));
    }
}
