using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record StageWorkflowPublicationCommand(
    DefinitionFile File,
    WorkflowDraft Draft,
    ManagedPublication Publication)
    : ICommand<int>;

internal sealed class StageWorkflowPublicationHandler(
    PublicationJournal publicationJournal)
    : ISyncCommandHandler<StageWorkflowPublicationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        StageWorkflowPublicationCommand message,
        CancellationToken cancellation)
    {
        return Result<int>.Success(
            publicationJournal.StagePublication(message.File, message.Draft, message.Publication));
    }
}
