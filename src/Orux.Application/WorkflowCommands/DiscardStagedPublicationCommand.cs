using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record DiscardStagedPublicationCommand(
    DefinitionFile File)
    : ICommand<int>;

internal sealed class DiscardStagedPublicationHandler(
    LedgerWorkflowDefinitions ledger)
    : ICommandHandler<DiscardStagedPublicationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        DiscardStagedPublicationCommand message,
        CancellationToken cancellation)
    {
        DefinitionFile file = message.File;
        return Result<int>.Success(ledger.ClearPublication(file.Id));
    }
}
