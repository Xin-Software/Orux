using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record DiscardDraftCommand(string Id, long Revision)
    : ICommand<int>;

internal sealed class DiscardDraftHandler(WorkflowTables workflowTables)
    : ICommandHandler<DiscardDraftCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(DiscardDraftCommand message, CancellationToken cancellation)
    {
        if (workflowTables.WorkflowDrafts.Discard(message.Id, message.Revision) != 1)
            throw new ApiError(409, "draft_changed");
        return Result<int>.Success(0);
    }
}
