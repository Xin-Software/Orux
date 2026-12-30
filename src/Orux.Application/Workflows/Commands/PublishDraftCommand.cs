namespace Orux.Application.Workflows.Commands;

/// <summary>Requests publish draft.</summary>
public sealed record PublishDraftCommand(
    DefinitionFile File,
    WorkflowDraft Draft)
    : ICommand<WorkflowDraft>;

internal sealed class PublishDraftHandler(IWorkflowStore workflowStore)
    : ISyncCommandHandler<PublishDraftCommand, WorkflowDraft>
{
    /// <inheritdoc />
    public Result<WorkflowDraft> Handle(PublishDraftCommand message, CancellationToken cancellation)
    {
        DefinitionFile file = message.File;
        workflowStore.WriteDefinition(file, true);
        return Result<WorkflowDraft>.Success(workflowStore.WriteDraft(
            file.Id,
            message.Draft.Revision,
            file.Version,
            message.Draft.Design));
    }
}
