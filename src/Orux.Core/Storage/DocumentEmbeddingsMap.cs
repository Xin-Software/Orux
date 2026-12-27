namespace Orux.Core.Storage;

/// <summary>Defines storage operations for document embeddings.</summary>
public abstract class DocumentEmbeddingsMap
{
    /// <summary>Projects vectors data from document embeddings.</summary>
    public sealed class VectorsRow
    {
        /// <summary>Gets the vector.</summary>
        public string? Vector { get; init; }
        /// <summary>Gets the rowid.</summary>
        public long Rowid { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
    }

    /// <summary>Reads document embeddings data for rank documents.</summary>
    public abstract object? ReadRankDocuments();
    /// <summary>Reads document embeddings data for vectors.</summary>
    public abstract List<VectorsRow> ReadVectors(
        string owner,
        bool personal,
        string? name,
        string model,
        long cursor,
        long last);
    /// <summary>Deletes document embeddings data for revise document.</summary>
    public abstract int DeleteReviseDocument(string? editId);
    /// <summary>Inserts document embeddings data for index document.</summary>
    public abstract int InsertIndexDocument(string id, string model, string input);
    /// <summary>Updates document embeddings data for finish embedding.</summary>
    public abstract int UpdateFinishEmbedding(
        string jobId,
        long revision,
        string hash,
        string model,
        string? vector);
}
