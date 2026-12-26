namespace Orux.Core.Storage;

internal abstract class DocumentEmbeddingsMap
{
    internal sealed class VectorsRow
    {
        internal string? Vector { get; init; }
        internal long Rowid { get; init; }
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal abstract object? ReadRankDocuments();
    internal abstract List<VectorsRow> ReadVectors(
        string owner,
        bool personal,
        string? name,
        string model,
        long cursor,
        long last);
    internal abstract int DeleteReviseDocument(string? editId);
    internal abstract int InsertIndexDocument(string id, string model, string input);
    internal abstract int UpdateFinishEmbedding(
        string jobId,
        long revision,
        string hash,
        string model,
        string? vector);
}
