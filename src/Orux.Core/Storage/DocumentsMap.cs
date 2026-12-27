namespace Orux.Core.Storage;

/// <summary>Defines storage operations for documents.</summary>
public abstract class DocumentsMap
{
    /// <summary>Projects document data from documents.</summary>
    public sealed class DocumentRow
    {
        /// <summary>Gets the evidence.</summary>
        public string? Evidence { get; init; }
        /// <summary>Gets the citations.</summary>
        public string? Citations { get; init; }
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the name.</summary>
        public string Name { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public int Version { get; init; }
        /// <summary>Gets the payload.</summary>
        public string Payload { get; init; } = null!;
        /// <summary>Gets the links.</summary>
        public string Links { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Indicates whether personal applies.</summary>
        public bool Personal { get; init; }
    }

    /// <summary>Projects next embedding data from documents.</summary>
    public sealed class NextEmbeddingRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the hash.</summary>
        public string Hash { get; init; } = null!;
        /// <summary>Gets the input.</summary>
        public string Input { get; init; } = null!;
    }

    /// <summary>Projects pending discoveries data from documents.</summary>
    public sealed class PendingDiscoveriesRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the content.</summary>
        public object Content { get; init; } = null!;
    }

    /// <summary>Returns match documents for documents.</summary>
    public abstract List<string> MatchDocuments(
        string owner,
        bool personal,
        string? name,
        string terms);
    /// <summary>Returns match documents identifier for documents.</summary>
    public abstract List<string> MatchDocumentsId(
        string owner,
        bool personal,
        string? name,
        string query);
    /// <summary>Returns next embedding for documents.</summary>
    public abstract List<NextEmbeddingRow> NextEmbedding(string owner, string model);
    /// <summary>Returns pending discoveries for documents.</summary>
    public abstract List<PendingDiscoveriesRow> PendingDiscoveries(
        string findingType,
        int pageLimit);
    /// <summary>Reads documents data for check forecast procedure.</summary>
    public abstract long? ReadCheckForecastProcedure(
        string procedureMemory,
        string procedureId,
        long revision,
        string run,
        string profile);
    /// <summary>Reads documents data for current document.</summary>
    public abstract object? ReadCurrentDocument(
        string owner,
        bool personal,
        string? name,
        string id);
    /// <summary>Reads documents data for document.</summary>
    public abstract List<DocumentRow> ReadDocument(string owner, string id, long? revision);
    /// <summary>Deletes documents data for forget document.</summary>
    public abstract int DeleteForgetDocument(string id);
    /// <summary>Inserts documents data for add document.</summary>
    public abstract int InsertAddDocument(
        string id,
        string owner,
        string run,
        string name,
        string hash,
        bool personal);
    /// <summary>Updates documents data for revise document.</summary>
    public abstract int UpdateReviseDocument(string? editId, string hash);
}
