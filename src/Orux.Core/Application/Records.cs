using System.Text.Json;

namespace Orux.Core;

internal sealed record ShellCaller(string Run, string Call);
internal sealed record ActivityCaller(string Run);
internal sealed record OperatorCaller(string Owner);
internal sealed record GrantCaller(string Grant);

internal interface IShellRequest;
internal interface IShellQuery : IShellRequest;
internal interface IShellCommand : IShellRequest;

internal sealed record GetDocument(string Id, long? Revision = null) : IShellQuery;
internal sealed record ListPromises(long Offset, string? Id = null) : IShellQuery;
internal sealed record SearchEvidence(string Text, long Offset) : IShellQuery;
internal sealed record ListWork(long Offset, string? Parent, string? Key) : IShellQuery;
internal sealed record ListInteractions(long Offset) : IShellQuery;
internal sealed record ListWorkflows(long Offset) : IShellQuery;
internal sealed record PredictAction(JsonElement Proposal) : IShellCommand;
internal sealed record ReportEffect(string Id, long ExitCode) : IShellCommand;
internal sealed record DelegateTask(string Key, JsonElement Proposal) : IShellCommand;

internal sealed record FindMemories(string Text, string? Run, long Offset);

internal interface IRecordReader
{
    DocumentMatches Find(string owner, FindDocuments query, CancellationToken token);
    StoredDocument Document(string owner, GetDocument query);
    object[] Promises(ListPromises query, int limit);
    MemoryPage Memories(string owner, FindMemories query, int limit);
    IEnumerable<string> PersonalMatches(string query, long offset);
}

// Shell handlers run inside the live call guard. Materialize results before releasing it.
internal sealed class RecordQueries(IRecordReader reader)
{
    internal DocumentMatches Find(string owner, FindDocuments query, CancellationToken token) =>
        reader.Find(owner, query, token);

    internal StoredDocument Read(OperatorCaller caller, GetDocument query) =>
        reader.Document(caller.Owner, query);

    internal object[] List(OperatorCaller caller, ListPromises query) =>
        caller.Owner == "local" ? reader.Promises(query, 100) : throw Forbidden();

    internal MemoryPage Search(OperatorCaller caller, FindMemories query) =>
        reader.Memories(caller.Owner, query, 25);

    internal object Shell(IShellQuery query) => query switch
    {
        GetDocument { Revision: null } read => Personal(read),
        ListPromises { Id: null } list => reader.Promises(list, 4),
        SearchEvidence search => Evidence(search),
        _ => throw Forbidden(),
    };

    private StoredDocument Personal(GetDocument query)
    {
        StoredDocument document = reader.Document("local", query);
        return document.Personal ? document : throw Forbidden();
    }

    private object Evidence(SearchEvidence query)
    {
        FindMemories notes = new(query.Text, null, query.Offset);
        return new
        {
            notes = reader.Memories("local", notes, 4).Items,
            documents = reader.PersonalMatches(query.Text, query.Offset)
                .Take(4)
                .Select(id => Personal(new(id)))
                .Select(d => new { d.Id, d.Revision, d.Name, d.RunId, d.EvidenceEvents })
                .ToArray(),
        };
    }

    private static ApiError Forbidden() => new(403, "forbidden");
}
