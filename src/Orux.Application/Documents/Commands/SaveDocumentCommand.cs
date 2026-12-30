namespace Orux.Application.Documents.Commands;

/// <summary>Requests the save document operation.</summary>
public sealed record SaveDocumentCommand(
    string Owner,
    DocumentEdit Edit,
    bool Migrate,
    string? Model)
    : ICommand<StoredDocument>;

internal sealed class SaveDocumentHandler(IDocumentStore ledger, IRunMetadataReader execution)
    : ISyncCommandHandler<SaveDocumentCommand, StoredDocument>
{
    /// <inheritdoc />
    public Result<StoredDocument> Handle(
        SaveDocumentCommand message,
        CancellationToken cancellation)
    {
        return Result<StoredDocument>.Success(
            ledger.WriteDocument(
                execution,
                message.Owner,
                message.Edit,
                message.Migrate,
                message.Model));
    }
}
