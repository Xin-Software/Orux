namespace Orux.Application.Workflows.Commands;

internal sealed record DiscardUnpublishedCommand()
    : ICommand<int>;

internal sealed class DiscardUnpublishedHandler(IWorkflowStore workflowStore)
    : ISyncCommandHandler<DiscardUnpublishedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DiscardUnpublishedCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(workflowStore.DiscardUnpublished());
    }
}
