using Orux.Core;

namespace Orux.Application.Documents;

public sealed partial class DocumentLibrary
{
    private readonly ICommandBus commands;
    private readonly IDocumentReader documentData;
    private readonly IQueryBus queries;
    private readonly IRelationshipReader relationshipData;
    private readonly IMemoryReader notesReader;
    private readonly DocumentRevisionReader revisions;

    internal DocumentLibrary(
        ICommandBus commands,
        IDocumentReader documentData,
        IQueryBus queries,
        IRelationshipReader relationshipData,
        IMemoryReader notesReader,
        DocumentRevisionReader revisions)
    {
        this.commands = commands;
        this.documentData = documentData;
        this.queries = queries;
        this.relationshipData = relationshipData;
        this.notesReader = notesReader;
        this.revisions = revisions;
    }

    internal StoredDocument Personal(string id)
    {
        StoredDocument document = ReadDocument("local", id);
        return document.Personal ? document : throw new ApiError(403, "forbidden");
    }
}
