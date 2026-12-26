using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : IRecordReader
{
    internal RecordQueries Records => new(this);

    internal MemoryPage FindNotes(GrantCaller? grant, FindMemories query)
    {
        lock (writer.Sync)
        {
            // Authorization at the transport records the audit. Recheck without a second audit.
            if (grant != null && !ActiveGrant(grant.Grant).Scopes.Contains(
                new("memory/search", query.Run!)))
                throw new ApiError(403, "forbidden");
            return Records.Search(new("local"), query);
        }
    }

    DocumentMatches IRecordReader.Find(
        string owner,
        FindDocuments query,
        CancellationToken token) => SearchDocuments(
            new(owner, query.Personal, query.Name),
            query.Text,
            query.Model,
            query.Vector,
            query.Follow,
            token);

    StoredDocument IRecordReader.Document(string owner, GetDocument query) =>
        ReadDocument(owner, query.Id, query.Revision);

    object[] IRecordReader.Promises(ListPromises query, int limit) =>
        Promises(query.Id, query.Offset, limit);

    MemoryPage IRecordReader.Memories(string owner, FindMemories query, int limit) =>
        writer.Memory.Search(owner, query.Text, query.Run, query.Offset, limit);

    IEnumerable<string> IRecordReader.PersonalMatches(string query, long offset) =>
        MatchDocuments(new("local", true), query, out _).Skip((int)Math.Min(offset, int.MaxValue));
}
