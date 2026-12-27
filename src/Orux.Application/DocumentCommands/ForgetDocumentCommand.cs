using Orux.Core;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the forget document operation.</summary>
public sealed record ForgetDocumentCommand(
    string Owner,
    string Id,
    long Revision)
    : ICommand<bool>;

internal sealed class ForgetDocumentHandler(
    IDocumentStore store)
    : ISyncCommandHandler<ForgetDocumentCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ForgetDocumentCommand message, CancellationToken cancellation)
    {
        Document current = store.Load(message.Owner, message.Id)
            ?? throw new ApiError(404, "unknown_document");
        if (current.Revision != message.Revision)
            throw new ApiError(409, "document_conflict");
        return Result<bool>.Success(store.Forget(current));
    }
}
