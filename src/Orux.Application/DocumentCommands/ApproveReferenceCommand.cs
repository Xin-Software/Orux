using Orux.Core;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the approve reference operation.</summary>
public sealed record ApproveReferenceCommand(
    string Id,
    long Revision,
    bool Enabled)
    : ICommand<object>;

internal sealed class ApproveReferenceHandler(
    DocumentLibrary Documents,
    ReferencesReader referencesReader,
    IDocumentStore documentStore,
    ReferenceCollection ledger)
    : ISyncCommandHandler<ApproveReferenceCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ApproveReferenceCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        long revision = message.Revision;
        if (revision < 1)
            throw new ApiError(422, "invalid_reference");
        if (message.Enabled)
        {
            StoredDocument source = Documents.ReadDocument("local", id);
            if (source.Personal || source.Revision != revision)
                throw new ApiError(422, "invalid_reference");
            documentStore.ApproveReference(id, revision);
            ledger.CheckCollectionSize();
        }
        else
            documentStore.RevokeReference(id, revision);
        return Result<object>.Success(referencesReader.Read(new ReferencesQuery()));
    }
}
