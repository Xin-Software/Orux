namespace Orux.Application.Workflows.Commands;

/// <summary>Requests discard draft.</summary>
public sealed record DiscardDraftCommand(string Id, long Revision)
    : ICommand<int>;

internal sealed class DiscardDraftHandler(IWorkflowStore workflowStore)
    : ISyncCommandHandler<DiscardDraftCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DiscardDraftCommand message, CancellationToken cancellation)
    {
        if (!workflowStore.Discard(message.Id, message.Revision))
            throw new ApiError(409, "draft_changed");
        return Result<int>.Success(0);
    }
}
