using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record FinishWorkflowPublicationCommand(
    DefinitionFile File)
    : ICommand<WorkflowDraft>, IRecoverableCommand;

internal sealed class FinishWorkflowPublicationHandler(
    WorkflowStore workflowStore,
    LedgerWorkflowDefinitions ledger)
    : ICommandHandler<FinishWorkflowPublicationCommand, WorkflowDraft>
{
    /// <inheritdoc />
    public Result<WorkflowDraft> Handle(
        FinishWorkflowPublicationCommand message,
        CancellationToken cancellation)
    {
        DefinitionFile file = message.File;
        workflowStore.WriteDefinition(file, true);
        return Result<WorkflowDraft>.Success(ledger.CompletePublication(file)!);
    }
}
