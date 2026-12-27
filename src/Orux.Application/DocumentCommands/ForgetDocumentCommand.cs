using Orux.Core;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the forget document operation.</summary>
public sealed record ForgetDocumentCommand(
    string Owner,
    string Id,
    long Revision)
    : ICommand<bool>;

internal sealed class ForgetDocumentHandler(
    DocumentReader documentReader,
    DocumentStore ledger)
    : ICommandHandler<ForgetDocumentCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ForgetDocumentCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        if (documentReader.Read(new ReadDocumentQuery(
                message.Owner,
                id,
                Revision: null)).Revision != message.Revision)
            throw new ApiError(409, "document_conflict");
        ledger.DocumentSearch.DeleteForgetDocument(id);
        return Result<bool>.Success(ledger.Documents.DeleteForgetDocument(id) == 1);
    }
}
