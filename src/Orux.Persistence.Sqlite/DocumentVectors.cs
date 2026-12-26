using static Orux.Persistence.Sqlite.DocumentLibrary;
using Orux.Application;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed record EmbeddingJob(
    string Id,
    long Revision,
    string Hash,
    string Model,
    string Input);

internal sealed partial class DocumentLibrary
{
    private sealed record VectorMatch(string Id, long Revision, double Score);
    private sealed record VectorRanking(VectorMatch[] Matches, bool Complete);

    // Keep only the highest scores from each prefix. Load bounded pages and release
    // the writer between pages. New documents cannot extend an in-flight scan.
    private VectorRanking RankDocuments(
        DocumentFilter filter,
        string model,
        float[] query,
        CancellationToken cancellation)
    {
        long last;
        lock (writer.Sync)
            last = (long?)writer.Document.DocumentEmbeddings.ReadRankDocuments() ?? 0;
        long cursor = 0;
        bool complete = true;
        VectorMatch[] best = [];
        while (cursor < last)
        {
            cancellation.ThrowIfCancellationRequested();
            List<VectorPageEntry> page =
                writer.Queries.Get<ReadVectorsQuery, List<VectorPageEntry>>(
                    new ReadVectorsQuery(filter, model, cursor, last)).Value;
            if (page.Count == 0)
                break;
            cursor = page[^1].Row;
            VectorMatch[] scores = page.Select(
                e => new VectorMatch(
                    e.Id,
                    e.Revision,
                    e.Vector == null ? double.NaN :
                        Similarity(query, JsonSerializer.Deserialize<float[]>(
                            e.Vector)!))).ToArray();
            complete &= scores.All(s => double.IsFinite(s.Score));
            best = best.Concat(scores.Where(s => s.Score > 0))
                .OrderByDescending(s => s.Score).Take(20).ToArray();
        }
        return new(best, complete);
    }

    internal sealed record VectorPageEntry(long Row, string Id, long Revision, string? Vector);

    // Keep exact references first. Combine the two rankings without comparing BM25
    // scores directly with cosine similarity. Prefer semantic matches on equal ranks.
    private static void MergeRanks(List<string> ids, int exact, IEnumerable<string> semantic)
    {
        var votes = new Dictionary<string, double>();
        foreach (IEnumerable<string> ranking in new[] { semantic, ids.Skip(exact) })
        {
            int position = 0;
            foreach (string id in ranking)
                votes[id] = votes.GetValueOrDefault(id) + 1.0 / ++position;
        }
        ids.RemoveRange(exact, ids.Count - exact);
        ids.AddRange(votes.OrderByDescending(pair => pair.Value).Select(pair => pair.Key));
    }

    private static double Similarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
            return double.NaN;
        double dot = 0, left = 0, right = 0;
        for (int i = 0;
            i < a.Length;
            ++i)
        {
            dot += (double)a[i] * b[i];
            left += (double)a[i] * a[i];
            right += (double)b[i] * b[i];
        }
        return dot / Math.Sqrt(left * right);
    }
}

internal sealed record NextEmbeddingQuery(string Owner, string Model)
    : IQuery<EmbeddingJob?>;

internal sealed class NextEmbeddingHandler(SqliteWriteContext writer)
    : QueryHandler<NextEmbeddingQuery, EmbeddingJob?>
{
    /// <inheritdoc />
    protected override EmbeddingJob? Execute(NextEmbeddingQuery message)
    {
        lock (writer.Sync)
            return writer.Document.Documents.NextEmbedding(message.Owner, message.Model)
                .Select(r => new EmbeddingJob(
                    r.Id,
                    r.Revision,
                    r.Hash,
                    message.Model,
                    r.Input)).SingleOrDefault();
    }
}

internal sealed record FinishEmbeddingCommand(
    EmbeddingJob Job,
    float[]? Vector)
    : ICommand<int>;

internal sealed class FinishEmbeddingHandler(SqliteWriteContext writer)
    : CommandHandler<FinishEmbeddingCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(FinishEmbeddingCommand message)
    {
        EmbeddingJob job = message.Job;
        return writer.Document.DocumentEmbeddings.UpdateFinishEmbedding(
              job.Id,
              job.Revision,
              job.Hash,
              job.Model,
              message.Vector == null ? null : JsonSerializer.Serialize(message.Vector));
    }
}

internal sealed record ReadVectorsQuery(
    DocumentFilter Filter,
    string Model,
    long Cursor,
    long Last)
    : IQuery<List<VectorPageEntry>>;

internal sealed class ReadVectorsHandler(SqliteWriteContext writer)
    : QueryHandler<ReadVectorsQuery, List<VectorPageEntry>>
{
    /// <inheritdoc />
    protected override List<VectorPageEntry> Execute(ReadVectorsQuery message)
    {
        DocumentFilter filter = message.Filter;
        lock (writer.Sync)
            return writer.Document.DocumentEmbeddings.ReadVectors(
                       filter.Owner,
                       filter.Personal,
                       filter.Name,
                       message.Model,
                       message.Cursor,
                       message.Last).Select(
                           r => new VectorPageEntry(r.Rowid, r.Id, r.Revision, r.Vector))
                           .ToList();
    }
}
