namespace Orux.Core.Storage;

internal abstract class DocumentsMap
{
    internal sealed class DocumentRow
    {
        internal string? Evidence { get; init; }
        internal string? Citations { get; init; }
        internal string Run { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Name { get; init; } = null!;
        internal int Version { get; init; }
        internal string Payload { get; init; } = null!;
        internal string Links { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal bool Personal { get; init; }
    }

    internal sealed class NextEmbeddingRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Hash { get; init; } = null!;
        internal string Input { get; init; } = null!;
    }

    internal sealed class PendingDiscoveriesRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal object Content { get; init; } = null!;
    }

    internal abstract List<string> MatchDocuments(
        string owner,
        bool personal,
        string? name,
        string terms);
    internal abstract List<string> MatchDocumentsId(
        string owner,
        bool personal,
        string? name,
        string query);
    internal abstract List<NextEmbeddingRow> NextEmbedding(string owner, string model);
    internal abstract List<PendingDiscoveriesRow> PendingDiscoveries(
        string findingType,
        int pageLimit);
    internal abstract long? ReadCheckForecastProcedure(
        string procedureMemory,
        string procedureId,
        long revision,
        string run,
        string profile);
    internal abstract object? ReadCurrentDocument(
        string owner,
        bool personal,
        string? name,
        string id);
    internal abstract List<DocumentRow> ReadDocument(string owner, string id, long? revision);
    internal abstract int DeleteForgetDocument(string id);
    internal abstract int InsertAddDocument(
        string id,
        string owner,
        string run,
        string name,
        string hash,
        bool personal);
    internal abstract int UpdateReviseDocument(string? editId, string hash);
}
