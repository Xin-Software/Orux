using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record PublishDraftCommand(
    DefinitionFile File,
    WorkflowDraft Draft)
    : ICommand<WorkflowDraft>;

internal sealed class PublishDraftHandler(WorkflowStore workflowStore)
    : ICommandHandler<PublishDraftCommand, WorkflowDraft>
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
