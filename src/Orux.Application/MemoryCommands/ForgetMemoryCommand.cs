using Orux.Core;

namespace Orux.Application.MemoryCommands;

internal sealed record ForgetMemoryCommand(
    string Owner,
    string Run,
    long ExpectedRevision)
    : ICommand<MemoryRevision>;

internal sealed class ForgetMemoryHandler(IMemoryStore ledger)
    : ISyncCommandHandler<ForgetMemoryCommand, MemoryRevision>
{
    /// <inheritdoc />
    public Result<MemoryRevision> Handle(
        ForgetMemoryCommand message,
        CancellationToken cancellation)
    {
        MemoryNote? current = ledger.Load(message.Owner, message.Run);
        if (current?.Forget(message.ExpectedRevision) is not { } next || !ledger.Save(next))
            throw new ApiError(409, "memory_conflict");
        return Result<MemoryRevision>.Success(new MemoryRevision(next.Run, next.Revision));
    }
}
