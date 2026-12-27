namespace Orux.Application.WorkflowCommands;

internal sealed record DiscardUnpublishedCommand()
    : ICommand<int>;

internal sealed class DiscardUnpublishedHandler(IWorkflowStore workflowStore)
    : ICommandHandler<DiscardUnpublishedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DiscardUnpublishedCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(workflowStore.DeleteDiscardUnpublished());
    }
}
