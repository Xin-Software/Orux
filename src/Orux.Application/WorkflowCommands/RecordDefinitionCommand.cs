using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record RecordDefinitionCommand(
    DefinitionFile File,
    bool Published)
    : ICommand<int>;

internal sealed class RecordDefinitionHandler(
    WorkflowStore workflowStore,
    LedgerWorkflowDefinitions ledger)
    : ICommandHandler<RecordDefinitionCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordDefinitionCommand message, CancellationToken cancellation)
    {
        workflowStore.WriteDefinition(message.File, message.Published);
        if (message.Published)
            ledger.CompletePublication(message.File);
        return Result<int>.Success(0);
    }
}
