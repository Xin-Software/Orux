namespace Orux.Application.WorkflowCommands;

internal sealed record DiscardUnpublishedCommand()
    : ICommand<int>;

internal sealed class DiscardUnpublishedHandler(WorkflowTables workflowTables)
    : ICommandHandler<DiscardUnpublishedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DiscardUnpublishedCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(workflowTables.PendingPublications.DeleteDiscardUnpublished());
    }
}
