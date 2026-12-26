using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed record ShellEvidenceQuery(string Text, long Offset) : IQuery<object>;

internal sealed class ShellEvidenceHandler(SqliteWriteContext writer, DocumentLibrary documents)
    : QueryHandler<ShellEvidenceQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ShellEvidenceQuery request)
    {
        lock (writer.Sync)
        {
            List<string> matches = documents.MatchDocuments(
                new("local", true),
                request.Text,
                out _);
            return new
            {
                notes = writer.Memory.Search("local", request.Text, null, request.Offset, 4).Items,
                documents = matches.Skip((int)Math.Min(request.Offset, int.MaxValue))
                    .Take(4)
                    .Select(documents.Personal)
                    .Select(d => new { d.Id, d.Revision, d.Name, d.RunId, d.EvidenceEvents })
                    .ToArray(),
            };
        }
    }
}

internal sealed record SearchDocumentsQuery(string Owner, FindDocuments Options)
    : IQuery<DocumentMatches>;

internal sealed class SearchDocumentsHandler(DocumentLibrary documents)
    : IQueryHandler<SearchDocumentsQuery, DocumentMatches>
{
    /// <inheritdoc />
    public Orux.Core.Messaging.Result<DocumentMatches> Handle(
        SearchDocumentsQuery request, CancellationToken cancellation)
    {
        FindDocuments query = request.Options;
        return Orux.Core.Messaging.Result<DocumentMatches>.Success(documents.SearchDocuments(
            new(request.Owner, query.Personal, query.Name),
            query.Text,
            query.Model,
            query.Vector,
            query.Follow,
            cancellation));
    }
}

internal sealed record FindNotesQuery(
    GrantCaller? Grant,
    FindMemories Query)
    : IQuery<MemoryPage>;

internal sealed class FindNotesHandler(
    SqliteWriteContext writer,
    GrantAuthority Access)
    : QueryHandler<FindNotesQuery, MemoryPage>
{
    /// <inheritdoc />
    protected override MemoryPage Execute(FindNotesQuery message)
    {
        FindMemories query = message.Query;
        lock (writer.Sync)
        {
            // Authorization at the transport records the audit. Recheck without a second audit.
            if (message.Grant != null)
                Access.RequireScope(message.Grant.Grant, "memory/search", query.Run);
            return writer.Memory.Search("local", query.Text, query.Run, query.Offset);
        }
    }
}
