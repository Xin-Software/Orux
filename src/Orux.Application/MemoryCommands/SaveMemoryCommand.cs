using Orux.Core;

namespace Orux.Application.MemoryCommands;

internal sealed record SaveMemoryCommand(
    string Owner,
    string Run,
    string Text,
    long ExpectedRevision)
    : ICommand<MemoryRevision>;

internal sealed class SaveMemoryHandler(MemoryStore ledger)
    : ICommandHandler<SaveMemoryCommand, MemoryRevision>
{
    /// <inheritdoc />
    public Result<MemoryRevision> Handle(SaveMemoryCommand message, CancellationToken cancellation)
    {
        return Result<MemoryRevision>.Success(
            ledger.Save(message.Owner, message.Run, message.Text, message.ExpectedRevision));
    }
}
