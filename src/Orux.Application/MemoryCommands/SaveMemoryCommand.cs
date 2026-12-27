using Orux.Core;

namespace Orux.Application.MemoryCommands;

internal sealed record SaveMemoryCommand(
    string Owner,
    string Run,
    string Text,
    long ExpectedRevision)
    : ICommand<MemoryRevision>;

internal sealed class SaveMemoryHandler(IMemoryStore ledger, Catalog catalog)
    : ISyncCommandHandler<SaveMemoryCommand, MemoryRevision>
{
    /// <inheritdoc />
    public Result<MemoryRevision> Handle(SaveMemoryCommand message, CancellationToken cancellation)
    {
        if (!MemoryNote.Valid(message.Text))
            throw new ApiError(422, "invalid_memory");
        catalog.Secrets.Reject(message.Text);
        return Result<MemoryRevision>.Success(
            ledger.Save(message.Owner, message.Run, message.Text, message.ExpectedRevision));
    }
}
