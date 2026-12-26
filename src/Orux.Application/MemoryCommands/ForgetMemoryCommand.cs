using Orux.Core;

namespace Orux.Application.MemoryCommands;

internal sealed record ForgetMemoryCommand(
    string Owner,
    string Run,
    long ExpectedRevision)
    : ICommand<MemoryRevision>;

internal sealed class ForgetMemoryHandler(MemoryStore ledger)
    : ICommandHandler<ForgetMemoryCommand, MemoryRevision>
{
    /// <inheritdoc />
    public Result<MemoryRevision> Handle(
        ForgetMemoryCommand message,
        CancellationToken cancellation)
    {
        long id = ledger.OperatorMemories.FindVisibleId(
                        message.Owner,
                        message.Run,
                        message.ExpectedRevision) ?? throw new ApiError(409, "memory_conflict");
        ledger.MemorySearch.Delete(id);
        ledger.MemoryRevisions.Delete(id);
        // Preserve the revision so an old edit cannot recreate forgotten content.
        ledger.OperatorMemories.MarkForgotten(id);
        return Result<MemoryRevision>.Success(
            new MemoryRevision(message.Run, message.ExpectedRevision + 1));
    }
}
