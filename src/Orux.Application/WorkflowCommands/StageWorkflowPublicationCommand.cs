using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record StageWorkflowPublicationCommand(
    DefinitionFile File,
    WorkflowDraft Draft,
    ManagedPublication Publication)
    : ICommand<int>;

internal sealed class StageWorkflowPublicationHandler(
    LedgerWorkflowDefinitions ledger)
    : ISyncCommandHandler<StageWorkflowPublicationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        StageWorkflowPublicationCommand message,
        CancellationToken cancellation)
    {
        return Result<int>.Success(
            ledger.StagePublication(message.File, message.Draft, message.Publication));
    }
}
